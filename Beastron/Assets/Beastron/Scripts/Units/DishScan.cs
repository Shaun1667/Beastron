using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Turns the radar dish on a unit's shoulder slowly from side to side, and quickly in animator states with the tag <see cref="HackTag"/>
    /// or while <see cref="hacking"/> is set. The sweep goes away from the head, so that the dish never runs into it. Sits next to the Animator.
    /// </summary>
    public class DishScan : MonoBehaviour
    {
        /// <summary>Tag of animator states that hack.</summary>
        public const string HackTag = "Hack";

        [Tooltip("Set by game code to keep the dish working fast whatever the animation.")]
        public bool hacking;
        [Tooltip("Degrees from the modelled pose, positive away from the head. The head is hit below about -15.")]
        public float from = -6f, to = 40f;
        [Tooltip("Seconds for one sweep there and back, normally and while hacking.")]
        public float calmPeriod = 7f, hackPeriod = 1.4f;
        [Tooltip("Seconds to change speed.")]
        public float changeTime = 0.4f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform dish;
        [SerializeField, HideInInspector] Quaternion restRotation;
        [SerializeField, HideInInspector] Vector3 axis;         // upwards, in the dish's parent
        [SerializeField, HideInInspector] float side;           // -1 on the left shoulder, 1 on the right one

        float phase, effort;

        /// <summary>0 = scanning calmly, 1 = hacking; for effects.</summary>
        public float Effort => effort;

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Animator owner, Transform dishBone)
        {
            animator = owner; dish = dishBone;
            restRotation = dish.localRotation;
            axis = dish.parent.InverseTransformDirection(owner.transform.up);
            side = Mathf.Sign(owner.transform.InverseTransformPoint(dish.position).x);
        }

        void LateUpdate()
        {
            if (animator == null || dish == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsTag(ShieldGuard.LooseTag)) return;      // dead: it stops where it is
            effort = Mathf.MoveTowards(effort, hacking || state.IsTag(HackTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, changeTime));
            phase = Mathf.Repeat(phase + Time.deltaTime * Mathf.Lerp(1f / calmPeriod, 1f / hackPeriod, effort), 1f);
            float angle = Mathf.Lerp(from, to, 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI));
            dish.localRotation = Quaternion.AngleAxis(angle * side, axis) * restRotation;
        }
    }
}
