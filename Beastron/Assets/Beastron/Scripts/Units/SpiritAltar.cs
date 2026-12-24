using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Beastfolk headquarters: a stepped altar with a totem pole, an eagle with spread wings on top (two banners hang from them) and a ring of six tusks.
    /// The tusks breathe in a slow wave, the eagle looks about. With a target the eagle turns to it, the tusks close in while the spirit gathers
    /// and spring open when the bolt leaves the eagle's beak: <see cref="Fired"/>.
    /// Just placed, pole and tusks grow out of the altar; destroyed, the tusks fall outwards, the pole leans and the eagle hangs its head.
    /// All poses are worked out in the space of the root (forward = +z). Runs before the banners (<see cref="SpringChain"/>).
    /// </summary>
    [DefaultExecutionOrder(-12)]
    public class SpiritAltar : MonoBehaviour, IMachine
    {
        [Tooltip("Set by game code; null = nothing to shoot at.")]
        public Transform target;
        [Tooltip("Set by game code: only the altar stands there. Clear it to raise the totem.")]
        public bool folded;
        [Tooltip("Seconds between shots, and how long the spirit gathers before a shot.")]
        public float interval = 1.6f, chargeTime = 0.6f;
        [Tooltip("Degrees per second the eagle turns.")]
        public float turnSpeed = 220f;
        [Tooltip("Degrees the tusks breathe, close in while charging, and spring open at the shot.")]
        public float breath = 1.6f, close = 9f, spring = 7f;
        [Tooltip("Strength of the wind in the banners, in degrees.")]
        public float wind = 6f;
        public float buildTime = 1.6f;
        [Tooltip("Destroyed: how far the tusks fall outwards, the pole leans and the eagle tips over, in degrees.")]
        public float deadTusk = 58f, deadLean = 13f, deadEagle = 30f;

        /// <summary>A shot: the eagle's beak and the point aimed at, in the world.</summary>
        public event System.Action<Vector3, Vector3> Fired;

        /// <summary>0..1 while the spirit gathers, for glow and sound.</summary>
        public float Charge { get; private set; }
        /// <summary>1 = only the altar, 0 = ready.</summary>
        public float Fold => fold;
        public float Yaw => yaw;
        public int Shots { get; private set; }
        public Vector3 Muzzle => eagle.TransformPoint(beak);
        /// <summary>Where the eagle looks, in the world.</summary>
        public Vector3 Direction => eagle.TransformDirection(eagleForward);
        /// <summary>How far the tusks lean inwards now, in degrees (the first tusk), for the capture log.</summary>
        public float Lean { get; private set; }
        public Transform Body => body;
        public bool Dead { get => dead; set { if (value && !dead) broken = 0f; dead = value; } }

        [SerializeField, HideInInspector] Transform body, pole, eagle;
        [SerializeField, HideInInspector] Transform[] tusks;
        [SerializeField, HideInInspector] SpringChain[] banners;
        [SerializeField, HideInInspector] Quaternion bodyTurn, poleTurn, eagleTurn;   // in the root
        [SerializeField, HideInInspector] Quaternion[] tuskTurn;
        [SerializeField, HideInInspector] Vector3 polePlace, beak, eagleForward;      // in the root, the eagle, the eagle
        [SerializeField, HideInInspector] Vector3[] tuskPlace;                        // in the root
        [SerializeField, HideInInspector] Vector3 poleSize, tuskSize;

        float fold, clock, yaw, wait, broken, kick; bool dead;
        Vector2 shake, shakeVelocity, lastPush = new Vector2(0.4f, 1f);

        /// <summary>Call in the bind pose; the beak is in the world.</summary>
        public void CaptureRest(Transform bodyBone, Transform poleBone, Transform eagleBone, Transform[] tuskBones, SpringChain[] bannerChains, Vector3 beakPoint)
        {
            body = bodyBone; pole = poleBone; eagle = eagleBone; tusks = tuskBones; banners = bannerChains;
            var inv = Quaternion.Inverse(transform.rotation);
            bodyTurn = inv * body.rotation; poleTurn = inv * pole.rotation; eagleTurn = inv * eagle.rotation;
            polePlace = transform.InverseTransformPoint(pole.position); beak = eagle.InverseTransformPoint(beakPoint); eagleForward = eagle.InverseTransformDirection(transform.forward);
            poleSize = pole.localScale; tuskSize = tusks[0].localScale;
            tuskTurn = new Quaternion[tusks.Length]; tuskPlace = new Vector3[tusks.Length];
            for (int i = 0; i < tusks.Length; i++) { tuskTurn[i] = inv * tusks[i].rotation; tuskPlace[i] = transform.InverseTransformPoint(tusks[i].position); }
        }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push); lastPush = new Vector2(p.x, p.z);
            shakeVelocity += lastPush * 30f;
        }

        public void Plant()
        {
            dead = false; broken = 0f; fold = folded ? 1f : 0f; yaw = wait = Charge = kick = 0f; shake = shakeVelocity = Vector2.zero;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (body == null || dt <= 0f) return;
            clock += dt;
            fold = Mathf.MoveTowards(fold, folded ? 1f : 0f, dt / Mathf.Max(0.01f, buildTime));
            shakeVelocity += (-260f * shake - 11f * shakeVelocity) * dt; shake += shakeVelocity * dt;
            kick += -kick * (1f - Mathf.Exp(-6f * dt));
            if (dead) { broken += dt; Charge = 0f; } else Work(dt);
            Write();
        }

        void Work(float dt)
        {
            bool ready = fold <= 0f, shooting = ready && target != null;
            float want = 0f;
            if (shooting) { Vector3 d = transform.InverseTransformPoint(target.position); want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
            else if (ready) want = Mathf.Clamp(Mathf.Sin(clock * 0.5f) * 1.4f, -1f, 1f) * 30f;
            float turn = turnSpeed * (shooting ? 1f : 0.12f) * dt;
            yaw = Mathf.Repeat(yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, want) * (1f - Mathf.Exp(-10f * dt)), -turn, turn) + 180f, 360f) - 180f;

            wait = Mathf.Max(0f, wait - dt);
            if (!shooting) { Charge = Mathf.MoveTowards(Charge, 0f, dt * 3f); return; }
            if (wait > 0f) return;
            Charge = Mathf.Min(1f, Charge + dt / Mathf.Max(0.01f, chargeTime));
            if (Charge < 1f || Mathf.Abs(Mathf.DeltaAngle(yaw, want)) > 1f) return;     // the eagle looks at the target before it lets go
            Shots++; Fired?.Invoke(Muzzle, target.position);
            Charge = 0f; wait = interval - chargeTime; kick = 1f;
        }

        static Quaternion Wobble(Vector2 s, float gain) => s.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.AngleAxis(s.magnitude * gain, new Vector3(s.y, 0f, -s.x).normalized);

        void Write()
        {
            float grown = Mathf.SmoothStep(0f, 1f, 1f - fold);
            float c = dead ? 1f - Mathf.Pow(1f - Mathf.Clamp01(broken / 0.7f), 2f) : 0f, sag = dead ? Mathf.SmoothStep(0f, 1f, broken / 1.3f) : 0f;
            Vector3 fall = new Vector3(lastPush.x, 0f, lastPush.y); fall = fall.sqrMagnitude < 0.01f ? Vector3.forward : fall.normalized;
            Vector3 across = Vector3.Cross(Vector3.up, fall);

            body.rotation = transform.rotation * Wobble(shake, 0.1f) * bodyTurn;

            Quaternion stem = Quaternion.AngleAxis(deadLean * sag, across) * Wobble(shake, 0.5f) * Quaternion.AngleAxis(Mathf.Sin(clock * 0.9f) * 0.35f * (1f - c), Vector3.forward);
            pole.SetPositionAndRotation(transform.TransformPoint(polePlace + Vector3.down * (0.5f * (1f - grown) + 0.1f * sag)), transform.rotation * stem * poleTurn);
            pole.localScale = poleSize * Mathf.Max(0.001f, grown);

            // the eagle turns on the pole; it nods forward as the spirit gathers and throws its head back with the bolt
            Quaternion look = Quaternion.AngleAxis(yaw, Vector3.up);
            float nod = 5f * Charge - 9f * kick + deadEagle * c;
            eagle.rotation = transform.rotation * stem * look * Quaternion.AngleAxis(nod, Vector3.right) * Wobble(shake, 0.4f) * eagleTurn;

            for (int i = 0; i < tusks.Length; i++)
            {
                Vector3 outward = new Vector3(tuskPlace[i].x, 0f, tuskPlace[i].z).normalized;
                float wave = Mathf.Sin(clock * 1.1f - i * 2f * Mathf.PI / tusks.Length);
                float inward = (breath * wave + close * Mathf.SmoothStep(0f, 1f, Charge) - spring * kick) * (1f - c);
                float down = deadTusk * (0.75f + 0.25f * Mathf.Sin(i * 2.4f + 1f)) * Mathf.Clamp01((dead ? broken : 0f) / (0.7f + 0.12f * i)); down *= down / Mathf.Max(1f, deadTusk);   // slow at first, then it goes
                if (i == 0) Lean = inward - down;
                Quaternion turn = Quaternion.AngleAxis(down - inward, Vector3.Cross(Vector3.up, outward)) * Wobble(shake, 0.9f);
                tusks[i].SetPositionAndRotation(transform.TransformPoint(tuskPlace[i] + Vector3.down * (0.45f * (1f - grown) + 0.1f * sag)), transform.rotation * turn * tuskTurn[i]);
                tusks[i].localScale = tuskSize * Mathf.Max(0.001f, grown);
            }

            for (int i = 0; i < banners.Length; i++)
            {
                float gust = 0.55f + 0.45f * Mathf.Sin(clock * 1.7f + i * 2.1f) + 0.3f * Mathf.Sin(clock * 4.3f + i * 1.3f);
                banners[i].turn = transform.rotation * Quaternion.AngleAxis(dead ? 0f : wind * gust, Vector3.right) * Quaternion.Inverse(transform.rotation);
            }
        }
    }
}
