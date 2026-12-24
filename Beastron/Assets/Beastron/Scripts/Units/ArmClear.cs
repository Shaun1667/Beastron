using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Keeps the thick arms of a big robot off its legs and its deep chest: clips made for a person let the hands hang where such a robot has its thighs, or clutch the chest.
    /// An arm that comes too close to a leg is swung outward at the shoulder, just as far as needed (not in animator states with the tag <see cref="ShieldGuard.LooseTag"/>, death);
    /// one that comes too close to the chest is pushed straight away from it. The legs can be set wider apart, for feet too broad to pass each other.
    /// Runs before the feet are fitted to the ground (GroundFit).
    /// Sits next to the Animator.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class ArmClear : MonoBehaviour
    {
        [Tooltip("Thickness (radius) of forearm and hand, and of the legs, in metres.")]
        public float armRadius = 0.33f, legRadius = 0.31f;
        [Tooltip("Furthest an arm is swung out, in degrees.")]
        public float maxTurn = 35f;
        [Tooltip("Degrees per second at which the swing follows.")]
        public float speed = 120f;

        [Tooltip("Degrees each leg is spread, the soles staying level.")]
        public float legSpread = 0f;
        [Tooltip("Size of the chest, a ball around a point in the space of the upper chest bone; 0 = not looked after.")]
        public float chestRadius = 0f;
        [HideInInspector] public Vector3 chestCenter;

        Animator animator; Transform chest;
        readonly Transform[,] arm = new Transform[2, 3], leg = new Transform[2, 3];
        readonly float[] turn = new float[2];

        void Start()
        {
            animator = GetComponent<Animator>(); chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            for (int s = 0; s < 2; s++)
            {
                arm[s, 0] = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                arm[s, 1] = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                arm[s, 2] = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                leg[s, 0] = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                leg[s, 1] = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                leg[s, 2] = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            }
        }

        void LateUpdate()
        {
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool loose = state.IsTag(ShieldGuard.LooseTag);
            Vector3 ahead = Vector3.ProjectOnPlane(animator.GetBoneTransform(HumanBodyBones.Hips).forward, transform.up).normalized;
            for (int s = 0; s < 2 && !loose; s++)
            {
                Quaternion sole = leg[s, 2].rotation;
                leg[s, 0].rotation = Quaternion.AngleAxis(s == 0 ? -legSpread : legSpread, ahead) * leg[s, 0].rotation; leg[s, 2].rotation = sole;
            }
            for (int s = 0; s < 2; s++)
            {
                Vector3 axis = s == 0 ? -ahead : ahead;      // swings the hand away from the body
                Quaternion before = arm[s, 0].rotation;
                float need = 0f;
                if (!loose)
                    while (need < maxTurn && Gap(s) < 0f) { need += 1f; arm[s, 0].rotation = Quaternion.AngleAxis(need, axis) * before; }
                turn[s] = Mathf.MoveTowards(turn[s], need, speed * Time.deltaTime);
                arm[s, 0].rotation = Quaternion.AngleAxis(turn[s], axis) * before;
                if (chestRadius > 0f && chest != null) OffChest(s);
            }
        }

        // Turns the arm at the shoulder until its deepest point is outside the chest.
        void OffChest(int s)
        {
            Vector3 c = chest.TransformPoint(chestCenter), root = arm[s, 0].position;
            float clear = (chestRadius + 0.25f) * transform.lossyScale.x;
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 elbow = arm[s, 1].position, tip = arm[s, 2].position + (arm[s, 2].position - elbow) * 0.4f, deep = tip;
                for (int i = 2; i < 6; i++) { Vector3 p = Vector3.Lerp(elbow, tip, i / 6f); if ((p - c).sqrMagnitude < (deep - c).sqrMagnitude) deep = p; }
                float inside = clear - (deep - c).magnitude;
                if (inside <= 0.002f) return;
                Vector3 r = deep - root, axis = Vector3.Cross(r, deep - c).normalized;
                float along = Vector3.Dot(Vector3.Cross(axis, r), (deep - c).normalized);      // way out per radian
                if (along < 0.05f) return;
                arm[s, 0].rotation = Quaternion.AngleAxis(Mathf.Min(inside / along * Mathf.Rad2Deg, 25f), axis) * arm[s, 0].rotation;
            }
        }

        // Smallest distance between the surfaces of forearm and hand and of the leg on the same side; negative = they overlap.
        float Gap(int s)
        {
            float best = float.MaxValue, scale = transform.lossyScale.x;
            Vector3 elbow = arm[s, 1].position, tip = arm[s, 2].position + (arm[s, 2].position - elbow) * 0.4f;
            for (int i = 1; i <= 6; i++)
            {
                Vector3 p = Vector3.Lerp(elbow, tip, i / 6f);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 a = leg[s, k].position, d = leg[s, k + 1].position - a;
                    best = Mathf.Min(best, (p - a - d * Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude)).magnitude);
                }
            }
            return best - (armRadius + legRadius) * scale;
        }
    }
}
