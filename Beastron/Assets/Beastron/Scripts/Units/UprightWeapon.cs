using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Keeps a staff standing up while the unit idles or walks, and lets it follow the hand freely in every other state (attacks, death).
    /// Sits on the staff's own bone, a child of the hand. Animator states with the tag <see cref="StateTag"/> hold it upright.
    /// </summary>
    public class UprightWeapon : MonoBehaviour
    {
        public const string StateTag = "Upright";

        [Tooltip("Lean of the upright staff towards the front, in degrees.")]
        public float lean = 6f;
        [Tooltip("How far the wrist may turn to help; the staff turns in the grip for the rest.")]
        [Range(0f, 90f)] public float maxWrist = 40f;
        [Tooltip("Seconds to go from free to upright and back.")]
        public float blendTime = 0.25f;
        [Tooltip("The lower end is kept this far above the unit's feet by letting the staff slide through the hand.")]
        public float groundGap = 0.02f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 restPosition;       // in the hand
        [SerializeField, HideInInspector] Quaternion restRotation;    // in the hand
        [SerializeField, HideInInspector] Quaternion standRotation;   // relative to the unit, standing straight up
        [SerializeField, HideInInspector] float gripHeight;           // from the lower end to the grip

        [SerializeField, HideInInspector] float headLength;           // from the grip to the upper end
        [SerializeField, HideInInspector] float headRadius;           // half the thickness of the upper end

        float weight = 1f;

        /// <summary>Call in the bind pose, where the staff stands vertically with its lower end on the ground.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            standRotation = Quaternion.Inverse(owner.transform.rotation) * transform.rotation;
            gripHeight = owner.transform.InverseTransformPoint(transform.position).y;
            headLength = headRadius = 0f;
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (System.Array.IndexOf(r.bones, transform) < 0) continue;
                float top = r.bounds.max.y - transform.position.y;
                if (top <= headLength) continue;
                headLength = top; headRadius = Mathf.Min(r.bounds.extents.x, r.bounds.extents.z);
            }
        }

        void LateUpdate()
        {
            if (animator == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, state.IsTag(StateTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));

            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            float w = Mathf.SmoothStep(0f, 1f, weight);

            Transform unit = animator.transform, hand = transform.parent;
            Quaternion stand = unit.rotation * Quaternion.Euler(lean, 0f, 0f) * standRotation;
            Vector3 toUp = Quaternion.Inverse(standRotation) * Vector3.up;     // the staff's long axis in its own space
            if (w > 0f)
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
