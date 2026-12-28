using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// For a unit with broad feet under clips made for a slim figure: keeps the ankles from coming closer to each other sideways than a set distance,
    /// by swinging both legs outwards at the hips; the feet keep the direction the clip gave them. Not while the unit dies (<see cref="ShieldGuard.LooseTag"/>).
    /// Sits next to the Animator; runs before the legs are fitted to the ground.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class WideStance : MonoBehaviour
    {
        [Tooltip("Least distance between the ankles, sideways, in the unit's own size.")]
        public float minGap = 0.8f;
        [Tooltip("Furthest a leg is swung out, in degrees.")]
        public float maxAngle = 10f;
        [Tooltip("Seconds to let go when the unit dies.")]
        public float blendTime = 0.25f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform[] thighs, feet;      // left, right

        float weight = 1f;

        /// <summary>Call in the bind pose. The ankles are kept at least <paramref name="share"/> of their distance there apart.</summary>
        public void CaptureRest(Animator owner, float share)
        {
            animator = owner;
            thighs = new[] { owner.GetBoneTransform(HumanBodyBones.LeftUpperLeg), owner.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
            feet = new[] { owner.GetBoneTransform(HumanBodyBones.LeftFoot), owner.GetBoneTransform(HumanBodyBones.RightFoot) };
            minGap = Vector3.Dot(feet[1].position - feet[0].position, owner.transform.right) / owner.transform.lossyScale.x * share;
        }

        void LateUpdate()
        {
            if (animator == null || feet == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, state.IsTag(ShieldGuard.LooseTag) ? 0f : 1f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
            if (weight <= 0f) return;
            Transform unit = animator.transform; Vector3 side = unit.right, ahead = unit.forward;
            float lack = (minGap * unit.lossyScale.x - Vector3.Dot(feet[1].position - feet[0].position, side)) * weight;
            if (lack <= 0f) return;
            for (int i = 0; i < 2; i++)
            {
                Vector3 leg = Vector3.ProjectOnPlane(feet[i].position - thighs[i].position, ahead), outwards = i == 0 ? -side : side;
                if (leg.sqrMagnitude < 1e-6f) continue;
                float angle = Mathf.Min(Mathf.Asin(Mathf.Clamp01(lack * 0.5f / leg.magnitude)) * Mathf.Rad2Deg, maxAngle);
                if (Vector3.Dot(Vector3.Cross(ahead, leg), outwards) < 0f) angle = -angle;
                Quaternion sole = feet[i].rotation;
                thighs[i].rotation = Quaternion.AngleAxis(angle, ahead) * thighs[i].rotation;
                feet[i].rotation = sole;
            }
        }
    }
}
