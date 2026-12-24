using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Turns a running clip into a charge with the left shoulder first, in animator states with the tag <see cref="StateTag"/> or while <see cref="charging"/> is set:
    /// the trunk leans forward and turns until the armoured shoulder leads, the left arm is tucked in front of the chest, the right one is held back, still swinging a little, and the head keeps looking ahead.
    /// Runs before the arms are kept clear and the body is fitted to the ground. Sits next to the Animator.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class ShoulderCharge : MonoBehaviour
    {
        /// <summary>Tag of animator states played as a charge.</summary>
        public const string StateTag = "Charge";

        [Tooltip("Set by game code to charge whatever the animation.")]
        public bool charging;
        [Tooltip("Degrees the trunk turns and leans, and how much the head looks down.")]
        public float turn = 60f, lean = 28f, headDown = 15f;
        [Tooltip("Seconds to get into the pose and out of it.")]
        public float blendTime = 0.25f;

        Animator animator; Transform[] trunk; Transform neck, head, arm, forearm, hand, backArm, backForearm, backHand;
        float weight;

        /// <summary>0 = plain clip, 1 = full charge.</summary>
        public float Weight => weight;
        /// <summary>Degrees between the line from the right to the left shoulder and straight ahead; small = the shoulder leads.</summary>
        public float Off
        {
            get
            {
                Vector3 line = arm.position - animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
                return Vector3.Angle(Vector3.ProjectOnPlane(line, transform.up), transform.forward);
            }
        }

        void Awake()
        {
            animator = GetComponent<Animator>();
            trunk = new[] { animator.GetBoneTransform(HumanBodyBones.Spine), animator.GetBoneTransform(HumanBodyBones.Chest), animator.GetBoneTransform(HumanBodyBones.UpperChest) };
            neck = animator.GetBoneTransform(HumanBodyBones.Neck); head = animator.GetBoneTransform(HumanBodyBones.Head);
            arm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); forearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            backArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm); backForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm); backHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        void LateUpdate()
        {
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, charging || state.IsTag(StateTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
            if (weight <= 0f) return;
            float w = weight * weight * (3f - 2f * weight); Vector3 up = transform.up, side = transform.right, ahead = transform.forward;
            Quaternion look = head.rotation;
            foreach (var b in trunk) b.rotation = Quaternion.AngleAxis(lean * w / 3f, side) * Quaternion.AngleAxis(turn * w / 3f, up) * b.rotation;
            // neck and head share the way back to looking ahead
            Quaternion want = Quaternion.AngleAxis(headDown * w, side) * look, off = want * Quaternion.Inverse(head.rotation);
            neck.rotation = Quaternion.Slerp(Quaternion.identity, off, 0.5f) * neck.rotation; head.rotation = want;
            // upper arm down and ahead, fist in front of the chest
            Point(arm, forearm, -up * 0.8f + ahead * 0.6f, w);
            Point(forearm, hand, ahead * 0.35f + side * 0.75f + up * 0.35f, w);
            Point(backArm, backForearm, -up * 0.75f - ahead * 0.45f + side * 0.5f, w * 0.75f);
            Point(backForearm, backHand, -up * 0.75f - ahead * 0.1f + side * 0.5f, w * 0.75f);
        }

        static void Point(Transform bone, Transform end, Vector3 dir, float w) =>
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(end.position - bone.position, dir), w) * bone.rotation;
    }
}
