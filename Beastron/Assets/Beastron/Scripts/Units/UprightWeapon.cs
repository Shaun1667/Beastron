using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Keeps a staff standing up while the unit idles or walks, and lets it follow the hand freely in every other state (attacks, death).
    /// A spear, which lies in the fist in the bind pose, also points its tip ahead in states with the tag <see cref="ThrustTag"/> and lies down beside the unit in <see cref="ShieldGuard.LooseTag"/> (death).
    /// Sits on the staff's own bone, a child of the hand. Animator states with the tag <see cref="StateTag"/> hold it upright.
    /// </summary>
    public class UprightWeapon : MonoBehaviour
    {
        public const string StateTag = "Upright", ThrustTag = "Thrust";

        [Tooltip("Lean of the upright staff towards the front, in degrees.")]
        public float lean = 6f;
        [Tooltip("How far the wrist may turn to help; the staff turns in the grip for the rest.")]
        [Range(0f, 90f)] public float maxWrist = 40f;
        [Tooltip("Seconds to go from free to upright and back.")]
        public float blendTime = 0.25f;
        [Tooltip("The lower end is kept this far above the unit's feet by letting the staff slide through the hand.")]
        public float groundGap = 0.02f;

        [Tooltip("Spear only: radius of the unit's trunk with room for the shaft; the spear is swung sideways around the hand to stay out of it.")]
        public float girth = 0.34f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 restPosition;       // in the hand
        [SerializeField, HideInInspector] Quaternion restRotation;    // in the hand
        [SerializeField, HideInInspector] Quaternion standRotation;   // relative to the unit, standing straight up
        [SerializeField, HideInInspector] float gripHeight;           // from the lower end to the grip

        [SerializeField, HideInInspector] float headLength;           // from the grip to the upper end
        [SerializeField, HideInInspector] float headRadius;           // half the thickness of the upper end

        [SerializeField, HideInInspector] bool spear;
        /// <summary>True for a weapon that is held as a spear.</summary>
        public bool Spear => spear;

        float weight = 1f;
        Vector3 pointing = Vector3.up;                                // of the spear, relative to the unit

        float swing;                                                  // degrees out of the trunk

        void OnEnable() { pointing = Vector3.up; swing = 0f; }

        /// <summary>Call in the bind pose, where the staff either stands vertically with its lower end on the ground or lies in the closed fist, its upper end on the side of the thumb (forward).</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            standRotation = Quaternion.Inverse(owner.transform.rotation) * transform.rotation;
            gripHeight = owner.transform.InverseTransformPoint(transform.position).y;
            headLength = headRadius = 0f; spear = false;
            if (CaptureLying(owner)) return;
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (System.Array.IndexOf(r.bones, transform) < 0) continue;
                float top = r.bounds.max.y - transform.position.y;
                if (top <= headLength) continue;
                headLength = top; headRadius = Mathf.Min(r.bounds.extents.x, r.bounds.extents.z);
            }
        }

        // A staff that does not stand in the bind pose is measured along its own length. False if it stands.
        bool CaptureLying(Animator owner)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int bone = System.Array.IndexOf(r.bones, transform);
                if (bone < 0) continue;
                var verts = r.sharedMesh.vertices; var weights = r.sharedMesh.boneWeights;
                for (int i = 0; i < weights.Length; i++) if (weights[i].boneIndex0 == bone && weights[i].weight0 > 0.5f) points.Add(r.transform.TransformPoint(verts[i]));
            }
            if (points.Count == 0) return false;
            Vector3 Farthest(Vector3 from) { Vector3 best = from; foreach (var p in points) if ((p - from).sqrMagnitude > (best - from).sqrMagnitude) best = p; return best; }
            Vector3 a = Farthest(points[0]), b = Farthest(a), axis = (b - a).normalized;
            if (Mathf.Abs(Vector3.Dot(axis, owner.transform.up)) > 0.7f) return false;
            if (Vector3.Dot(axis, owner.transform.forward) < 0f) axis = -axis;
            float low = 0f, high = 0f, scale = owner.transform.lossyScale.y;
            foreach (var p in points) { float s = Vector3.Dot(p - transform.position, axis); low = Mathf.Min(low, s); high = Mathf.Max(high, s); }
            foreach (var p in points) if (Vector3.Dot(p - transform.position, axis) > high * 0.6f) headRadius = Mathf.Max(headRadius, Vector3.ProjectOnPlane(p - transform.position, axis).magnitude / scale);
            gripHeight = -low / scale; headLength = high / scale;
            standRotation = Quaternion.Inverse(owner.transform.rotation) * Quaternion.FromToRotation(axis, owner.transform.up) * transform.rotation;
            return spear = true;
        }

        // The smallest turn about the vertical that takes the spear out of the trunk, a capsule from below the hips to the neck.
        float Swing(Transform unit, Vector3 dir)
        {
            float scale = unit.lossyScale.y;
            Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position, neck = animator.GetBoneTransform(HumanBodyBones.Neck).position, hand = transform.position;
            hips += (hips - neck).normalized * 0.2f * scale;
            Vector3 trunk = neck - hips;
            float Away(Vector3 p) => (p - hips - trunk * Mathf.Clamp01(Vector3.Dot(p - hips, trunk) / trunk.sqrMagnitude)).magnitude;
            float room = Mathf.Min(girth * scale, Away(hand) * 0.95f), best = 0f, most = -1f;
            for (int i = 0; i <= 36; i++)
            {
                float angle = (i + 1) / 2 * 5f * (i % 2 == 0 ? 1f : -1f);          // 0, -5, 5, -10, 10 ...
                Vector3 d = Quaternion.AngleAxis(angle, unit.up) * dir;
                float least = float.MaxValue;
                for (int k = 1; k <= 6; k++) least = Mathf.Min(least, Away(hand - d * gripHeight * scale * k / 6f), Away(hand + d * headLength * scale * k / 6f));
                if (least >= room) return angle;
                if (least > most) { most = least; best = angle; }
            }
            return best;
        }

        // Carried upright: also by a winged unit that has landed.
        static bool Stands(AnimatorStateInfo state) => state.IsTag(StateTag) || state.IsTag(DragonFlight.GroundTag);

        // Which way the spear should point, relative to the unit.
        Vector3 Goal(AnimatorStateInfo state, Transform unit, Vector3 held)
        {
            if (Stands(state)) return Quaternion.Euler(lean, 0f, 0f) * Vector3.up;
            Transform hand = transform.parent;
            if (state.IsTag(ThrustTag))
            {
                Vector3 arm = unit.InverseTransformDirection((hand.position - hand.parent.position).normalized);
                return (Vector3.forward * 0.7f + arm * 0.9f + new Vector3(-0.28f, 0.28f, 0f)).normalized;      // the shaft runs below the forearm and past the hip
            }
            if (state.IsTag(ShieldGuard.LooseTag))
            {
                float rise = Mathf.Clamp01(unit.InverseTransformPoint(hand.position).y / gripHeight * 1.3f - 0.3f);     // sinks with the hand
                return new Vector3(0.15f, 0f, 1f).normalized * Mathf.Sqrt(1f - rise * rise) + Vector3.up * rise;
            }
            return unit.InverseTransformDirection(held);
        }

        void LateUpdate()
        {
            if (animator == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, Stands(state) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));

            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            float w = Mathf.SmoothStep(0f, 1f, weight);

            Transform unit = animator.transform, hand = transform.parent;
            Quaternion stand = unit.rotation * Quaternion.Euler(lean, 0f, 0f) * standRotation;
            Vector3 toUp = Quaternion.Inverse(standRotation) * Vector3.up;     // the staff's long axis in its own space
            if (spear)
            {
                Vector3 held = transform.rotation * toUp;
                pointing = Vector3.RotateTowards(pointing, Goal(state, unit, held), 7f * Time.deltaTime, 0f);
                swing = Mathf.MoveTowards(swing, Stands(state) ? 0f : Swing(unit, unit.TransformDirection(pointing)), 500f * Time.deltaTime);
                Vector3 want = Quaternion.AngleAxis(swing, unit.up) * unit.TransformDirection(pointing);
                hand.rotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(held, want), maxWrist) * hand.rotation;
                transform.rotation = Quaternion.FromToRotation(transform.rotation * toUp, want) * transform.rotation;
            }
            else if (w > 0f)
            {
                Quaternion wrist = Quaternion.FromToRotation(transform.rotation * toUp, stand * toUp);
                hand.rotation = Quaternion.RotateTowards(Quaternion.identity, wrist, maxWrist * w) * hand.rotation;
                transform.rotation = Quaternion.Slerp(transform.rotation, stand, w);
            }
            KeepAboveGround(unit, transform.rotation * toUp);
        }

        // Lower end in the ground: the staff slides up through the hand and, when it lies too flat for that, also tilts.
        // Upper end in the ground (the unit has fallen over): the staff tilts until that end rests on it.
        void KeepAboveGround(Transform unit, Vector3 axis)
        {
            float scale = unit.lossyScale.y;
            float grip = Vector3.Dot(transform.position - unit.position, unit.up) - groundGap * scale;
            float rise = Vector3.Dot(axis, unit.up);
            Vector3 hold = transform.position;
            if (rise > 0f)
            {
                float length = gripHeight * scale, below = length * rise - grip;
                if (below <= 0f) return;
                float slide = Mathf.Min(below / Mathf.Max(rise, 0.5f), length * 0.9f);
                transform.position += axis * slide;
                length -= slide;
                if (length * rise - grip > 0.001f) Tilt(unit, axis, Mathf.Max(0f, grip) / length, hold);
            }
            else
            {
                float length = headLength * scale; grip -= headRadius * scale;
                if (length > 0f && -length * rise > grip) Tilt(unit, axis, -Mathf.Max(0f, grip) / length, hold);
            }
        }

        // Turns the staff around the hand until its axis rises by the given amount per unit of length.
        void Tilt(Transform unit, Vector3 axis, float rise, Vector3 hold)
        {
            Vector3 flat = Vector3.ProjectOnPlane(axis, unit.up).normalized;
            rise = Mathf.Clamp(rise, -1f, 1f);
            Quaternion tilt = Quaternion.FromToRotation(axis, flat * Mathf.Sqrt(1f - rise * rise) + unit.up * rise);
            transform.position = hold + tilt * (transform.position - hold);
            transform.rotation = tilt * transform.rotation;
        }
    }
}
