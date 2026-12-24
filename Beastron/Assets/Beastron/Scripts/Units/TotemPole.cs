using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// War totem: a pole of three carved blocks (bear, wolf, ram) on a stone base. The blocks turn on each other: the ram looks for the target, the ones below follow part of the way.
    /// The gem on the ram's forehead charges and shoots at the ground or the air. Every few seconds a wave runs up the pole and the rune bands spin: the aura that speeds up allies.
    /// After being placed the blocks drop onto the base one by one; destroyed, the bear stays as a leaning stump and the other two tumble down beside it.
    /// All poses are worked out in the space of the root (forward = +z). Runs before the charms, which hang on <see cref="SpringChain"/>.
    /// </summary>
    [DefaultExecutionOrder(-11)]
    public class TotemPole : MonoBehaviour, IMachine
    {
        [Tooltip("Set by game code; null = looks around.")]
        public Transform target;
        [Tooltip("Set by game code: only the base stands there. Clear it to let the blocks drop.")]
        public bool folded;
        [Tooltip("Degrees per second the ram turns.")]
        public float yawSpeed = 200f;
        [Tooltip("Share of the ram's turn that the bear and the wolf follow.")]
        public float bearShare = 0.25f, wolfShare = 0.6f;
        [Tooltip("Furthest the whole pole leans up or down to a target, in degrees.")]
        public float maxPitch = 7f;
        [Tooltip("Seconds between shots, and how long the charge before a shot takes.")]
        public float interval = 1.5f, chargeTime = 0.6f;
        [Tooltip("Seconds between two waves of the aura.")]
        public float pulseEvery = 4f;
        [Tooltip("Seconds from one block landing to the next while being built, and the height they drop from.")]
        public float buildStep = 0.45f, dropHeight = 2.4f;

        /// <summary>A shot: the gem and the point aimed at, in the world.</summary>
        public event System.Action<Vector3, Vector3> Fired;
        /// <summary>A wave of the aura leaves the top of the pole.</summary>
        public event System.Action Pulsed;

        /// <summary>0..1 while charging, for glow and sound.</summary>
        public float Charge { get; private set; }
        /// <summary>1 = only the base, 0 = ready.</summary>
        public float Fold => 1f - Mathf.Clamp01(built / BuildTime);
        public float Yaw => yaw[2];
        public int Shots { get; private set; }
        public int Pulses { get; private set; }
        public Vector3 Muzzle => blocks[2].TransformPoint(gem);
        /// <summary>The way the ram faces, in the world.</summary>
        public Vector3 Direction => blocks[2].TransformDirection(gemForward);
        public Transform Body => body;
        public bool Dead { get => dead; set { if (value && !dead) Break(); dead = value; if (!value) broken = 0f; } }

        [SerializeField, HideInInspector] Transform body;
        [SerializeField, HideInInspector] Transform[] blocks, horns, bands;                     // bear, wolf, ram; left, right; low, middle
        [SerializeField, HideInInspector] Vector3[] place, hornPlace, bandPlace;               // joints in the root
        [SerializeField, HideInInspector] Quaternion[] turn, hornTurn, bandTurn;               // in the root
        [SerializeField, HideInInspector] Vector3 gem, gemForward, gemPlace;
        [SerializeField, HideInInspector] Vector3[] wolfPoints, ramPoints;                      // outermost points, seen from the joint, in the root

        const float Gravity = 9.81f;
        float BuildTime => buildStep * 3f + 0.45f;
        readonly float[] yaw = new float[3], bounce = new float[3], bounceVelocity = new float[3], spin = new float[2], spinSpeed = new float[2];
        readonly Vector3[] at = new Vector3[3], fromAt = new Vector3[3]; readonly Quaternion[] facing = new Quaternion[3], from = new Quaternion[3];
        readonly bool[] landed = new bool[3]; readonly float[] restAngle = new float[3], restRoll = new float[3];
        Vector2 lean, leanVelocity, lastPush = new Vector2(0.35f, 1f); Vector3 fall;
        float built = 100f, clock, wait, pulseClock, wave = 10f, pitch, broken; bool dead, wasFolded;

        /// <summary>Call in the bind pose; the gem is in the world.</summary>
        public void CaptureRest(Transform bodyBone, Transform[] blockBones, Transform[] hornBones, Transform[] bandBones, Vector3 gemPoint, Vector3[] wolf, Vector3[] ram)
        {
            body = bodyBone; blocks = blockBones; horns = hornBones; bands = bandBones; wolfPoints = wolf; ramPoints = ram;
            var inv = Quaternion.Inverse(transform.rotation);
            place = System.Array.ConvertAll(blocks, b => transform.InverseTransformPoint(b.position)); turn = System.Array.ConvertAll(blocks, b => inv * b.rotation);
            hornPlace = System.Array.ConvertAll(horns, b => transform.InverseTransformPoint(b.position)); hornTurn = System.Array.ConvertAll(horns, b => inv * b.rotation);
            bandPlace = System.Array.ConvertAll(bands, b => transform.InverseTransformPoint(b.position)); bandTurn = System.Array.ConvertAll(bands, b => inv * b.rotation);
            gemPlace = transform.InverseTransformPoint(gemPoint); gem = blocks[2].InverseTransformPoint(gemPoint); gemForward = blocks[2].InverseTransformDirection(transform.forward);
        }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push); lastPush = new Vector2(p.x, p.z);
            leanVelocity += lastPush * 26f;
            for (int i = 0; i < 3; i++) bounceVelocity[i] += 0.25f + 0.1f * i;
        }

        public void Plant()
        {
            dead = false; broken = 0f; built = folded ? 0f : 100f; lean = leanVelocity = Vector2.zero; pitch = Charge = wait = pulseClock = 0f; wave = 10f; wasFolded = folded;
            for (int i = 0; i < 3; i++) { yaw[i] = bounce[i] = bounceVelocity[i] = 0f; landed[i] = !folded; }
        }

        void Break()
        {
            broken = 0f; fall = new Vector3(lastPush.x, 0f, lastPush.y); fall = fall.sqrMagnitude < 0.01f ? Vector3.forward : fall.normalized;
            for (int i = 0; i < 3; i++) { fromAt[i] = at[i]; from[i] = facing[i]; }
            Settle(1, wolfPoints); Settle(2, ramPoints);
        }

        // where each block falls: the ram the way of the last blow, the wolf to the side of it
        Vector3 Way(int i) => i == 2 ? fall : Quaternion.AngleAxis(-115f, Vector3.up) * fall;

        Quaternion Lying(int i, float angle, float roll) => Quaternion.AngleAxis(roll, Way(i)) * Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, Way(i))) * from[i];

        // how a block comes to rest: the roll and slope that bring its middle lowest, so that it does not balance on its snout
        void Settle(int i, Vector3[] points)
        {
            Vector3 middle = Vector3.zero; foreach (var q in points) middle += q / points.Length;
            float best = float.MaxValue;
            for (float a = 70f; a <= 110f; a += 4f) for (float r = -110f; r <= 110f; r += 5f)
            {
                var turned = Lying(i, a, r); float low = float.MaxValue; foreach (var q in points) low = Mathf.Min(low, (turned * q).y);
                float height = (turned * middle).y - low + Mathf.Abs(r) * 0.0002f;
                if (height < best) { best = height; restAngle[i] = a; restRoll[i] = r; }
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (body == null || dt <= 0f) return;
            clock += dt;
            if (folded && !wasFolded) Plant();
            wasFolded = folded;
            if (!folded) built += dt;
            if (dead) { Charge = 0f; Tumble(dt); }
            else Stand(dt);
            Write();
        }

        void Stand(float dt)
        {
            bool ready = !folded && built >= BuildTime, shooting = ready && target != null;

            // where to look: at the target, or slowly from side to side with a stop at each end
            Vector3 d = shooting ? transform.InverseTransformPoint(target.position) - new Vector3(0f, gemPlace.y, 0f) : Vector3.forward;
            float look = shooting ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : ready ? Mathf.Clamp(Mathf.Sin(clock * 0.8f) * 1.6f, -1f, 1f) * 32f : 0f;
            for (int i = 2; i >= 0; i--)
            {
                float goal = i == 2 ? look : yaw[2] * (i == 1 ? wolfShare : bearShare), speed = yawSpeed * (shooting ? 1f : 0.3f) * dt;
                if (i < 2 && !shooting && ready) goal = -yaw[2] * (i == 1 ? 0.5f : 0.2f);          // idle: they grind against each other
                yaw[i] = Mathf.Repeat(yaw[i] + Mathf.Clamp(Mathf.DeltaAngle(yaw[i], goal) * (1f - Mathf.Exp(-9f * dt)), -speed, speed) + 180f, 360f) - 180f;
            }
            float wantPitch = shooting ? Mathf.Clamp(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch) : 0f;
            pitch += (wantPitch - pitch) * (1f - Mathf.Exp(-6f * dt));

            // charge and fire
            wait = Mathf.Max(0f, wait - dt); bool fire = false;
            if (!shooting) Charge = Mathf.MoveTowards(Charge, 0f, dt * 3f);
            else if (Charge > 0f || wait <= 0f && Mathf.Abs(Mathf.DeltaAngle(yaw[2], look)) < 2f) { Charge = Mathf.Min(1f, Charge + dt / chargeTime); fire = Charge >= 1f; }

            // the aura: a wave from the bear up to the ram
            wave += dt;
            if (ready) pulseClock += dt;
            if (pulseClock >= pulseEvery) { pulseClock = 0f; wave = 0f; Pulses++; Pulsed?.Invoke(); spinSpeed[0] = 420f; spinSpeed[1] = -420f; }
            for (int k = 0; k < 2; k++) { spinSpeed[k] *= Mathf.Exp(-1.6f * dt); spin[k] = Mathf.Repeat(spin[k] + (spinSpeed[k] + (k == 0 ? 8f : -8f)) * dt, 360f); }

            // the pole sways like a stiff spring; blocks hop and fall back
            leanVelocity += (-170f * lean - 9f * leanVelocity) * dt; lean += leanVelocity * dt;
            for (int i = 0; i < 3; i++)
            {
                if (bounce[i] > 0f || bounceVelocity[i] > 0f) { bounceVelocity[i] -= Gravity * dt; bounce[i] += bounceVelocity[i] * dt; }
                if (bounce[i] <= 0f) { bounce[i] = 0f; bounceVelocity[i] = bounceVelocity[i] < -0.35f ? -0.3f * bounceVelocity[i] : 0f; }
            }

            float yawRad = yaw[2] * Mathf.Deg2Rad; Vector2 ahead = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad)), tilt = lean - ahead * pitch;
            Vector3 joint = place[0]; Quaternion below = Quaternion.identity; Vector3 axis = new Vector3(tilt.y, 0f, -tilt.x); float angle = axis.magnitude;
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) joint = at[i - 1] + facing[i - 1] * (place[i] - place[i - 1]);
                float rise = 0.055f * Bump(wave - 0.13f * i, 0.4f), twist = (i == 1 ? -9f : i == 2 && shooting ? 0f : 9f) * Bump(wave - 0.13f * i, 0.55f);
                Quaternion leaning = angle > 1e-4f ? Quaternion.AngleAxis(angle * (i + 1) / 3f, axis / angle) : Quaternion.identity;
                facing[i] = leaning * Quaternion.AngleAxis(yaw[i] + twist, Vector3.up);
                at[i] = joint + below * Vector3.up * (rise + bounce[i] + Drop(i));
                below = leaning;
            }
            if (!fire) return;
            Shots++; Charge = 0f; wait = interval - chargeTime;
            Fired?.Invoke(Muzzle, target.position);
            leanVelocity -= ahead * 34f; bounceVelocity[2] += 0.55f;
        }

        // height of a block above its seat while the totem is being built; landing shakes what is below
        float Drop(int i)
        {
            if (folded) return dropHeight;
            float fallTime = Mathf.Sqrt(2f * dropHeight / Gravity), t = built - buildStep * i;
            if (t >= fallTime)
            {
                if (!landed[i]) { landed[i] = true; bounceVelocity[i] = 0.7f; leanVelocity += new Vector2(i == 1 ? -9f : 9f, 6f); }
                return 0f;
            }
            return dropHeight - 0.5f * Gravity * Mathf.Max(0f, t) * Mathf.Max(0f, t);
        }

        float Size(int i) => folded ? 0.001f : Mathf.Clamp(Mathf.SmoothStep(0f, 1f, (built - buildStep * i) / 0.22f), 0.001f, 1f);

        static float Bump(float t, float time) => t <= 0f || t >= time ? 0f : Mathf.Pow(Mathf.Sin(Mathf.PI * t / time), 2f);

        void Tumble(float dt)
        {
            broken += dt;
            for (int k = 0; k < 2; k++) { spinSpeed[k] *= Mathf.Exp(-4f * dt); spin[k] += spinSpeed[k] * dt; }
            // the stump cracks loose in the base and stays leaning
            float c = Mathf.Clamp01(broken / 0.35f); c = 1f - (1f - c) * (1f - c);
            facing[0] = Quaternion.AngleAxis(9f * c, Vector3.Cross(Vector3.up, fall)) * from[0]; at[0] = Vector3.Lerp(fromAt[0], place[0], c);
            Topple(1, 1.0f, wolfPoints); Topple(2, 1.0f, ramPoints);
        }

        // a block tips over while it falls, lands lying down outside the base, hops once and rocks until it is still
        void Topple(int i, float distance, Vector3[] points)
        {
            Vector3 way = Way(i); float down = Mathf.Sqrt(2f * fromAt[i].y / Gravity) * 1.1f, t = broken / down, after = broken - down;
            float angle = t < 1f ? (restAngle[i] - 4f) * Mathf.Pow(t, 1.4f) : restAngle[i] - 4f * Mathf.Exp(-5f * after) * Mathf.Cos(after * 13f), roll = after > 0f ? restRoll[i] * (1f - Mathf.Exp(-4.5f * after) * (Mathf.Cos(after * 7f) + 0.64f * Mathf.Sin(after * 7f))) : 0f;
            facing[i] = Lying(i, angle, roll);
            float slide = Mathf.Min(1f, t) + (after > 0f ? 0.12f * (1f - Mathf.Exp(-4f * after)) : 0f);
            Vector3 p = Vector3.Lerp(new Vector3(fromAt[i].x, 0f, fromAt[i].z), way * distance, Mathf.Min(1f, slide)) + way * Mathf.Max(0f, slide - 1f);
            float low = 0f; foreach (var q in points) low = Mathf.Min(low, (facing[i] * q).y);
            float hop = after > 0f && after < 0.3f ? 1.4f * after - 0.5f * Gravity * 0.95f * after * after : 0f;
            p.y = Mathf.Max(-low + Mathf.Max(0f, hop), fromAt[i].y * (1f - t * t)); at[i] = p;
        }

        void Write()
        {
            for (int i = 0; i < 3; i++)
            {
                blocks[i].localScale = Vector3.one * (i == 0 ? Size(0) : Mathf.Min(1f, Size(i) / Mathf.Max(0.001f, Size(i - 1))));
                blocks[i].SetPositionAndRotation(transform.TransformPoint(at[i]), transform.rotation * facing[i] * turn[i]);
            }
            float flap = dead ? 0f : 5f * Bump(wave - 0.26f, 0.5f) + 20f * bounce[2];
            for (int k = 0; k < 2; k++)
            {
                // the horns lift with the wave, the bands turn about the pole
                horns[k].rotation = transform.rotation * facing[2] * Quaternion.AngleAxis((hornPlace[k].x > 0f ? 1f : -1f) * flap, Vector3.forward) * hornTurn[k];
                Quaternion under = k == 0 ? Quaternion.identity : facing[0]; Vector3 seat = k == 0 ? bandPlace[0] : at[0] + facing[0] * (bandPlace[1] - place[0]);
                bands[k].SetPositionAndRotation(transform.TransformPoint(seat), transform.rotation * under * Quaternion.AngleAxis(spin[k], Vector3.up) * bandTurn[k]);
            }
        }
    }
}
