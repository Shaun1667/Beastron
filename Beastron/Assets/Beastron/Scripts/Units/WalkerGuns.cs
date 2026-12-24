using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Upper body of the two-legged walker: the torso turns on the hips towards <see cref="target"/>, the two rotary guns tilt on their hinges, spin up and fire in turn,
    /// and with <see cref="missiles"/> the pods on the shoulders rise and launch. Without a target the torso looks slowly from side to side;
    /// when the machine is dead everything hangs. Legs and body are moved by <see cref="LegWalker"/>, which runs first.
    /// </summary>
    [DefaultExecutionOrder(-9)]
    public class WalkerGuns : MonoBehaviour
    {
        [Tooltip("Set by game code; null = looks around.")]
        public Transform target;
        [Tooltip("Set by game code: the pods launch at the target as well.")]
        public bool missiles;
        [Tooltip("Degrees per second the torso turns, and how far to either side.")]
        public float yawSpeed = 130f, yawLimit = 80f;
        [Tooltip("Degrees per second the guns tilt, and how far down and up.")]
        public float pitchSpeed = 90f; public Vector2 pitchLimits = new Vector2(-22f, 38f);
        [Tooltip("Barrel turns per second, seconds to full speed and back to a standstill.")]
        public float turnsPerSecond = 5f, runUp = 0.45f, runDown = 1.4f;
        [Tooltip("Seconds between two bullets (the guns take turns), and how far off the aim may be, in degrees.")]
        public float interval = 0.07f, tolerance = 4f;
        [Tooltip("Seconds to raise the pods, least degrees they rise, seconds between two missiles.")]
        public float podTime = 0.45f, podElevation = 20f, missileInterval = 0.4f;
        [Tooltip("Way a gun or pod is pushed back by a shot, in metres.")]
        public float gunKick = 0.012f, podKick = 0.06f;

        /// <summary>A bullet: the muzzle and the direction, in the world.</summary>
        public event System.Action<Vector3, Vector3> Fired;
        /// <summary>A missile leaves this pod.</summary>
        public event System.Action<Transform> Launched;

        public int Shots { get; private set; }
        public int Missiles { get; private set; }
        /// <summary>Share of full barrel speed, for sound.</summary>
        public float Spin => spin;
        public float Yaw => yaw;
        /// <summary>Degrees between the guns and the target.</summary>
        public float Off { get; private set; }

        [SerializeField, HideInInspector] Transform torso; [SerializeField, HideInInspector] Transform[] guns, barrels, pods;
        [SerializeField, HideInInspector] Quaternion torsoRest; [SerializeField, HideInInspector] Quaternion[] gunRest, barrelRest, podRest;
        [SerializeField, HideInInspector] Vector3 torsoPlace, up, ahead, right;        // in the parent of the torso
        [SerializeField, HideInInspector] Vector3[] gunPlace, podPlace, muzzle, barrelAxis;
        [SerializeField, HideInInspector] Vector3 inUp, inAhead, inRight;              // in the torso
        IMachine machine; readonly float[] pitch = new float[2], kick = new float[2], podKicked = new float[2];
        float yaw, spin, angle, wait, raised, podPitch, podWait; int next, nextPod;

        /// <summary>Call in the bind pose; muzzles are in the world.</summary>
        public void CaptureRest(Transform torsoBone, Transform[] gunBones, Transform[] barrelBones, Vector3[] muzzles, Transform[] podBones)
        {
            torso = torsoBone; guns = gunBones; barrels = barrelBones; pods = podBones; Transform p = torso.parent;
            torsoRest = torso.localRotation; torsoPlace = torso.localPosition;
            up = p.InverseTransformDirection(transform.up); ahead = p.InverseTransformDirection(transform.forward); right = p.InverseTransformDirection(transform.right);
            inUp = torso.InverseTransformDirection(transform.up); inAhead = torso.InverseTransformDirection(transform.forward); inRight = torso.InverseTransformDirection(transform.right);
            gunRest = System.Array.ConvertAll(guns, g => g.localRotation); gunPlace = System.Array.ConvertAll(guns, g => g.localPosition);
            podRest = System.Array.ConvertAll(pods, g => g.localRotation); podPlace = System.Array.ConvertAll(pods, g => g.localPosition);
            barrelRest = System.Array.ConvertAll(barrels, b => b.localRotation); barrelAxis = System.Array.ConvertAll(barrels, b => b.InverseTransformDirection(transform.forward));
            muzzle = new Vector3[2]; for (int i = 0; i < 2; i++) muzzle[i] = barrels[i].InverseTransformPoint(muzzles[i]);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (torso == null || dt <= 0f) return;
            machine ??= GetComponent<IMachine>();
            bool dead = machine != null && machine.Dead, aiming = target != null && !dead;

            // torso
            Transform p = torso.parent; float want = dead ? yaw : Mathf.Sin(Time.time * 0.55f) * 12f, yawOff = 0f;
            if (aiming)
            {
                Vector3 d = p.InverseTransformPoint(target.position) - torsoPlace; float to = Mathf.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, ahead)) * Mathf.Rad2Deg;
                want = Mathf.Clamp(to, -yawLimit, yawLimit); yawOff = Mathf.Abs(Mathf.DeltaAngle(yaw, to));
            }
            yaw = Mathf.MoveTowards(yaw, want, Mathf.Min(yawSpeed * (aiming ? 1f : 0.15f) * dt, Mathf.Abs(want - yaw) * (1f - Mathf.Exp(-12f * dt)) + 0.02f));
            bool firing = false; float shake = spin >= 1f && wait > 0f ? Mathf.Sin(Time.time * 85f) * 0.3f : 0f;
            torso.localRotation = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(shake, ahead) * torsoRest;

            // guns
            float worst = yawOff; Vector3 middle = (guns[0].position + guns[1].position) * 0.5f;
            Vector3 aim = aiming ? torso.InverseTransformDirection((target.position - middle).normalized) : inAhead;
            float elevation = Mathf.Asin(Mathf.Clamp(Vector3.Dot(aim, inUp), -1f, 1f)) * Mathf.Rad2Deg;
            for (int i = 0; i < 2; i++)
            {
                float tilt = dead ? pitchLimits.x * (i == 0 ? 0.4f : 0.2f) : aiming ? Mathf.Clamp(elevation, pitchLimits.x, pitchLimits.y) : 0f;
                pitch[i] = Mathf.MoveTowards(pitch[i], tilt, pitchSpeed * (dead ? 0.6f : 1f) * dt);
                if (aiming) worst = Mathf.Max(worst, Mathf.Abs(pitch[i] - elevation));
                kick[i] = Mathf.MoveTowards(kick[i], 0f, dt / 0.09f);
                Quaternion q = Quaternion.AngleAxis(-pitch[i], inRight);
                guns[i].localRotation = q * gunRest[i]; guns[i].localPosition = gunPlace[i] - q * inAhead * (gunKick * kick[i]);
            }
            Vector3 along = torso.TransformDirection(Quaternion.AngleAxis(-pitch[0], inRight) * inAhead);
            Off = aiming ? Vector3.Angle(along, target.position - middle) : 0f;
            firing = aiming && worst < tolerance;
            spin = Mathf.MoveTowards(spin, aiming ? 1f : 0f, dt / Mathf.Max(0.01f, aiming ? runUp : runDown));
            angle = Mathf.Repeat(angle + spin * turnsPerSecond * 360f * dt, 360f);
            for (int i = 0; i < 2; i++) barrels[i].localRotation = barrelRest[i] * Quaternion.AngleAxis(i == 0 ? angle : -angle, barrelAxis[i]);
            wait = firing && spin >= 1f ? wait - dt : 0f;
            if (firing && spin >= 1f && wait <= 0f)
            {
                wait = interval; kick[next] = 1f; Shots++;
                Fired?.Invoke(barrels[next].TransformPoint(muzzle[next]), along);
                next = 1 - next;
            }

            // pods
            bool up2 = aiming && missiles;
            raised = Mathf.MoveTowards(raised, up2 ? 1f : 0f, dt / Mathf.Max(0.01f, podTime));
            if (up2) podPitch = Mathf.Clamp(elevation + 6f, podElevation, 50f);
            bool launching = up2 && raised >= 1f && yawOff < tolerance;
            podWait = launching ? podWait - dt : 0f;
            if (launching && podWait <= 0f) { podWait = missileInterval; podKicked[nextPod] = 1f; Missiles++; Launched?.Invoke(pods[nextPod]); nextPod = 1 - nextPod; }
            for (int i = 0; i < 2; i++)
            {
                podKicked[i] = Mathf.MoveTowards(podKicked[i], 0f, dt / (missileInterval * 1.4f));
                float a = dead ? -7f * (i == 0 ? 0.5f : 1f) : podPitch * Mathf.SmoothStep(0f, 1f, raised) + 3f * podKicked[i];
                Quaternion q = Quaternion.AngleAxis(-a, inRight);
                pods[i].localRotation = Quaternion.Slerp(pods[i].localRotation, q * podRest[i], dead ? 1f - Mathf.Exp(-5f * dt) : 1f);
                pods[i].localPosition = podPlace[i] - q * inAhead * (podKick * podKicked[i]);
            }
        }
    }
}
