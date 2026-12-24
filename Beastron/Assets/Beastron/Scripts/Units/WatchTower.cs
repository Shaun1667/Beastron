using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Beastfolk watchtower: a stone base, a frame of logs and a roofed platform with a skull and banners. It has no gun of its own: shots leave from under the roof
    /// (see <see cref="Fired"/>), the platform jolts and the skull rattles. The logs creak in the wind and sway when hit; the banners (<see cref="SpringChain"/>) flutter.
    /// Just placed, frame and platform grow out of the base; destroyed, the frame buckles and the platform hangs over.
    /// All poses are worked out in the space of the root (forward = +z). Runs before the banners.
    /// </summary>
    [DefaultExecutionOrder(-11)]
    public class WatchTower : MonoBehaviour, IMachine
    {
        [Tooltip("Set by game code; null = nothing to shoot at.")]
        public Transform target;
        [Tooltip("Set by game code: only the base stands there. Clear it to raise the tower.")]
        public bool folded;
        [Tooltip("Seconds between shots.")]
        public float interval = 1.1f;
        public float buildTime = 1.2f;
        [Tooltip("Strength of the wind in the banners, in degrees.")]
        public float wind = 7f;
        [Tooltip("How far frame and platform lean when destroyed, in degrees.")]
        public float deadLean = 17f, deadHang = 24f;

        /// <summary>A shot: where it leaves the platform and the point aimed at, in the world.</summary>
        public event System.Action<Vector3, Vector3> Fired;

        /// <summary>1 = only the base, 0 = ready.</summary>
        public float Fold => fold;
        public int Shots { get; private set; }
        /// <summary>Where shots leave from: under the roof, at the rail nearest the target.</summary>
        public Vector3 Muzzle
        {
            get
            {
                Vector3 d = target != null ? transform.InverseTransformPoint(target.position) : Vector3.forward; d.y = 0f;
                return top.TransformPoint(perch) + transform.TransformVector((d.sqrMagnitude < 1e-6f ? Vector3.forward : d.normalized) * rail);
            }
        }
        public Transform Body => body;
        public bool Dead { get => dead; set { if (value && !dead) broken = 0f; dead = value; } }
        /// <summary>Lean of the platform in degrees, for the capture log.</summary>
        public float Lean => Quaternion.Angle(transform.rotation * topTurn, top.rotation);

        [SerializeField, HideInInspector] Transform body, frame, top, skull;
        [SerializeField, HideInInspector] SpringChain[] banners;
        [SerializeField, HideInInspector] Vector3[] bannerAxis;                    // in the root: the banner swings out about it
        [SerializeField, HideInInspector] Quaternion frameTurn, topTurn, skullTurn; // in the root
        [SerializeField, HideInInspector] Vector3 perch;                           // in the platform
        [SerializeField, HideInInspector] float rail;

        float fold, clock, wait, broken, rattle, rattleSpeed, grown = 1f; bool dead;
        Vector2 sway, swayVelocity, lastPush = new Vector2(0.4f, 1f);

        /// <summary>Call in the bind pose; the perch is in the world, railRadius = from the middle of the platform to its rail.</summary>
        public void CaptureRest(Transform bodyBone, Transform frameBone, Transform topBone, Transform skullBone, SpringChain[] bannerChains, Vector3 perchPoint, float railRadius)
        {
            body = bodyBone; frame = frameBone; top = topBone; skull = skullBone; banners = bannerChains; rail = railRadius;
            var inv = Quaternion.Inverse(transform.rotation);
            frameTurn = inv * frame.rotation; topTurn = inv * top.rotation; skullTurn = inv * skull.rotation; perch = top.InverseTransformPoint(perchPoint);
            bannerAxis = System.Array.ConvertAll(banners, b =>
            {
                Vector3 n = transform.InverseTransformPoint(b.transform.position); n.y = 0f;
                return Vector3.Cross(Vector3.down, n.normalized);
            });
        }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push); lastPush = new Vector2(p.x, p.z);
            swayVelocity += lastPush * 22f; rattleSpeed += 160f;
        }

        public void Plant()
        {
            dead = false; broken = 0f; fold = folded ? 1f : 0f; wait = 0f; sway = swayVelocity = Vector2.zero; rattle = rattleSpeed = 0f;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (body == null || dt <= 0f) return;
            clock += dt;
            fold = Mathf.MoveTowards(fold, folded ? 1f : 0f, dt / Mathf.Max(0.01f, buildTime));
            swayVelocity += (-120f * sway - 5f * swayVelocity) * dt; sway += swayVelocity * dt;
            rattleSpeed += (-300f * rattle - 9f * rattleSpeed) * dt; rattle += rattleSpeed * dt;

            if (dead) broken += dt;
            else if (fold <= 0f && target != null)
            {
                wait -= dt;
                if (wait <= 0f)
                {
                    wait = interval; Shots++;
                    Vector3 from = Muzzle, d = transform.InverseTransformDirection(target.position - from); Vector2 back = -new Vector2(d.x, d.z).normalized;
                    swayVelocity += back * 9f; rattleSpeed += 110f;
                    Fired?.Invoke(from, target.position);
                }
            }
            else wait = Mathf.Min(wait, 0.35f);

            // grows out of the base with a little overshoot
            float g = 1f - fold; grown = Mathf.Max(0.001f, g <= 0f ? 0f : 1f - Mathf.Pow(1f - g, 3f) * Mathf.Cos(g * 7f));

            // the logs creak a little all the time; destroyed, the frame buckles towards the last blow and the platform hangs over
            Vector2 lean = sway + new Vector2(Mathf.Sin(clock * 0.9f), Mathf.Sin(clock * 0.63f + 1f)) * 0.25f;
            Vector3 fall = new Vector3(lastPush.x, 0f, lastPush.y); fall = fall.sqrMagnitude < 0.01f ? Vector3.forward : fall.normalized; Vector3 across = Vector3.Cross(Vector3.up, fall);
            float t = broken / 0.9f, drop = !dead ? 0f : t < 1f ? t * t : 1f + 0.12f * Mathf.Exp(-5f * (broken - 0.9f)) * Mathf.Sin((broken - 0.9f) * 14f);
            Quaternion bend = Quaternion.AngleAxis(lean.magnitude, new Vector3(lean.y, 0f, -lean.x).normalized);
            Quaternion frameFacing = Quaternion.AngleAxis(deadLean * drop, across) * bend;
            Quaternion topFacing = Quaternion.AngleAxis(deadHang * drop, across) * bend * frameFacing;
            frame.localScale = Vector3.one * grown;
            frame.rotation = transform.rotation * frameFacing * frameTurn;
            top.rotation = transform.rotation * topFacing * topTurn;
            skull.rotation = transform.rotation * topFacing * Quaternion.AngleAxis(rattle, Vector3.forward) * Quaternion.AngleAxis(rattle * 0.6f, Vector3.right) * skullTurn;

            for (int i = 0; i < banners.Length; i++)
            {
                float gust = 0.55f + 0.45f * Mathf.Sin(clock * 1.7f + i * 2.1f) + 0.3f * Mathf.Sin(clock * 4.3f + i * 1.3f);
                banners[i].turn = transform.rotation * Quaternion.AngleAxis(dead ? 0f : wind * gust, bannerAxis[i]) * Quaternion.Inverse(transform.rotation);
            }
        }
    }
}
