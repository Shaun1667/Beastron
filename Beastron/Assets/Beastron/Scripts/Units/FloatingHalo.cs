using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// A ring that hovers behind a unit: it turns slowly about its own axis and drifts up and down a little, turns fast while the unit casts
    /// (animator states with the tag <see cref="CastTag"/>) and runs down to a stop when the unit dies (<see cref="ShieldGuard.LooseTag"/>).
    /// Sits on the ring's own bone.
    /// </summary>
    public class FloatingHalo : MonoBehaviour
    {
        public const string CastTag = "Cast";

        [Tooltip("Degrees per second.")]
        public float speed = 30f;
        [Tooltip("Degrees per second while casting.")]
        public float castSpeed = 240f;
        [Tooltip("Seconds to reach the casting speed, and to fall back from it.")]
        public float surgeTime = 0.35f;
        [Tooltip("Seconds to run down to a stop when the unit dies.")]
        public float stopTime = 1.5f;
        [Tooltip("How far it drifts up and down, as a share of its own size.")]
        public float drift = 0.03f;
        [Tooltip("Seconds for one drift up and down.")]
        public float driftTime = 2.6f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 restPosition;       // in the parent
        [SerializeField, HideInInspector] Quaternion restRotation;    // in the parent
        [SerializeField, HideInInspector] Vector3 axis;               // of the ring, in its own bone
        [SerializeField, HideInInspector] Vector3 lift;               // the unit's up, in the parent
        [SerializeField, HideInInspector] float size;                 // across, in the parent

        float rate, angle, phase;

        void OnEnable() { rate = speed; }

        /// <summary>Call in the bind pose, where the ring faces the front of the unit.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            axis = transform.InverseTransformDirection(owner.transform.forward).normalized;
            lift = transform.parent.InverseTransformDirection(owner.transform.up).normalized;
            size = 0f;
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (System.Array.IndexOf(r.bones, transform) >= 0) size = Mathf.Max(size, r.bounds.size.y / transform.parent.lossyScale.y);
        }

        void LateUpdate()
        {
            if (animator == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool dead = state.IsTag(ShieldGuard.LooseTag);
            float wanted = dead ? 0f : state.IsTag(CastTag) ? castSpeed : speed;
            float change = dead ? speed / Mathf.Max(0.01f, stopTime) : (castSpeed - speed) / Mathf.Max(0.01f, surgeTime);
            if (dead && rate > speed) change = rate / Mathf.Max(0.01f, stopTime);
            rate = Mathf.MoveTowards(rate, wanted, change * Time.deltaTime);
            angle = Mathf.Repeat(angle + rate * Time.deltaTime, 360f);

            float alive = speed > 0f ? Mathf.Clamp01(rate / speed) : 1f;      // it sinks back into place as it stops
            phase = Mathf.Repeat(phase + Time.deltaTime / Mathf.Max(0.01f, driftTime), 1f);
            transform.localRotation = restRotation * Quaternion.AngleAxis(angle, axis);
            transform.localPosition = restPosition + lift * (drift * size * alive * Mathf.Sin(phase * 2f * Mathf.PI));
        }
    }
}
