using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Four-rotor drone. Game code moves the root along the ground; this keeps the body in the air above it: hovering, leaning into its flight, tilting the rotors on their joints,
    /// turning to a target on the ground or in the air and firing its two guns in turn. Shot down, it tumbles to the ground and stays lying there.
    /// </summary>
    [DefaultExecutionOrder(-11)]
    public class DroneFlight : MonoBehaviour, IMachine
    {
        [System.Serializable]
        public class Rotor { public Transform ring, blade; [HideInInspector] public Vector3 arm; [HideInInspector] public Quaternion ringRest, bladeRest; [HideInInspector] public float spin; [System.NonSerialized] public float tilt, angle; }
        [System.Serializable]
        public class Gun { public Transform mount, barrel; [HideInInspector] public Vector3 pivot, barrelRest, back, muzzle; [HideInInspector] public Quaternion rest; [HideInInspector] public float line; [System.NonSerialized] public float yaw, pitch, slide, slideVelocity; }
        [System.Serializable]
        public struct Contact { public Transform bone; public Vector3 at; }

        [Tooltip("Set by game code; null = looks around.")]
        public Transform target;
        [Tooltip("Set by game code: standing on the ground with still rotors. Clear it to take off.")]
        public bool landed;
        [Tooltip("How high it flies: metres between the ground and the lowest part.")]
        public float height = 2.2f;
        [Tooltip("Seconds between the shots of a burst and between two bursts.")]
        public float shotInterval = 0.11f, burstPause = 0.8f;
        public int burst = 6;
        [Tooltip("Lowest and highest angle of the guns against the body, and how far they turn aside, in degrees.")]
        public float minPitch = -28f, maxPitch = 14f, maxYaw = 8f;
        [Tooltip("Degrees per second.")]
        public float yawSpeed = 170f, rotorSpeed = 1000f;

        /// <summary>A shot: muzzle and direction in the world, and which gun (0 left, 1 right).</summary>
        public event System.Action<Vector3, Vector3, int> Fired;
        /// <summary>0 = rotors still, 1 = full speed; for sound.</summary>
        public float Power { get; private set; } = 1f;
        /// <summary>Height of the body above the ground, in metres.</summary>
        public float Lift => lift;
        public int Shots { get; private set; }
        public bool Crashed { get; private set; }
        public Transform Body => body;
        public Rotor[] Rotors => rotors;
        public Gun[] Guns => guns;
        public bool Dead { get => dead; set { if (value && !dead) Fall(); dead = value; } }

        [SerializeField, HideInInspector] Transform body, eye;
        [SerializeField, HideInInspector] Rotor[] rotors;
        [SerializeField, HideInInspector] Gun[] guns;
        [SerializeField, HideInInspector] Contact[] contacts;       // outermost points of the hard parts, which may touch the ground
        [SerializeField, HideInInspector] Vector3 centre, eyePlace;  // in the root
        [SerializeField, HideInInspector] Quaternion bodyRest, eyeRest;

        bool dead; int next, left; float clock, phase, yaw, aimTilt, engaged, lift, liftVelocity, wait, side, whirl, eyeYaw, eyePitch;
        Vector3 last, velocity, lean, jolt, joltVelocity, shake, shakeVelocity; Vector2 crash;

        /// <summary>Call in the bind pose. Muzzles are in the world, spins +1 or -1: the way each blade has to turn to lift.</summary>
        public void CaptureRest(Transform bodyBone, Transform eyeBone, Rotor[] rotorList, float[] spins, Gun[] gunList, Vector3[] muzzles, Contact[] ground)
        {
            body = bodyBone; eye = eyeBone; rotors = rotorList; guns = gunList; contacts = ground;
            var inv = Quaternion.Inverse(transform.rotation);
            centre = transform.InverseTransformPoint(body.position); bodyRest = inv * body.rotation; eyeRest = inv * eye.rotation; eyePlace = transform.InverseTransformPoint(eye.position);
            for (int i = 0; i < rotors.Length; i++)
            {
                var r = rotors[i]; Vector3 a = transform.InverseTransformPoint(r.ring.position) - centre; a.y = 0f;
                r.arm = a.normalized; r.ringRest = inv * r.ring.rotation; r.bladeRest = inv * r.blade.rotation; r.spin = spins[i];
            }
            for (int i = 0; i < guns.Length; i++)
            {
                var g = guns[i]; g.pivot = transform.InverseTransformPoint(g.mount.position); g.rest = inv * g.mount.rotation; g.barrelRest = g.barrel.localPosition;
                g.back = g.mount.InverseTransformVector(-transform.forward); g.muzzle = g.barrel.InverseTransformPoint(muzzles[i]); g.line = transform.InverseTransformPoint(muzzles[i]).y - g.pivot.y;
            }
        }

        public Vector3 Muzzle(int gun) => guns[gun].barrel.TransformPoint(guns[gun].muzzle);
        public Vector3 Direction(int gun) => guns[gun].mount.rotation * Quaternion.Inverse(guns[gun].rest) * Vector3.forward;

        void Awake() { phase = Random.value * 20f; lift = height; last = transform.position; left = burst; }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push);
            joltVelocity += p * 2.2f + Vector3.down * 0.9f; shakeVelocity += new Vector3(p.z, 0.5f * Mathf.Sign(p.x), -p.x) * 330f;
        }

        public void Plant()
        {
            last = transform.position; velocity = lean = jolt = joltVelocity = shake = shakeVelocity = Vector3.zero; crash = Vector2.zero;
            yaw = aimTilt = engaged = liftVelocity = whirl = 0f; Crashed = false; Power = landed ? 0f : 1f; lift = landed ? 0f : height; wait = 0f; left = burst;
            foreach (var r in rotors) r.tilt = 0f;
            foreach (var g in guns) g.yaw = g.pitch = g.slide = g.slideVelocity = 0f;
        }

        void Fall() { side = Mathf.Sin(phase * 7f) < 0f ? -1f : 1f; liftVelocity = 0.6f; whirl = 0f; Crashed = false; }

        static float Ease(float speed, float dt) => 1f - Mathf.Exp(-speed * dt);

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (body == null || dt <= 0f) return;
            clock += dt; float t = clock + phase;
            bool flying = !dead && !landed && lift > height * 0.8f, shooting = flying && target != null;
            Power = Mathf.MoveTowards(Power, dead || landed ? 0f : 1f, dt / (dead ? 1.6f : 0.7f));

            // it leans into its flight, more so while it speeds up
            Vector3 v = (transform.position - last) / dt; last = transform.position;
            Vector3 before = velocity; velocity = Vector3.Lerp(velocity, v, Ease(7f, dt));
            Vector3 want = transform.InverseTransformDirection(velocity * 7f + (velocity - before) / dt * 4f); want.y = 0f;
            lean = Vector3.Lerp(lean, dead || landed ? Vector3.zero : Vector3.ClampMagnitude(want, 24f), Ease(6f, dt));

            // up and down
            if (dead)
            {
                liftVelocity -= 9.81f * dt; lift += liftVelocity * dt;
                float roll = Crashed ? 1f : Mathf.Clamp01(1f - lift / (height + 0.3f));
                crash = Vector2.Lerp(crash, new Vector2(8f, 26f * side) * (0.35f + 0.65f * roll), Ease(Crashed ? 9f : 4f, dt));
                whirl = Mathf.MoveTowards(whirl, Crashed ? 0f : 300f, dt * (Crashed ? 900f : 700f)); yaw += whirl * side * dt;
            }
            else
            {
                float to = landed ? -0.3f : Power < 0.6f ? lift : height;
                lift = Mathf.SmoothDamp(lift, to, ref liftVelocity, landed ? 0.5f : 0.35f, 4f, dt);
            }

            // turning to the target; the body tips a little so that the guns can reach further down
            float wantYaw = 0f, wantTilt = landed ? -5f : 0f;
            if (shooting)
            {
                Vector3 d = transform.InverseTransformPoint(target.position) - (centre + Vector3.up * lift);
                wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; wantTilt = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg * 0.4f, -8f, 18f);
            }
            if (!dead)
            {
                yaw = Mathf.Repeat(yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, wantYaw) * Ease(8f, dt), -yawSpeed * dt, yawSpeed * dt) + 180f, 360f) - 180f;
                aimTilt = Mathf.Lerp(aimTilt, wantTilt, Ease(5f, dt)); engaged = Mathf.MoveTowards(engaged, shooting ? 1f : 0f, dt * 1.5f);
            }

            // springs for blows and recoil
            jolt += joltVelocity * dt; joltVelocity += (-70f * jolt - 9f * joltVelocity) * dt;
            shake += shakeVelocity * dt; shakeVelocity += (-110f * shake - 11f * shakeVelocity) * dt;

            float air = dead ? 0f : Mathf.Clamp01(lift / height) * Power;
            Vector3 float3 = new Vector3(Mathf.Sin(t * 1.1f) * 0.035f + Mathf.Sin(t * 1.3f) * 0.11f * engaged, Mathf.Sin(t * 1.9f) * 0.045f + Mathf.Sin(t * 3.3f) * 0.012f, Mathf.Sin(t * 0.83f) * 0.03f) * air;
            Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up); Vector3 tip = Quaternion.Inverse(turn) * lean;     // lean as seen by the body
            Quaternion pose = turn * Quaternion.Euler(tip.z + aimTilt + shake.x + crash.x + Mathf.Sin(t * 1.7f) * 1.1f * air, shake.y, -tip.x + shake.z + crash.y + Mathf.Sin(t * 1.1f + 0.6f) * (1.4f + 2f * engaged) * air);
            Vector3 place = centre + Vector3.up * lift + float3 + jolt;
            body.SetPositionAndRotation(transform.TransformPoint(place), transform.rotation * pose * bodyRest);
            Quaternion toBody = Quaternion.Inverse(bodyRest);

            for (int i = 0; i < rotors.Length; i++)
            {
                var r = rotors[i]; float tilt = 0f;
                if (!dead) tilt = Mathf.Clamp(Vector3.Dot(tip, r.arm) * 0.9f + Mathf.Sin(t * 2.3f + i * 1.7f) * 1.6f + shake.x * r.arm.z * 0.6f - shake.z * r.arm.x * 0.6f, -26f, 26f) * Power;
                else if (Crashed) { float low = Mathf.Asin(-(pose * r.arm).y) * Mathf.Rad2Deg; tilt = low > 0f ? -0.3f * low : 14f; }    // bent up by the ground, or hanging
                r.tilt = Mathf.Lerp(r.tilt, tilt, Ease(dead ? 12f : 9f, dt));
                r.ring.localRotation = toBody * Quaternion.AngleAxis(r.tilt, Vector3.Cross(Vector3.up, r.arm)) * r.ringRest;
                r.angle = Mathf.Repeat(r.angle + rotorSpeed * Power * r.spin * dt, 360f);
                r.blade.localRotation = Quaternion.Inverse(r.ringRest) * Quaternion.AngleAxis(r.angle, Vector3.up) * r.bladeRest;
            }

            // the ground stops everything that hangs down
            if (dead || lift < 0.6f)
            {
                float low = float.MaxValue;
                foreach (var c in contacts) low = Mathf.Min(low, transform.InverseTransformPoint(c.bone.TransformPoint(c.at)).y);
                if (low < 0f)
                {
                    body.position += transform.up * -low; lift -= low;
                    if (dead && liftVelocity < 0f) { if (!Crashed) { Crashed = true; shakeVelocity += new Vector3(90f, 0f, -60f * side); } liftVelocity = liftVelocity < -1.5f ? -liftVelocity * 0.28f : 0f; }
                    else if (!dead) liftVelocity = Mathf.Max(0f, liftVelocity);
                }
            }

            Vector3 at = transform.InverseTransformPoint(body.position); Quaternion inv = Quaternion.Inverse(pose);
            Vector3 See(Vector3 rest) => inv * (transform.InverseTransformPoint(target.position) - (at + pose * (rest - centre)));    // from a joint to the target, in the upright body

            float lookYaw = Mathf.Sin(t * 0.9f) * 9f, lookPitch = Mathf.Sin(t * 0.6f) * 4f;
            if (shooting) { Vector3 d = See(eyePlace); lookYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; lookPitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; }
            if (dead || landed) lookYaw = lookPitch = 0f;
            eyeYaw = Mathf.Lerp(eyeYaw, Mathf.Clamp(lookYaw, -10f, 10f), Ease(7f, dt)); eyePitch = Mathf.Lerp(eyePitch, Mathf.Clamp(lookPitch, -10f, 6f), Ease(7f, dt));
            eye.localRotation = toBody * Quaternion.Euler(-eyePitch, eyeYaw, 0f) * eyeRest;

            bool aimed = shooting;
            foreach (var g in guns)
            {
                float gy = 0f, gp = 0f;
                if (shooting)
                {
                    Vector3 d = See(g.pivot); float flat = new Vector2(d.x, d.z).magnitude;
                    gy = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; gp = (Mathf.Atan2(d.y, flat) - Mathf.Asin(Mathf.Clamp(g.line / Mathf.Max(d.magnitude, 0.2f), -1f, 1f))) * Mathf.Rad2Deg;
                    aimed &= Mathf.Abs(gy) < maxYaw && gp > minPitch && gp < maxPitch;
                }
                else if (dead) gp = -14f;
                gy = Mathf.Clamp(gy, -maxYaw, maxYaw); gp = Mathf.Clamp(gp, minPitch, maxPitch);
                float step = Mathf.Lerp(90f, 400f, engaged) * dt; g.yaw = Mathf.MoveTowards(g.yaw, gy, step); g.pitch = Mathf.MoveTowards(g.pitch, gp, step);
                aimed &= Mathf.Abs(g.yaw - gy) + Mathf.Abs(g.pitch - gp) < 1f;
                g.mount.localRotation = toBody * Quaternion.Euler(-g.pitch, g.yaw, 0f) * g.rest;
                g.slide = Mathf.SmoothDamp(g.slide, 0f, ref g.slideVelocity, 0.05f, Mathf.Infinity, dt); g.barrel.localPosition = g.barrelRest + g.back * g.slide;
            }

            wait = Mathf.Max(0f, wait - dt);
            if (!shooting) left = burst;
            if (!aimed || wait > 0f) return;
            Fired?.Invoke(Muzzle(next), Direction(next), next);
            guns[next].slide = 0.035f; guns[next].slideVelocity = 0f; shakeVelocity += new Vector3(-9f, next == 0 ? -7f : 7f, 0f); joltVelocity += turn * Vector3.back * 0.05f;
            next = 1 - next; Shots++; wait = --left > 0 ? shotInterval : burstPause; if (left <= 0) left = burst;
        }
    }
}
