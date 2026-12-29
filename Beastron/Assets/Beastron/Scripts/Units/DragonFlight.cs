using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Makes an upright dragon (or a winged warrior: no jaw bone, no fire) with a person's skeleton fly: on top of whatever clip plays it is lifted off the ground, leans forward, lets its legs hang and beats its wings
    /// (bones "LeftWing" > "LeftWingFore" > "LeftWingF1a" > "LeftWingF1b" ...). In animator states with the tag <see cref="GroundTag"/> or with <see cref="airborne"/> off it stands on the ground
    /// with folded wings; with the tag <see cref="BreathTag"/> or <see cref="breathing"/> it stretches its neck towards <see cref="target"/> and opens its jaw ("Jaw1");
    /// with the tag <see cref="StrikeTag"/> or <see cref="striking"/> it rears up and comes down with its talons, over and over;
    /// in death states it drops out of the sky with limp wings. Game code moves the root along the ground; the speed leans the body further.
    /// Runs before the body is fitted to the ground. Sits next to the Animator.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class DragonFlight : MonoBehaviour
    {
        public const string GroundTag = "Ground", BreathTag = "Breath", StrikeTag = "Strike";

        [System.Serializable]
        public class Wing
        {
            public Transform root, fore; public Transform[] fingers, tips;    // fingers: first bone of each, from the leading edge inwards
            public float side;                                                 // -1 = left
            public Vector3[] ends;                                             // tip of each finger in its last bone
            [HideInInspector] public Quaternion[] rest, bind;                  // of root, fore, the fingers and their tips: local, and in the unit
        }

        [Tooltip("Flying, unless the animation says otherwise. Off = standing with folded wings.")]
        public bool airborne = true;
        [Tooltip("Set by game code to breathe fire whatever the animation.")]
        public bool breathing;
        [Tooltip("Set by game code to strike with the talons whatever the animation; and the seconds one strike takes, how far it reaches forward and down.")]
        public bool striking; public float strikeTime = 1.5f, strikeReach = 0.8f, strikeDrop = 0.55f;
        [Tooltip("What the head points at while breathing fire; none = the ground ahead.")]
        public Transform target;
        [Tooltip("How high the hips are carried above where they are on the ground, and how far the body rises and sinks with each beat.")]
        public float height = 1.5f, bob = 0.13f;
        [Tooltip("Wing beats a second while hovering and at full speed, and the speed that counts as full.")]
        public float beat = 1.05f, fastBeat = 1.35f, fullSpeed = 4f;
        [Tooltip("Degrees the body leans forward hovering and at full speed.")]
        public float lean = 32f, fastLean = 52f;
        [Tooltip("Degrees the wings are laid back, and beat to either side of that.")]
        public float sweep = 28f, stroke = 34f;
        [Tooltip("Feathered wings: folded with the tips down along the back, and spread flat in death.")]
        public bool feathered;
        [Tooltip("The wings are the arms (wyvern): they too are spread flat in death.")]
        public bool armWings;
        bool Spreads => feathered || armWings;
        [Tooltip("It stands on four legs (see QuadBody): the back is level, so the wings are laid flat to fly and beat up and down; legs and neck are left to QuadBody.")]
        public bool quadruped;
        [Tooltip("Four legs: degrees the wings are tipped forward to lie flat, and are held above level in flight.")]
        public float flatTilt = 80f, dihedral = 12f;
        [Tooltip("Seconds to take off or land, and to fall when dead.")]
        public float liftTime = 1.1f, fallTime = 0.75f;
        [Tooltip("Degrees the jaw opens, and the fire sweeps to either side when there is no target.")]
        public float jawOpen = 24f, sweepAngle = 14f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Wing[] wings;
        [SerializeField, HideInInspector] Transform jaw;
        [SerializeField, HideInInspector] Quaternion jawRest; [SerializeField, HideInInspector] Vector3 jawAxis;

        // degrees each finger closes towards the innermost one when folded
        static readonly float[] Close = { 62f, 38f, 20f, 8f, 0f }, CloseFeathers = { 98f, 86f, 72f, 44f, 26f };

        float lift, fall, phase, speed, breath, limp, strike, strikeClock, hold; SpringChain[] tails; Vector3 last; bool started;

        /// <summary>0 = on the ground, 1 = flying.</summary>
        public float Lift => lift;
        /// <summary>0..1 while breathing fire.</summary>
        public float Breath => breath;
        public float Phase => phase;
        /// <summary>0..1 through one strike; the talons hit at 0.5.</summary>
        public float StrikePhase => strike > 0f ? strikeClock : 0f;
        /// <summary>Where the fire leaves the mouth, and the way it goes.</summary>
        public Vector3 Mouth => jaw.position; public Vector3 Aim => animator.GetBoneTransform(HumanBodyBones.Head).rotation * headAhead;
        [SerializeField, HideInInspector] Vector3 headAhead;
        public bool HasJaw => jaw != null;
        /// <summary>Lowest wing point above the ground.</summary>
        public float WingLow => wings.Min(w => Points(w).Min(p => Height(p)));

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner; var all = GetComponentsInChildren<Transform>(); var list = new List<Wing>();
            Quaternion inv = Quaternion.Inverse(transform.rotation);
            foreach (string s in new[] { "Left", "Right" })
            {
                var w = new Wing { root = all.First(t => t.name == s + "Wing"), fore = all.First(t => t.name == s + "WingFore") };
                w.fingers = all.Where(t => t.name.StartsWith(s + "WingF") && t.name.EndsWith("a")).OrderBy(t => t.name).ToArray();
                w.tips = w.fingers.Select(f => f.GetChild(0)).ToArray();
                w.side = Mathf.Sign(transform.InverseTransformPoint(w.root.position).x);
                var bones = new[] { w.root, w.fore }.Concat(w.fingers).Concat(w.tips).ToArray();
                w.rest = bones.Select(b => b.localRotation).ToArray(); w.bind = bones.Select(b => inv * b.rotation).ToArray();
                w.ends = w.tips.Select(t => t.InverseTransformPoint(Farthest(t, t.position - t.parent.position))).ToArray();
                list.Add(w);
            }
            wings = list.ToArray();
            jaw = all.FirstOrDefault(t => t.name == "Jaw1");
            if (jaw != null) { jawRest = jaw.localRotation; jawAxis = Quaternion.Inverse(jaw.rotation) * transform.right; }
            headAhead = Quaternion.Inverse(owner.GetBoneTransform(HumanBodyBones.Head).rotation) * transform.forward;
        }

        // the vertex of a bone that lies farthest along a direction
        Vector3 Farthest(Transform bone, Vector3 dir)
        {
            Vector3 best = bone.position; float most = 0f;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int k = System.Array.IndexOf(r.bones, bone); if (k < 0) continue;
                var w = r.sharedMesh.boneWeights; var v = r.sharedMesh.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    if (w[i].boneIndex0 != k) continue;
                    Vector3 p = r.transform.TransformPoint(v[i]); float d = Vector3.Dot(p - bone.position, dir);
                    if (d > most) { most = d; best = p; }
                }
            }
            return best;
        }

        IEnumerable<Vector3> Points(Wing w)
        {
            yield return w.fore.position;
            for (int i = 0; i < w.tips.Length; i++) { yield return w.tips[i].position; yield return w.tips[i].TransformPoint(w.ends[i]); }
        }

        float Height(Vector3 p) => Vector3.Dot(p - transform.position, transform.up);

        // a unit that is used again starts in the air like a new one
        void OnDisable() { started = false; fall = limp = breath = speed = strike = strikeClock = hold = 0f; }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (animator == null || wings == null || dt <= 0f) return;
            if (!started) { tails = Spreads || quadruped ? GetComponentsInChildren<SpringChain>() : new SpringChain[0]; last = transform.position; lift = airborne ? 1f : 0f; started = true; }
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool dead = state.IsTag(ShieldGuard.LooseTag), up = airborne && !dead && !state.IsTag(GroundTag);
            Vector3 moved = Vector3.ProjectOnPlane(transform.position - last, transform.up); last = transform.position;
            speed = Mathf.Lerp(speed, Mathf.Clamp(Vector3.Dot(moved, transform.forward) / dt, 0f, fullSpeed * 1.2f), 1f - Mathf.Exp(-3f * dt));
            float fast = Mathf.Clamp01(speed / fullSpeed);
            // falling takes the time a stone would, getting faster; taking off and landing are eased
            fall = dead ? Mathf.Min(1f, fall + dt / fallTime) : 0f;
            lift = dead ? Mathf.Min(lift, 1f - fall * fall) : Mathf.MoveTowards(lift, up ? 1f : 0f, dt / liftTime);
            limp = Mathf.MoveTowards(limp, dead ? 1f : 0f, dt / 0.35f);
            foreach (var t in tails) t.limp = limp;
            breath = Mathf.MoveTowards(breath, !dead && (breathing || state.IsTag(BreathTag)) ? 1f : 0f, dt / 0.3f);
            float air = Mathf.SmoothStep(0f, 1f, lift), flap = air * (1f - limp);
            phase += dt * Mathf.PI * 2f * Mathf.Lerp(beat, fastBeat, fast) * (up ? 1f : 0.6f);

            // a strike: draw back and up, come down with both feet, swing back
            bool hit = up && !quadruped && (striking || state.IsTag(StrikeTag));
            strikeClock = hit || strikeClock > 0.02f && strike > 0f ? strikeClock + dt / strikeTime : 0f; if (strikeClock >= 1f) strikeClock = hit ? strikeClock - 1f : 0f;
            strike = Mathf.MoveTowards(strike, !dead && (hit || strikeClock > 0f) ? 1f : 0f, dt / 0.25f);
            float rear = strike * Hump(strikeClock, 0f, 0.3f, 0.5f), slam = strike * Hump(strikeClock, 0.32f, 0.5f, 0.95f);

            // body: up, leaning forward, head level again, legs hanging
            Vector3 side = transform.right;
            float pitch = (Mathf.Lerp(lean, fastLean, fast) - 22f * rear - 38f * slam) * air * (1f - limp);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            foreach (var t in tails) t.turn = Quaternion.AngleAxis(-0.8f * pitch, side);     // the tail trails behind instead of standing up with the leaning body
            hips.position += transform.up * (height * air + bob * flap * Mathf.Sin(phase - 1.9f) + (0.3f * rear - strikeDrop * slam) * air) + transform.forward * ((strikeReach * slam - 0.2f * rear) * air);     // the body rises after the downstroke
            hips.rotation = Quaternion.AngleAxis(pitch, side) * hips.rotation;
            Turn(HumanBodyBones.Neck, side, -pitch * 0.45f); Turn(HumanBodyBones.Head, side, -pitch * 0.4f);
            if (!quadruped) foreach (var leg in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }) Turn(leg, side, -(pitch * 0.75f + (14f + 30f * rear + 52f * slam) * air));
            if (!quadruped) foreach (var leg in new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }) Turn(leg, side, (38f + 25f * rear - 30f * slam) * air);
            if (!quadruped) foreach (var leg in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }) Turn(leg, side, (30f - 45f * slam) * air);

            // fire: the neck reaches for the target and the jaw drops
            if (breath > 0f)
            {
                float b = Mathf.SmoothStep(0f, 1f, breath);
                var head = animator.GetBoneTransform(HumanBodyBones.Head); var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                // the chest pushes forward; without a target the fire sweeps from side to side
                Turn(HumanBodyBones.Chest, side, 4f * b); Turn(HumanBodyBones.UpperChest, side, 4f * b);
                Vector3 now = head.rotation * headAhead, want = target != null ? target.position - head.position : Quaternion.AngleAxis(sweepAngle * Mathf.Sin(Time.time * 2.2f), transform.up) * (transform.forward - transform.up * (0.25f + 0.35f * air));
                want = Vector3.RotateTowards(transform.forward, want.normalized, 55f * Mathf.Deg2Rad, 0f);
                Quaternion off = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), b);
                neck.rotation = Quaternion.Slerp(Quaternion.identity, off, 0.5f) * neck.rotation;
                head.rotation = Quaternion.FromToRotation(head.rotation * headAhead, Vector3.Slerp(now, want, b)) * head.rotation;
            }
            if (jaw != null) jaw.localRotation = jawRest * Quaternion.AngleAxis(jawOpen * Mathf.SmoothStep(0f, 1f, breath) * (0.9f + 0.1f * Mathf.Sin(Time.time * 23f)), jawAxis);

            hold = 0.85f * slam;     // the wings are thrown up as the talons come down
            foreach (var w in wings) Pose(w, flap, fast);
            if (!(Spreads && dead)) foreach (var w in wings) KeepUp(w);
        }

        /// <summary>Lays the feathered wings of a fallen body on the ground; called once the body itself lies on it.</summary>
        public void SettleWings()
        {
            if ((Spreads || quadruped) && limp > 0f && wings != null) foreach (var w in wings) { KeepUp(w); if (Spreads) Sag(w); }
        }

        // Lets a dead wing that still hangs in the air sink to the ground, the more the lower its shoulder lies.
        void Sag(Wing w)
        {
            float scale = transform.lossyScale.y, share = limp * Mathf.InverseLerp(0.95f, 0.5f, Height(w.root.position) / scale);
            if (share <= 0f) return;
            Vector3 low = w.root.position + transform.up * 1000f;
            foreach (var p in Points(w)) if (Height(p) < Height(low)) low = p;
            if (Height(low) < 0.13f) return;
            Vector3 d = low - w.root.position, flat = Vector3.ProjectOnPlane(d, transform.up).normalized;
            if (flat == Vector3.zero) return;
            float rise = Mathf.Clamp((0.105f - Height(w.root.position)) / d.magnitude, -1f, 1f);
            Quaternion down = Quaternion.FromToRotation(d, flat * Mathf.Sqrt(1f - rise * rise) + transform.up * rise);
            w.root.rotation = Quaternion.Slerp(Quaternion.identity, down, share) * w.root.rotation;
            KeepUp(w);
        }

        void Turn(HumanBodyBones bone, Vector3 axis, float degrees)
        {
            var t = animator.GetBoneTransform(bone);
            t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        // Angles are given in the unit as it stands in the bind pose: wings spread in the plane of the back, spine up.
        void Pose(Wing w, float flap, float fast)
        {
            bool flat = Spreads || quadruped; float s = w.side, folded = (1f - flap) * (1f - (flat ? 0.8f : 0.45f) * limp), droop = flat ? 0f : limp;
            // the downstroke (towards the belly) is quicker than the way back; elbow and fingers follow later, and the fingers close a little on the way back
            float a = Beat(phase), a2 = Beat(phase - 0.7f), a3 = Beat(phase - 1.3f), back = Mathf.Max(0f, -Mathf.Cos(phase - 0.5f));
            a = Mathf.Lerp(a, -1f, hold); a2 = Mathf.Lerp(a2, -1f, hold); a3 = Mathf.Lerp(a3, -0.6f, hold);     // -1 = the top of the upstroke
            float amount = stroke * (1f + 0.15f * fast) * flap * (1f - 0.3f * breath);     // shorter beats while breathing fire: the body is held steady
            Quaternion root = Quaternion.AngleAxis(-(sweep + 14f * fast) * flap - 55f * droop * (1f - folded), Vector3.right) * Quaternion.AngleAxis(-s * (a * amount - 6f * flap) + s * ((feathered ? 30f : 52f) * folded + 25f * droop), Vector3.up);
            // four legs: the wings stand on a level back; tipped forward they lie flat, and the beat about what was the spine goes up and down. Dead, they sink to the ground
            if (quadruped) root = Quaternion.AngleAxis(flatTilt * Mathf.Max(flap, limp), Vector3.right) * Quaternion.AngleAxis(-s * (a * amount - dihedral * flap + 30f * limp) + s * 52f * folded, Vector3.up);
            Set(w, 0, root);
            Set(w, 1, Quaternion.AngleAxis(-s * a2 * amount * 0.45f, Vector3.up) * Quaternion.AngleAxis(-s * 10f * back * flap, Vector3.forward));
            for (int i = 0; i < w.fingers.Length; i++)
            {
                float close = (feathered ? CloseFeathers : Close)[Mathf.Min(i, Close.Length - 1)];
                Set(w, 2 + i, Quaternion.AngleAxis(-s * a3 * amount * 0.3f, Vector3.up) * Quaternion.AngleAxis(-s * close * (folded + 0.22f * back * flap + 0.3f * droop * (1f - folded)), Vector3.forward));
                Set(w, 2 + w.fingers.Length + i, Quaternion.AngleAxis(-s * Beat(phase - 1.9f) * amount * 0.35f, Vector3.up));
            }
        }

        // 0 at a, 1 at b, 0 again at c
        static float Hump(float t, float a, float b, float c) => t <= a || t >= c ? 0f : t < b ? Mathf.SmoothStep(0f, 1f, (t - a) / (b - a)) : Mathf.SmoothStep(1f, 0f, (t - b) / (c - b));

        static float Beat(float p) => Mathf.Sin(p + 0.35f * Mathf.Sin(p + Mathf.PI * 0.5f));

        void Set(Wing w, int i, Quaternion turn)
        {
            var bone = i == 0 ? w.root : i == 1 ? w.fore : i < 2 + w.fingers.Length ? w.fingers[i - 2] : w.tips[i - 2 - w.fingers.Length];
            bone.localRotation = w.rest[i] * (Quaternion.Inverse(w.bind[i]) * turn * w.bind[i]);
        }

        // Turns a wing at the shoulder until none of it is in the ground.
        void KeepUp(Wing w)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 low = w.root.position + transform.up * 1000f;
                foreach (var p in Points(w)) if (Height(p) < Height(low)) low = p;
                if (Height(low) >= 0.1f) return;
                Vector3 d = low - w.root.position;
                float rise = Mathf.Clamp((0.105f - Height(w.root.position)) / d.magnitude, -1f, 1f);
                Vector3 flat = Vector3.ProjectOnPlane(d, transform.up).normalized;
                if (flat == Vector3.zero) flat = -transform.forward;
                w.root.rotation = Quaternion.FromToRotation(d, flat * Mathf.Sqrt(1f - rise * rise) + transform.up * rise) * w.root.rotation;
            }
        }
    }
}
