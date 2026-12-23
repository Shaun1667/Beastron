using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Spider attack on top of <see cref="LegWalker"/>: rears up, lifts the two front legs and drives their points into the target one just after the other,
    /// while the other legs keep standing or walking. Also turns the head and lets the abdomen swing along.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class LegStab : MonoBehaviour
    {
        enum Phase { Rest, Raise, Strike, Stuck, Return }

        class Blade
        {
            public LegWalker.Leg leg; public float side, time, delay; public Phase phase;
            public Vector3 at, from; public Quaternion turn, turnFrom;      // ankle, in the root
        }

        [Tooltip("Set by game code while a target is in reach.")]
        public bool attacking;
        [Tooltip("Where the points strike, in the unit's space; x is the distance of each point from the middle.")]
        public Vector3 stabPoint = new Vector3(0.13f, 0.3f, 1.55f);
        [Tooltip("Seconds of one blow: lifting, driving down, staying in.")]
        public float raiseTime = 0.55f, strikeTime = 0.11f, stuckTime = 0.3f;
        [Tooltip("The second leg follows this much later.")]
        public float delay = 0.12f;

        /// <summary>Called when a point lands, with its place in the world (damage, sparks).</summary>
        public event System.Action<Vector3> Struck;

        [SerializeField, HideInInspector] LegWalker walker;
        [SerializeField, HideInInspector] Transform head, abdomen;
        [SerializeField, HideInInspector] Quaternion headRest, abdomenRest;     // relative to the root, in the bind pose

        Blade[] blades; int first; float rear, lunge; Vector2 look, sway, swayVelocity; Quaternion lastBody;

        public void CaptureRest(LegWalker legs, Transform headBone, Transform abdomenBone)
        {
            walker = legs; head = headBone; abdomen = abdomenBone;
            var inv = Quaternion.Inverse(walker.Body.rotation); headRest = inv * head.rotation; abdomenRest = inv * abdomen.rotation;
        }

        /// <summary>World position of the point of front leg 0 (left) or 1 (right).</summary>
        public Vector3 Tip(int i) { var l = Blades[i].leg; return l.foot.position + l.foot.rotation * Quaternion.Inverse(l.footRest) * l.tip; }

        /// <summary>Distance of that point from where it should strike.</summary>
        public float Miss(int i) => (Tip(i) - transform.TransformPoint(Goal(Blades[i]))).magnitude;

        Blade[] Blades
        {
            get
            {
                if (blades != null) return blades;
                blades = new Blade[2];
                foreach (var l in walker.Legs)
                {
                    int i = l.hip.x < 0f ? 0 : 1;
                    if (blades[i] == null || l.hip.z > blades[i].leg.hip.z) blades[i] = new Blade { leg = l, side = i == 0 ? -1f : 1f };
                }
                return blades;
            }
        }

        Vector3 Goal(Blade b) => new Vector3(stabPoint.x * b.side, stabPoint.y, stabPoint.z);

        // turn of the foot, from its rest pose, that lays its point along a direction with the leg's plane following
        static Quaternion Aim(LegWalker.Leg l, Vector3 dir)
        {
            Vector3 flat = l.ankle - l.hip; flat.y = 0f;
            var yaw = Quaternion.FromToRotation(flat, new Vector3(dir.x, 0f, dir.z));
            return Quaternion.FromToRotation(yaw * l.tip, dir) * yaw;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (walker == null || dt <= 0f) return;
            bool on = attacking && !walker.dead, idle = true;
            foreach (var b in Blades) idle &= b.phase == Phase.Rest || b.phase == Phase.Stuck && b.time >= stuckTime;
            if (on && idle)
            {
                for (int i = 0; i < 2; i++) Enter(Blades[i], Phase.Raise, i == first ? 0f : delay);
                first = 1 - first;
            }
            float up = 0f, down = 0f;
            foreach (var b in Blades)
            {
                Move(b, dt, on);
                if (b.phase == Phase.Raise) up += 0.5f; else if (b.phase == Phase.Strike || b.phase == Phase.Stuck) down += 0.5f;
            }
            rear = Mathf.Lerp(rear, up, 1f - Mathf.Exp(-7f * dt)); lunge = Mathf.Lerp(lunge, down, 1f - Mathf.Exp(-(down > lunge ? 22f : 6f) * dt));
            walker.bodyOffset = new Vector3(0f, 0.05f * rear - 0.05f * lunge, -0.1f * rear + 0.12f * lunge);
            walker.bodyTilt = new Vector3(-13f * rear + 6f * lunge, 0f, 0f);
        }

        void Enter(Blade b, Phase phase, float wait = 0f)
        {
            if (b.phase == Phase.Rest)
            {
                b.at = transform.InverseTransformPoint(b.leg.at); b.turn = Quaternion.Inverse(transform.rotation) * b.leg.turn;
            }
            b.phase = phase; b.time = 0f; b.delay = wait; b.from = b.at; b.turnFrom = b.turn;
        }

        void Move(Blade b, float dt, bool on)
        {
            var l = b.leg;
            if (b.phase == Phase.Rest) return;
            if (walker.dead) { b.phase = Phase.Rest; l.free = false; return; }
            if (b.phase == Phase.Raise && l.swing < 1f) return;     // finishes its step first
            l.free = true;
            if (b.delay > 0f) { b.delay -= dt; }
            else
            {
                b.time += dt; float reach = l.tip.magnitude;
                switch (b.phase)
                {
                    case Phase.Raise:
                    {
                        float k = Mathf.SmoothStep(0f, 1f, b.time / (raiseTime * 0.8f));
                        Vector3 high = new Vector3(0.36f * b.side, l.hip.y + 0.5f, l.hip.z + 0.4f);
                        b.at = Vector3.Lerp(b.from, high, k) + Vector3.up * (0.12f * Mathf.Sin(k * Mathf.PI));
                        b.turn = Quaternion.Slerp(b.turnFrom, Aim(l, new Vector3(-0.12f * b.side, -0.1f, 1f)), k);
                        if (b.time >= raiseTime) Enter(b, on ? Phase.Strike : Phase.Return);
                        break;
                    }
                    case Phase.Strike:
                    {
                        float k = Mathf.Clamp01(b.time / strikeTime); k *= k;
                        Vector3 dir = new Vector3(-0.1f * b.side, -0.62f, 0.78f).normalized;
                        b.at = Vector3.Lerp(b.from, Goal(b) - dir * reach, k); b.turn = Quaternion.Slerp(b.turnFrom, Aim(l, dir), k);
                        if (k >= 1f) { Enter(b, Phase.Stuck); Struck?.Invoke(transform.TransformPoint(Goal(b))); }
                        break;
                    }
                    case Phase.Stuck:
                        if (!on && b.time >= stuckTime) Enter(b, Phase.Return);
                        break;
                    case Phase.Return:
                    {
                        float k = Mathf.SmoothStep(0f, 1f, b.time / 0.45f);
                        b.at = Vector3.Lerp(b.from, l.ankle, k) + Vector3.up * (0.25f * Mathf.Sin(k * Mathf.PI)); b.turn = Quaternion.Slerp(b.turnFrom, Quaternion.identity, k);
                        if (k >= 1f) { b.phase = Phase.Rest; l.free = false; }
                        break;
                    }
                }
            }
            l.swing = 1f; l.at = transform.TransformPoint(b.at); l.turn = transform.rotation * b.turn;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (walker == null || dt <= 0f) return;
            var body = walker.Body; float alive = 1f - walker.Fall, t = Time.time;
            // the head looks around, or at the target
            Vector3 to = Quaternion.Inverse(transform.rotation) * (transform.TransformPoint(new Vector3(0f, stabPoint.y, stabPoint.z)) - head.position);
            Vector2 want = attacking ? new Vector2(Mathf.Clamp(-Mathf.Atan2(to.y, to.z) * Mathf.Rad2Deg, -5f, 18f), 0f)
                : new Vector2(3f * Mathf.Sin(t * 0.9f), 14f * Mathf.Clamp(1.6f * Mathf.Sin(t * 0.7f) * Mathf.Sin(t * 0.31f + 1f), -1f, 1f));
            look = Vector2.Lerp(look, want * alive + new Vector2(8f, 6f) * walker.Fall, 1f - Mathf.Exp(-6f * dt));
            head.rotation = body.rotation * Quaternion.Euler(look.x, look.y, 0f) * headRest;
            // the heavy abdomen lags behind the body and settles
            if (lastBody == default) lastBody = body.rotation;
            Vector3 d = (Quaternion.Inverse(lastBody) * body.rotation).eulerAngles; lastBody = body.rotation;
            swayVelocity -= new Vector2(Mathf.DeltaAngle(0f, d.x), Mathf.DeltaAngle(0f, d.y)) * 6f;
            swayVelocity += (-60f * sway - 7f * swayVelocity) * dt; sway += swayVelocity * dt; sway = Vector2.ClampMagnitude(sway, 9f);
            float pitch = sway.x + (1.5f * Mathf.Sin(t * 1.7f + 1f) + 5f * rear) * alive - 3f * walker.Fall;
            abdomen.rotation = body.rotation * Quaternion.Euler(pitch, sway.y, 0f) * abdomenRest;
        }
    }
}
