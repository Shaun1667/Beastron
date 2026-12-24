using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Robot headquarters: a caged reactor on a plinth, four pylons at the corners and an antenna on top. The pylons pump in turn, the reactor swells with them.
    /// With a target it charges (pumping faster, the antenna leaning over) and lets a bolt go from the antenna tip: <see cref="Fired"/>.
    /// Just placed, reactor and pylons rise out of the plinth; destroyed, the reactor sinks and tips, the pylons fall outwards and the antenna topples.
    /// All poses are worked out in the space of the root (forward = +z).
    /// </summary>
    [DefaultExecutionOrder(-12)]
    public class ReactorCore : MonoBehaviour, IMachine
    {
        [Tooltip("Set by game code; null = nothing to shoot at.")]
        public Transform target;
        [Tooltip("Set by game code: only the plinth stands there. Clear it to raise the core.")]
        public bool folded;
        [Tooltip("Seconds between shots, and how long the charge before a shot takes.")]
        public float interval = 1.6f, chargeTime = 0.6f;
        [Tooltip("Pump strokes of a pylon per second, and how far it sinks.")]
        public float pumpRate = 0.45f, pumpDepth = 0.07f;
        [Tooltip("How much the reactor swells with the pumps, and more while charging.")]
        public float pulse = 0.012f, chargeSwell = 0.03f;
        [Tooltip("Degrees the antenna leans to the target while charging, and how far it jumps back at a shot.")]
        public float antennaLean = 7f, antennaKick = 0.12f;
        public float buildTime = 1.6f;
        [Tooltip("Destroyed: how far the reactor sinks and tips (degrees), how far the pylons fall outwards and the antenna topples.")]
        public float deadDrop = 0.3f, deadLean = 11f, deadPylon = 20f, deadAntenna = 62f;

        /// <summary>A shot: the antenna tip and the point aimed at, in the world.</summary>
        public event System.Action<Vector3, Vector3> Fired;

        /// <summary>0..1 while charging, for glow and sound.</summary>
        public float Charge { get; private set; }
        /// <summary>1 = only the plinth, 0 = ready.</summary>
        public float Fold => fold;
        public int Shots { get; private set; }
        public Vector3 Muzzle => antenna.TransformPoint(tip);
        /// <summary>Size of the reactor against its rest size, for the capture log.</summary>
        public float Swell { get; private set; } = 1f;
        public Transform Body => body;
        public bool Dead { get => dead; set { if (value && !dead) broken = 0f; dead = value; } }

        [SerializeField, HideInInspector] Transform body, reactor, antenna;
        [SerializeField, HideInInspector] Transform[] pylons;
        [SerializeField, HideInInspector] Quaternion bodyTurn, reactorTurn, antennaTurn;   // in the root
        [SerializeField, HideInInspector] Quaternion[] pylonTurn;
        [SerializeField, HideInInspector] Vector3 reactorPlace, antennaPlace, tip;         // in the root, the reactor, the antenna
        [SerializeField, HideInInspector] Vector3[] pylonPlace;                            // in the root
        [SerializeField, HideInInspector] Vector3 reactorSize, pylonSize;

        float fold, clock, phase, wait, broken, kick, lean; bool dead;
        Vector2 shake, shakeVelocity, lastPush = new Vector2(0.4f, 1f), toTarget = Vector2.up;

        /// <summary>Call in the bind pose; the antenna tip is in the world.</summary>
        public void CaptureRest(Transform bodyBone, Transform reactorBone, Transform antennaBone, Transform[] pylonBones, Vector3 tipPoint)
        {
            body = bodyBone; reactor = reactorBone; antenna = antennaBone; pylons = pylonBones;
            var inv = Quaternion.Inverse(transform.rotation);
            bodyTurn = inv * body.rotation; reactorTurn = inv * reactor.rotation; antennaTurn = inv * antenna.rotation;
            reactorPlace = transform.InverseTransformPoint(reactor.position); antennaPlace = reactor.InverseTransformPoint(antenna.position); tip = antenna.InverseTransformPoint(tipPoint);
            reactorSize = reactor.localScale; pylonSize = pylons[0].localScale;
            pylonTurn = new Quaternion[pylons.Length]; pylonPlace = new Vector3[pylons.Length];
            for (int i = 0; i < pylons.Length; i++) { pylonTurn[i] = inv * pylons[i].rotation; pylonPlace[i] = transform.InverseTransformPoint(pylons[i].position); }
        }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push); lastPush = new Vector2(p.x, p.z);
            shakeVelocity += lastPush * 30f;
        }

        public void Plant()
        {
            dead = false; broken = 0f; fold = folded ? 1f : 0f; wait = Charge = kick = lean = 0f; shake = shakeVelocity = Vector2.zero;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (body == null || dt <= 0f) return;
            clock += dt;
            fold = Mathf.MoveTowards(fold, folded ? 1f : 0f, dt / Mathf.Max(0.01f, buildTime));
            shakeVelocity += (-260f * shake - 11f * shakeVelocity) * dt; shake += shakeVelocity * dt;
            kick += -kick * (1f - Mathf.Exp(-7f * dt));
            if (dead) { broken += dt; Charge = 0f; } else Work(dt);
            lean = Mathf.MoveTowards(lean, dead ? 0f : Charge, dt * 4f);
            Write();
        }

        void Work(float dt)
        {
            bool shooting = fold <= 0f && target != null;
            phase += dt * pumpRate * (1f + 2.5f * Charge) * (1f - fold);
            wait = Mathf.Max(0f, wait - dt);
            if (!shooting) { Charge = Mathf.MoveTowards(Charge, 0f, dt * 3f); return; }
            Vector3 d = transform.InverseTransformPoint(target.position); var flat = new Vector2(d.x, d.z);
            if (flat.sqrMagnitude > 1e-6f) toTarget = flat.normalized;
            if (wait > 0f) return;
            Charge = Mathf.Min(1f, Charge + dt / Mathf.Max(0.01f, chargeTime));
            if (Charge < 1f) return;
            Shots++; Fired?.Invoke(Muzzle, target.position);
            Charge = 0f; wait = interval - chargeTime; kick = 1f;
        }

        static Quaternion Wobble(Vector2 s, float gain) => s.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.AngleAxis(s.magnitude * gain, new Vector3(s.y, 0f, -s.x).normalized);

        void Write()
        {
            float grown = Mathf.SmoothStep(0f, 1f, 1f - fold);
            float c = dead ? 1f - Mathf.Pow(1f - Mathf.Clamp01(broken / 0.6f), 2f) : 0f, sag = dead ? Mathf.SmoothStep(0f, 1f, broken / 1.2f) : 0f;
            Vector3 fall = new Vector3(lastPush.x, 0f, lastPush.y); fall = fall.sqrMagnitude < 0.01f ? Vector3.forward : fall.normalized;
            Vector3 across = Vector3.Cross(Vector3.up, fall);

            body.rotation = transform.rotation * Wobble(shake, 0.12f) * bodyTurn;

            // the reactor swells from its seat as the pumps push
            float beat = 0.5f - 0.5f * Mathf.Cos(phase * 4f * 2f * Mathf.PI);
            Swell = 1f + (pulse * beat + chargeSwell * Charge - 0.02f * kick) * (1f - c);
            Quaternion seat = Quaternion.AngleAxis(deadLean * sag, across) * Wobble(shake, 0.45f);
            reactor.SetPositionAndRotation(transform.TransformPoint(reactorPlace + Vector3.down * (deadDrop * sag + 0.35f * (1f - grown))), transform.rotation * seat * reactorTurn);
            reactor.localScale = reactorSize * Mathf.Max(0.001f, grown * Swell);

            // the antenna leans to the target while charging and jumps back at the shot
            Vector3 aim = new Vector3(toTarget.x, 0f, toTarget.y);
            Quaternion mast = seat * Quaternion.AngleAxis(deadAntenna * c, across) * Quaternion.AngleAxis(antennaLean * lean + Mathf.Sin(clock * 1.3f) * 0.6f - 5f * kick, Vector3.Cross(Vector3.up, aim)) * Wobble(shake, 0.8f);
            antenna.SetPositionAndRotation(reactor.TransformPoint(antennaPlace) - reactor.up * (antennaKick * kick * transform.lossyScale.y), transform.rotation * mast * antennaTurn);

            for (int i = 0; i < pylons.Length; i++)
            {
                float stroke = 0.5f - 0.5f * Mathf.Cos((phase - i / (float)pylons.Length) * 2f * Mathf.PI);
                Vector3 outward = new Vector3(pylonPlace[i].x, 0f, pylonPlace[i].z).normalized;
                float tilt = deadPylon * (0.7f + 0.3f * i) * sag * (Vector3.Dot(outward, fall) > -0.5f ? 1f : 0.45f);
                Quaternion turn = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, outward)) * Wobble(shake, 0.7f);
                pylons[i].SetPositionAndRotation(transform.TransformPoint(pylonPlace[i] + Vector3.down * (pumpDepth * stroke * (1f - c) + 0.12f * sag + 0.4f * (1f - grown))), transform.rotation * turn * pylonTurn[i]);
                pylons[i].localScale = pylonSize * Mathf.Max(0.001f, grown);
            }
        }
    }
}
