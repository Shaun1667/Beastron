using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Walks a machine with four or more legs, or with two legs under its hips (<see cref="biped"/>), without animation clips. Feet stay planted on the ground and step in two alternating groups whenever the unit
    /// has moved or turned away from them, so they never slide; just move the root transform. Also sways the body, jolts it on <see cref="Hit"/> and lets it drop when <see cref="dead"/>.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class LegWalker : MonoBehaviour, IMachine
    {
        [System.Serializable]
        public class Leg
        {
            public Transform thigh, shin, foot;
            public int group;
            [HideInInspector] public Vector3 hip, ankle, thighDir, shinDir, side;      // rest pose, in the root
            [HideInInspector] public Vector3 tip;                                       // from the ankle to where it touches the ground
            [HideInInspector] public Quaternion thighRest, shinRest, footRest;
            [HideInInspector] public float thighLength, shinLength;
            [System.NonSerialized] public Vector3 at, from, home, velocity;             // ankle in the world
            [System.NonSerialized] public Quaternion turn, turnFrom;
            [System.NonSerialized] public float swing;                                  // 0..1 while stepping, 1 = planted
            [System.NonSerialized] public bool free;                                    // another script moves `at` and `turn` (an attack)
        }

        [Tooltip("Set by game code: the machine drops on its belly and stops stepping.")]
        public bool dead;
        [Tooltip("Longest distance a foot covers in one step, and how high it is lifted.")]
        public float stride = 0.4f, lift = 0.12f;
        [Tooltip("Shortest and longest time of one step in seconds.")]
        public float minStepTime = 0.14f, maxStepTime = 0.32f;
        [Tooltip("How far the body drops when dead, how far the feet slide outwards, and the seconds it takes.")]
        public float drop = 0.33f, splay = 0.14f, dropTime = 0.55f;
        [Tooltip("Degrees the body leans when dead.")]
        public Vector3 deadLean = new Vector3(5f, 0f, -6f);
        [Tooltip("Degrees the feet lean over their tips when dead; for long pointed feet.")]
        public float footLean = 0f;
        [Tooltip("How far the body slowly rises and sinks while standing.")]
        public float breathing = 0.008f;
        [Tooltip("How strongly a blow shakes the body; less for heavy machines.")]
        public float hitScale = 1f;
        [Tooltip("Two legs that hang straight down: the knees bend forwards and the body shifts over the standing foot. Set before CaptureRest.")]
        public bool biped;
        [Tooltip("For a biped: how far the hips sink so that the knees can bend, and how far they shift over the standing foot.")]
        public float crouch = 0.06f, sway = 0.05f;
        /// <summary>Extra shift and lean of the body for attacks, in the root.</summary>
        [System.NonSerialized] public Vector3 bodyOffset, bodyTilt;

        [SerializeField, HideInInspector] Transform body;
        [SerializeField, HideInInspector] Leg[] legs;
        [SerializeField, HideInInspector] Vector3 bodyRest;
        [SerializeField, HideInInspector] Quaternion bodyRestRotation;

        float stepTime, fall, stood; bool started;
        Vector3 jolt, joltVelocity, tilt, tiltVelocity, travel;

        public Transform Body => body;
        public Leg[] Legs => legs;
        public bool Dead { get => dead; set => dead = value; }
        /// <summary>0 = standing, 1 = lying on the ground.</summary>
        public float Fall => fall;

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Transform bodyBone, Leg[] allLegs)
        {
            body = bodyBone; legs = allLegs;
            var inv = Quaternion.Inverse(transform.rotation);
            bodyRest = transform.InverseTransformPoint(body.position); bodyRestRotation = inv * body.rotation;
            foreach (var l in legs)
            {
                l.hip = transform.InverseTransformPoint(l.thigh.position); l.ankle = transform.InverseTransformPoint(l.foot.position);
                Vector3 knee = transform.InverseTransformPoint(l.shin.position);
                l.thighDir = knee - l.hip; l.shinDir = l.ankle - knee; l.thighLength = l.thighDir.magnitude; l.shinLength = l.shinDir.magnitude;
                l.side = biped ? Vector3.right : Vector3.Cross(Vector3.up, Flat(l.ankle - l.hip)).normalized;
                l.thighRest = inv * l.thigh.rotation; l.shinRest = inv * l.shin.rotation; l.footRest = inv * l.foot.rotation;
            }
        }

        /// <summary>A blow; <paramref name="push"/> is its direction in the world, about 1 long.</summary>
        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push);
            joltVelocity += (p * 0.9f + Vector3.down * 0.5f) * hitScale; tiltVelocity += new Vector3(p.z, 0f, -p.x) * (110f * hitScale);
        }

        /// <summary>Puts every foot back under the body at once; call after teleporting the unit.</summary>
        public void Plant()
        {
            foreach (var l in legs) { l.at = l.home = transform.TransformPoint(l.ankle); l.turn = transform.rotation; l.swing = 1f; l.velocity = Vector3.zero; l.free = false; }
            fall = 0f; jolt = joltVelocity = tilt = tiltVelocity = travel = Vector3.zero; started = true;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (body == null || legs == null || dt <= 0f) return;
            if (!started) Plant();
            fall = Mathf.MoveTowards(fall, dead ? 1f : 0f, dt / dropTime);
            Step(dt);
            MoveBody(dt);
            foreach (var l in legs) Pose(l);
        }

        void Step(float dt)
        {
            float speed = 0f; bool allDown = true; travel = Vector3.zero;
            foreach (var l in legs)
            {
                Vector3 home = transform.TransformPoint(l.ankle + l.tip + (biped ? Vector3.right * Mathf.Sign(l.ankle.x) : Flat(l.ankle - l.hip).normalized) * (splay * fall) - Lean(l) * l.tip);
                l.velocity = Vector3.Lerp(l.velocity, (home - l.home) / dt, 1f - Mathf.Exp(-14f * dt)); l.home = home;
                speed = Mathf.Max(speed, l.velocity.magnitude); travel += l.velocity / legs.Length;
                allDown &= l.swing >= 1f;
            }
            if (fall > 0f)      // sliding outwards under the weight of the body
            {
                foreach (var l in legs)
                {
                    l.swing = 1f; l.at = Vector3.Lerp(l.at, l.home, 1f - Mathf.Exp(-10f * dt));
                    l.turn = Quaternion.Slerp(l.turn, transform.rotation * Lean(l), 1f - Mathf.Exp(-10f * dt)); l.free = false;
                }
                return;
            }
            stood = allDown ? stood + dt : 0f;
            if (allDown)
            {
                int best = -1; float most = 0f;
                foreach (var l in legs)
                {
                    if (l.free) continue;
                    float v = l.velocity.magnitude, lead = Lead(v);
                    Vector3 off = l.home - l.at;
                    // setting off from a stand the first step comes early, or the second group would be left too far behind
                    float want = v > 0.08f ? Vector3.Dot(off, l.velocity / v) / Mathf.Max(0.02f, lead * (stood > 0.3f ? 0.25f : 0.9f)) : (off.magnitude + Quaternion.Angle(l.turn, transform.rotation) * 0.003f) / 0.03f;
                    want = Mathf.Max(want, off.magnitude / stride);
                    if (want > 1f && want > most) { most = want; best = l.group; }
                }
                if (best >= 0)
                {
                    stepTime = Mathf.Clamp(0.75f * stride / Mathf.Max(0.01f, speed), minStepTime, maxStepTime);
                    foreach (var l in legs) if (l.group == best && !l.free) { l.swing = 0f; l.from = l.at; l.turnFrom = l.turn; }
                }
            }
            foreach (var l in legs)
            {
                if (l.swing >= 1f) continue;
                l.swing = Mathf.Min(1f, l.swing + dt / stepTime);
                float v = l.velocity.magnitude, k = Mathf.SmoothStep(0f, 1f, l.swing);
                Vector3 to = l.home + l.velocity * ((1f - l.swing) * stepTime) + (v > 0.01f ? l.velocity / v * Lead(v) : Vector3.zero);
                l.at = Vector3.Lerp(l.from, to, k) + transform.up * (Mathf.Sin(l.swing * Mathf.PI) * lift);
                l.turn = Quaternion.Slerp(l.turnFrom, transform.rotation, k);
            }
        }

        Quaternion Lean(Leg l) => Quaternion.AngleAxis(footLean * fall, l.side);

        // how far ahead of its place a foot lands
        float Lead(float speed) => Mathf.Min(stride * 0.5f, speed * 0.2f);

        void MoveBody(float dt)
        {
            Vector3 lean = Vector3.zero; float up = 0f, shift = 0f;
            foreach (var l in legs)
            {
                float raised = l.swing < 1f ? Mathf.Sin(l.swing * Mathf.PI) / legs.Length : 0f;
                if (biped) shift -= Mathf.Sign(l.ankle.x) * raised * 2f * sway;
                up += raised; lean += new Vector3(l.ankle.z, 0f, -l.ankle.x).normalized * (raised * (l.group == 0 ? 1f : -1f));
            }
            Vector3 local = transform.InverseTransformDirection(travel);
            Vector3 goal = new Vector3(Mathf.Clamp(local.z, -2f, 2f) * 1.6f, 0f, -Mathf.Clamp(local.x, -2f, 2f) * 1.6f) + lean * 2f;
            jolt += joltVelocity * dt; joltVelocity += (-170f * jolt - 13f * joltVelocity) * dt;
            tilt += tiltVelocity * dt; tiltVelocity += (170f * (goal * (1f - fall) - tilt) - 15f * tiltVelocity) * dt;
            float down = fall * fall; down -= 0.06f * Mathf.Sin(Mathf.Clamp01((fall - 0.75f) * 4f) * Mathf.PI);     // hits the ground and bounces a little
            float breath = Mathf.Sin(Time.time * 1.7f) * breathing * (1f - fall);
            body.position = transform.TransformPoint(bodyRest + bodyOffset * (1f - fall) + jolt * (1f - 0.8f * fall) + Vector3.up * (up * 0.03f + breath - drop * down) + (biped ? (Vector3.right * shift + Vector3.down * crouch) * (1f - fall) : Vector3.zero));
            body.rotation = transform.rotation * Quaternion.Euler(tilt + bodyTilt * (1f - fall) + deadLean * down) * bodyRestRotation;
        }

        void Pose(Leg l)
        {
            Vector3 hip = l.thigh.position, up = transform.up, line = l.at - hip;
            float d = Mathf.Clamp(line.magnitude, Mathf.Abs(l.thighLength - l.shinLength) + 0.01f, l.thighLength + l.shinLength - 0.003f);
            Vector3 dir = line.normalized, side = Vector3.Cross(up, line).normalized;
            Vector3 out2 = Vector3.Cross(dir, side).normalized; if (Vector3.Dot(out2, up) < 0f) out2 = -out2;       // the knee points upwards
            if (biped) { out2 = Vector3.ProjectOnPlane(transform.forward, dir).normalized; side = Vector3.Cross(out2, dir); }      // the knee points ahead
            float along = (d * d + l.thighLength * l.thighLength - l.shinLength * l.shinLength) / (2f * d);
            Vector3 knee = hip + dir * along + out2 * Mathf.Sqrt(Mathf.Max(0f, l.thighLength * l.thighLength - along * along));
            Vector3 ankle = hip + dir * d;
            l.thigh.rotation = Quaternion.LookRotation(knee - hip, side) * Quaternion.Inverse(Quaternion.LookRotation(l.thighDir, l.side)) * l.thighRest;
            l.shin.rotation = Quaternion.LookRotation(ankle - knee, side) * Quaternion.Inverse(Quaternion.LookRotation(l.shinDir, l.side)) * l.shinRest;
            l.foot.rotation = l.turn * l.footRest;
        }
    }
}
