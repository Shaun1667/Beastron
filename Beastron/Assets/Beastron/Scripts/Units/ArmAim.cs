using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Points a weapon that is worn as the right forearm straight ahead by turning the waist, in animator states with the tag <see cref="StateTag"/>.
    /// Clips made for a gun in the hand aim with the wrist, which such a weapon does not have. The legs keep walking straight.
    /// Sits next to the Animator; runs before the scripts that follow the arm (HoseBetween).
    /// </summary>
    public class ArmAim : MonoBehaviour
    {
        /// <summary>Tag of animator states in which the weapon arm is aimed.</summary>
        public const string StateTag = "ArmAim";

        [Tooltip("Largest turn of the waist in degrees.")]
        [Range(0f, 60f)] public float maxTurn = 35f;
        [Tooltip("Seconds to turn to the target and back.")]
        public float blendTime = 0.25f;

        Animator animator;
        Transform forearm, hand, spine, chest;
        float weight;

        void Start()
        {
            animator = GetComponent<Animator>();
            forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        }

        void LateUpdate()
        {
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, state.IsTag(StateTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
            if (weight <= 0f) return;
            // the shoulder moves along with the turn, but the direction of the forearm turns by exactly the same angle
            Vector3 up = transform.up, aim = Vector3.ProjectOnPlane(hand.position - forearm.position, up);
            if (aim.sqrMagnitude < 1e-6f) return;
            float turn = Mathf.Clamp(Vector3.SignedAngle(aim, transform.forward, up), -maxTurn, maxTurn) * Mathf.SmoothStep(0f, 1f, weight);
            float share = chest != null ? 0.5f : 1f;
            spine.rotation = Quaternion.AngleAxis(turn * share, up) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(turn * share, up) * chest.rotation;
        }
    }
}
