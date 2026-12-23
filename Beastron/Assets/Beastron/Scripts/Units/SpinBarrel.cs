using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Spins the barrels of a rotary gun about their long axis in animator states with the tag <see cref="ArmAim.StateTag"/> or <see cref="FireTag"/>,
    /// or while <see cref="firing"/> is set; they run up quickly and run down slowly. Sits on the barrels' own bone.
    /// </summary>
    public class SpinBarrel : MonoBehaviour
    {
        /// <summary>Tag of animator states that fire without being aimed by the waist.</summary>
        public const string FireTag = "ArmFire";

        [Tooltip("Set by game code to keep the barrels turning whatever the animation.")]
        public bool firing;
        [Tooltip("Turns per second at full speed.")]
        public float turnsPerSecond = 4f;
        [Tooltip("Seconds to full speed.")]
        public float runUp = 0.35f;
        [Tooltip("Seconds from full speed to standstill.")]
        public float runDown = 1.2f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 axis;       // long axis, in this bone
        [SerializeField, HideInInspector] Quaternion rest;

        float speed, angle;   // share of full speed; degrees

        /// <summary>Share of full speed, 0..1, for sound and effects.</summary>
        public float Speed => speed;

        /// <summary>Call in the bind pose: the barrels point along the forearm.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            rest = transform.localRotation;
            axis = transform.InverseTransformDirection(owner.GetBoneTransform(HumanBodyBones.RightHand).position - owner.GetBoneTransform(HumanBodyBones.RightLowerArm).position).normalized;
        }

        void LateUpdate()
        {
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool on = firing || state.IsTag(ArmAim.StateTag) || state.IsTag(FireTag);
            speed = Mathf.MoveTowards(speed, on ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, on ? runUp : runDown));
            angle = Mathf.Repeat(angle + speed * turnsPerSecond * 360f * Time.deltaTime, 360f);
            transform.localRotation = rest * Quaternion.AngleAxis(angle, axis);
        }
    }
}
