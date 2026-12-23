using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Runs the belts of a tracked machine without animation clips: just move and turn the root transform and each belt rolls exactly as far as its side has
    /// travelled over the ground. The hull rocks on its suspension when it speeds up, brakes, turns or is hit, and slumps when <see cref="dead"/>.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class TrackDrive : MonoBehaviour, IMachine
    {
        [System.Serializable]
        public class Belt
        {
            public Transform[] links;                                   // in order: up at the front, back over the top, forward along the ground
            [HideInInspector] public Vector3[] at; [HideInInspector] public Quaternion[] turn;      // rest pose, in the chassis
            [HideInInspector] public float step, side;                  // distance between links, distance of the belt from the middle
            [System.NonSerialized] public float run;                    // in links
        }

        [Tooltip("Set by game code: the engine stops and the hull slumps.")]
        public bool dead;
        [Tooltip("Degrees the hull leans per m/s² of speeding up, and per m/s² of the pull in a bend.")]
        public float pitchPerPull = 0.9f, rollPerPull = 1.2f, maxLean = 2.6f;
        [Tooltip("Lean of the hull when dead, how far it sinks, and the seconds it takes.")]
        public Vector3 deadLean = new Vector3(4f, 0f, -4.5f);
        public float sink = 0.05f, slumpTime = 0.6f;

        [SerializeField, HideInInspector] Transform chassis, body;
        [SerializeField, HideInInspector] Belt[] belts;
        [SerializeField, HideInInspector] Vector3 chassisRest, bodyRest;
        [SerializeField, HideInInspector] Quaternion chassisRestRotation, bodyRestRotation;

        /// <summary>Extra belt speed in m/s without moving (spinning while it digs).</summary>
        [System.NonSerialized] public float slip;
        /// <summary>Extra movement of the hull on its suspension, and of the whole machine about a point, all in the root (digging, ramming).</summary>
        [System.NonSerialized] public Vector3 hullOffset, hullTilt, machineOffset, machineTilt, machinePivot;

        Vector3 lastPosition; float lastYaw, speed, slump; bool started;
        Vector3 tilt, tiltVelocity, jolt, joltVelocity;

        public Transform Body => body;
        public Belt[] Belts => belts;
        public bool Dead { get => dead; set => dead = value; }
        /// <summary>Forward speed in m/s.</summary>
        public float Speed => speed;
        /// <summary>0 = running, 1 = slumped.</summary>
        public float Slump => slump;

        /// <summary>Call in the bind pose; links in the order of the loop.</summary>
        public void CaptureRest(Transform chassisBone, Transform hullBone, Transform[] leftLinks, Transform[] rightLinks)
        {
            chassis = chassisBone; body = hullBone; var inv = Quaternion.Inverse(transform.rotation);
            chassisRest = transform.InverseTransformPoint(chassis.position); chassisRestRotation = inv * chassis.rotation;
            bodyRest = transform.InverseTransformPoint(body.position); bodyRestRotation = inv * body.rotation;
            belts = new[] { Capture(leftLinks), Capture(rightLinks) };
        }

        Belt Capture(Transform[] links)
        {
            int n = links.Length; var b = new Belt { links = links, at = new Vector3[n], turn = new Quaternion[n] }; float length = 0f;
            var inv = Quaternion.Inverse(chassis.rotation);
            for (int i = 0; i < n; i++) { b.at[i] = chassis.InverseTransformPoint(links[i].position); b.turn[i] = inv * links[i].rotation; }
            // straight stretch on the ground: there the links are exactly one step apart
            for (int i = 0; i < n; i++) length = Mathf.Max(length, (b.at[(i + 1) % n] - b.at[i]).magnitude);
            b.step = length; b.side = transform.InverseTransformPoint(links[0].position).x;
            return b;
        }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push);
            tiltVelocity += new Vector3(p.z, 0f, -p.x) * 65f; joltVelocity += p * 0.35f + Vector3.down * 0.2f;
        }

        public void Plant()
        {
            lastPosition = transform.position; lastYaw = transform.eulerAngles.y; speed = slump = 0f; tilt = tiltVelocity = jolt = joltVelocity = Vector3.zero; started = true;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (chassis == null || dt <= 0f) return;
            if (!started) Plant();
            float ahead = Vector3.Dot(transform.position - lastPosition, transform.forward), yaw = Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y) * Mathf.Deg2Rad;
            lastPosition = transform.position; lastYaw = transform.eulerAngles.y;
            foreach (var b in belts)
            {
                b.run = Mathf.Repeat(b.run - (ahead - yaw * b.side + slip * dt) / b.step, b.links.Length);      // the lower run stays where it is while the machine moves over it
                Roll(b);
            }
            slump = Mathf.MoveTowards(slump, dead ? 1f : 0f, dt / slumpTime);
            float now = Mathf.Lerp(speed, ahead / dt, 1f - Mathf.Exp(-12f * dt)), pull = (now - speed) / dt; speed = now;
            Vector3 goal = new Vector3(Mathf.Clamp(-pull * pitchPerPull, -maxLean, maxLean), 0f, Mathf.Clamp(speed * yaw / dt * rollPerPull, -maxLean, maxLean));
            tilt += tiltVelocity * dt; tiltVelocity += (150f * (goal - tilt) - 11f * tiltVelocity) * dt;
            jolt += joltVelocity * dt; joltVelocity += (-180f * jolt - 13f * joltVelocity) * dt;
            float t = Time.time, engine = 1f - slump, rough = Mathf.Clamp01(Mathf.Abs(speed) + Mathf.Abs(slip) * 0.5f);
            Vector3 shake = new Vector3(0f, Mathf.Sin(t * 47f) * 0.0012f + (Mathf.PerlinNoise(t * 9f, 0.3f) - 0.5f) * 0.014f * rough, 0f) * engine;
            float down = slump * slump; down -= 0.12f * Mathf.Sin(Mathf.Clamp01((slump - 0.7f) / 0.3f) * Mathf.PI);

            var turn = Quaternion.Euler(machineTilt);
            chassis.position = transform.TransformPoint(machinePivot + turn * (chassisRest - machinePivot) + machineOffset);
            chassis.rotation = transform.rotation * turn * chassisRestRotation;
            body.position = transform.TransformPoint(machinePivot + turn * (bodyRest + hullOffset + jolt + shake + Vector3.down * (sink * down) - machinePivot) + machineOffset);
            body.rotation = transform.rotation * turn * Quaternion.Euler(tilt + hullTilt * engine + deadLean * down) * bodyRestRotation;
        }

        static void Roll(Belt b)
        {
            int n = b.links.Length, whole = Mathf.FloorToInt(b.run); float f = b.run - whole;
            for (int i = 0; i < n; i++)
            {
                int k = (i + whole) % n; Vector3 p0 = b.at[(k + n - 1) % n], p1 = b.at[k], p2 = b.at[(k + 1) % n], p3 = b.at[(k + 2) % n];
                Vector3 p = 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (f * f) + (3f * p1 - p0 - 3f * p2 + p3) * (f * f * f));
                b.links[i].localPosition = p; b.links[i].localRotation = Quaternion.Slerp(b.turn[k], b.turn[(k + 1) % n], f);
            }
        }
    }
}
