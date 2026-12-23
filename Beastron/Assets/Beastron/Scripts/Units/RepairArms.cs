using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Moves the two arms of the repair robot without clips: at rest they hover beside the body; while <see cref="repairing"/> the claw takes hold of the
    /// damaged unit and the torch welds it in short strokes. Also turns the eye and the radar. Works on top of <see cref="LegWalker"/>, which moves the body.
    /// </summary>
    public class RepairArms : MonoBehaviour
    {
        [System.Serializable]
        public class Arm
        {
            public Transform mount, upper, fore, tool;
            [HideInInspector] public Vector3 mountAxis, reach, upperDir, foreDir, toolDir, normal, tip;     // rest pose, in the body
            [HideInInspector] public Quaternion mountRest, upperRest, foreRest, toolRest;
            [HideInInspector] public float upperLength, foreLength, toolLength;
            [System.NonSerialized] public Vector3 at, velocity, aim;                                        // tool tip and direction, in the root
        }

        [Tooltip("Set by game code while the robot repairs.")]
        public bool repairing;
        [Tooltip("Where the torch welds and what the claw holds. Without them the two points below are used, in the unit's own space.")]
        public Transform weldTarget, holdTarget;
        public Vector3 weldPoint = new Vector3(0.1f, 0.62f, 0.85f), holdPoint = new Vector3(-0.16f, 0.68f, 0.85f);
        [Tooltip("Degrees the claw's fingers close when they hold something, and at rest.")]
        public float grip = 18f, relaxed = 4f;
        [Tooltip("Seconds the arms take to follow.")]
        public float followTime = 0.22f;

        [SerializeField, HideInInspector] LegWalker legs;
        [SerializeField, HideInInspector] Arm claw, torch;
        [SerializeField, HideInInspector] Transform[] fingers;
        [SerializeField, HideInInspector] Quaternion[] fingerRest;
        [SerializeField, HideInInspector] Vector3[] fingerHinge;
        [SerializeField, HideInInspector] Transform eye, radar;
        [SerializeField, HideInInspector] Quaternion eyeRest, radarRest;

        float work, closed; bool started;

        /// <summary>0 = at rest, 1 = welding; for sparks and the healing beam.</summary>
        public float Work => work;
        /// <summary>True while the torch touches the target.</summary>
        public bool Welding { get; private set; }
        /// <summary>Tips of the tools in the world.</summary>
        public Vector3 TorchTip => torch.tool.position + torch.tool.rotation * Quaternion.Inverse(torch.toolRest) * torch.toolDir * torch.toolLength;
        public Vector3 ClawTip => claw.tool.position + claw.tool.rotation * Quaternion.Inverse(claw.toolRest) * claw.toolDir * claw.toolLength;

        /// <summary>Call in the bind pose. The lengths reach from the wrist to the tip of the tool.</summary>
        public void CaptureRest(LegWalker walker, Arm clawArm, float clawLength, Arm torchArm, float torchLength, Transform[] fingerBones, Transform eyeBone, Transform radarBone)
        {
            legs = walker; claw = clawArm; torch = torchArm; fingers = fingerBones; eye = eyeBone; radar = radarBone;
            Capture(claw, clawLength); Capture(torch, torchLength);
            fingerRest = new Quaternion[fingers.Length]; fingerHinge = new Vector3[fingers.Length];
            Vector3 along = legs.Body.TransformDirection(claw.toolDir);
            for (int i = 0; i < fingers.Length; i++)
            {
                fingerRest[i] = fingers[i].localRotation;
                Vector3 outward = Vector3.ProjectOnPlane(fingers[i].position - claw.tool.position, along).normalized;
                fingerHinge[i] = claw.tool.InverseTransformDirection(Vector3.Cross(outward, along));        // a positive turn closes
            }
            eyeRest = eye.localRotation; radarRest = radar.localRotation;
        }

        void Capture(Arm a, float toolLength)
        {
            Transform b = legs.Body; var inv = Quaternion.Inverse(b.rotation);
            Vector3 s = b.InverseTransformPoint(a.upper.position), e = b.InverseTransformPoint(a.fore.position), w = b.InverseTransformPoint(a.tool.position);
            a.mountAxis = (s - b.InverseTransformPoint(a.mount.position)).normalized;
            a.reach = w - s; a.upperDir = e - s; a.foreDir = w - e; a.upperLength = a.upperDir.magnitude; a.foreLength = a.foreDir.magnitude;
            a.normal = Vector3.Cross(a.reach, a.upperDir).normalized;
            a.toolDir = a.foreDir.normalized; a.toolLength = toolLength; a.tip = w + a.toolDir * toolLength;
            a.mountRest = inv * a.mount.rotation; a.upperRest = inv * a.upper.rotation; a.foreRest = inv * a.fore.rotation; a.toolRest = inv * a.tool.rotation;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (legs == null || dt <= 0f) return;
            bool dead = legs.dead, busy = repairing && !dead;
            if (!started) { started = true; foreach (var a in new[] { claw, torch }) { a.at = ToRoot(legs.Body.TransformPoint(a.tip)); a.aim = DirToRoot(legs.Body.TransformDirection(a.toolDir)); a.velocity = Vector3.zero; } }
            work = Mathf.MoveTowards(work, busy ? 1f : 0f, dt / 0.6f);

            Vector3 weld = weldTarget != null ? ToRoot(weldTarget.position) : weldPoint, hold = holdTarget != null ? ToRoot(holdTarget.position) : holdPoint;
            float t = Time.time, cycle = Mathf.Repeat(t / 2.6f, 1f), away = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cycle - 0.78f) / 0.08f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cycle - 0.9f) / 0.1f)));
            Vector3 stroke = new Vector3(Mathf.Sin(t * 2.4f) * 0.05f, 0.07f * away, Mathf.Sin(t * 5.3f) * 0.012f);     // welds along a seam and lifts off now and then
            Move(torch, busy, dead, weld + stroke, new Vector3(-0.25f, -0.8f, 0.55f), 1.3f, 0.03f, dt);
            Move(claw, busy, dead, hold, new Vector3(0.3f, -0.8f, 0.5f), 0f, 0.13f, dt);
            Welding = busy && away < 0.05f && (TorchTip - transform.TransformPoint(weld)).magnitude < 0.09f;

            bool holding = busy && (ClawTip - transform.TransformPoint(hold)).magnitude < 0.06f;
            closed = Mathf.MoveTowards(closed, holding ? grip : dead ? grip * 0.6f : busy ? 0f : relaxed + 3f * Mathf.Sin(t * 0.9f), 90f * dt);
            for (int i = 0; i < fingers.Length; i++) fingers[i].localRotation = Quaternion.AngleAxis(closed, fingerHinge[i]) * fingerRest[i];

            if (dead) return;       // eye and radar stop where they are
            Vector3 look = Vector3.Lerp(transform.forward, (transform.TransformPoint(weld) - eye.position).normalized, work);
            var turn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(transform.forward, look), 9f) * Quaternion.AngleAxis(Mathf.Sin(t * 0.7f) * 5f * (1f - work), transform.up);
            eye.rotation = turn * eye.parent.rotation * eyeRest;
            radar.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.9f) * 30f, legs.Body.rotation * Vector3.up) * radar.parent.rotation * radarRest;
        }

        Vector3 ToRoot(Vector3 p) => transform.InverseTransformPoint(p);
        Vector3 DirToRoot(Vector3 d) => transform.InverseTransformDirection(d);

        void Move(Arm a, bool busy, bool dead, Vector3 target, Vector3 workAim, float seed, float lyingHeight, float dt)
        {
            Transform b = legs.Body; float side = Mathf.Sign(a.tip.x), t = Time.time;
            Vector3 goal, aim;
            if (dead) { goal = new Vector3(side * 0.85f, lyingHeight, 0.42f); aim = new Vector3(side * 0.6f, -0.35f, 0.7f); }
            else if (busy) { goal = target; aim = workAim; }
            else
            {
                Vector3 drift = new Vector3(Mathf.Sin(t * 0.8f + seed), Mathf.Sin(t * 1.1f + seed * 2f), Mathf.Sin(t * 0.6f + seed * 3f)) * 0.035f;
                goal = ToRoot(b.TransformPoint(a.tip + drift)); aim = DirToRoot(b.TransformDirection(a.toolDir));
            }
            // long ways go over the top, clear of the front legs
            if (!dead) goal += new Vector3(0f, 0.4f, 0.12f) * Mathf.SmoothStep(0f, 1f, (new Vector2(goal.x - a.at.x, goal.z - a.at.z).magnitude - 0.08f) / 0.35f);
            a.at = Vector3.SmoothDamp(a.at, goal, ref a.velocity, followTime, 4f, dt);
            a.aim = Vector3.Slerp(a.aim, aim.normalized, 1f - Mathf.Exp(-7f * dt)).normalized;

            Vector3 tip = transform.TransformPoint(a.at), dir = transform.TransformDirection(a.aim), wrist = tip - dir * a.toolLength;
            Vector3 axis = b.rotation * a.mountAxis, line = wrist - a.upper.position;
            float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(b.rotation * a.reach, axis), Vector3.ProjectOnPlane(line, axis), axis);
            a.mount.rotation = Quaternion.AngleAxis(turn, axis) * b.rotation * a.mountRest;

            Vector3 s = a.upper.position; line = wrist - s;
            float d = Mathf.Clamp(line.magnitude, 0.2f, a.upperLength + a.foreLength - 0.004f); line.Normalize();
            Vector3 pole = Vector3.ProjectOnPlane(transform.up * (dead ? 0.6f : 1f) + transform.right * (side * 0.35f), line).normalized;     // elbows up and a little outwards
            float along = (d * d + a.upperLength * a.upperLength - a.foreLength * a.foreLength) / (2f * d);
            Vector3 elbow = s + line * along + pole * Mathf.Sqrt(Mathf.Max(0f, a.upperLength * a.upperLength - along * along)), hand = s + line * d;
            Vector3 normal = Vector3.Cross(line, pole);
            a.upper.rotation = Quaternion.LookRotation(elbow - s, normal) * Quaternion.Inverse(Quaternion.LookRotation(a.upperDir, a.normal)) * a.upperRest;
            a.fore.rotation = Quaternion.LookRotation(hand - elbow, normal) * Quaternion.Inverse(Quaternion.LookRotation(a.foreDir, a.normal)) * a.foreRest;
            a.tool.rotation = Quaternion.LookRotation(dir, normal) * Quaternion.Inverse(Quaternion.LookRotation(a.toolDir, a.normal)) * a.toolRest;
        }
    }
}
