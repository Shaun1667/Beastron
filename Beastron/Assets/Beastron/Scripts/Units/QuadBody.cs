using System.Collections.Generic;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// A dragon on four legs with a person's skeleton (the arms are its forelegs): clips made for a person do not fit it, so every frame the body is put back
    /// as it was modelled, standing, and posed from there. The animator only says which state it is in. In the air (see <see cref="DragonFlight"/>) the legs are drawn up;
    /// in a state named <see cref="HitState"/> it flinches; in death states (tag <see cref="ShieldGuard.LooseTag"/>) it sinks onto its belly with the neck stretched out.
    /// Runs before the flight and before the body is fitted to the ground. Sits next to the Animator.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class QuadBody : MonoBehaviour
    {
        public const string HitState = "Hit";

        [Tooltip("How far the hips sink when it lies down, in metres of the unit as modelled.")]
        public float lieDrop = 0.8f;
        [Tooltip("Seconds to go down once it is on the ground.")]
        public float collapseTime = 0.55f;
        [Tooltip("Degrees the neck is laid forward and the head turned back up when it lies, and the hind legs are spread.")]
        public float neckDown = 84f, headUp = 58f, legSpread = 70f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform[] bones;
        [SerializeField, HideInInspector] Vector3[] restPosition;
        [SerializeField, HideInInspector] Quaternion[] restRotation;

        DragonFlight flight; float down, flinch;

        /// <summary>0 = standing or flying, 1 = lying dead.</summary>
        public float Down => down;

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner; var list = new List<Transform>();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++) { var t = owner.GetBoneTransform((HumanBodyBones)i); if (t != null) list.Add(t); }
            bones = list.ToArray(); restPosition = new Vector3[bones.Length]; restRotation = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) { restPosition[i] = bones[i].localPosition; restRotation[i] = bones[i].localRotation; }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (animator == null || bones == null) return;
            for (int i = 0; i < bones.Length; i++) bones[i].SetLocalPositionAndRotation(restPosition[i], restRotation[i]);
            if (flight == null) TryGetComponent(out flight);
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool dead = state.IsTag(ShieldGuard.LooseTag);
            float air = flight != null ? Mathf.SmoothStep(0f, 1f, flight.Lift) : 0f, scale = transform.lossyScale.y;
            // it goes down only once it has come out of the sky
            down = dead ? Mathf.MoveTowards(down, 1f - air, dt / Mathf.Max(0.01f, collapseTime)) : Mathf.MoveTowards(down, 0f, dt / 0.3f);
            flinch = Mathf.MoveTowards(flinch, !dead && state.IsName(HitState) ? Mathf.Sin(Mathf.Clamp01(state.normalizedTime * 2.2f) * Mathf.PI) : 0f, dt / 0.12f);
            float c = Mathf.SmoothStep(0f, 1f, down), tuck = air * (1f - c);
            Vector3 side = transform.right, ahead = transform.forward;
            float sway = flight != null ? Mathf.Sin(flight.Phase - 2.4f) : 0f, breathe = Mathf.Sin(Time.time * 1.7f);

            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            hips.position -= transform.up * ((lieDrop * c + 0.06f * flinch) * scale);
            hips.rotation = Quaternion.AngleAxis(-5f * flinch, side) * hips.rotation;
            // chest and neck: breathing, thrown back when hit, laid on the ground in death
            Turn(HumanBodyBones.Chest, side, 1.2f * breathe * (1f - c) - 6f * flinch);
            Turn(HumanBodyBones.Neck, side, -2f * breathe * (1f - c) - 16f * flinch + neckDown * c + 10f * tuck);
            Turn(HumanBodyBones.Head, side, 12f * flinch - headUp * c - 8f * tuck);
            Turn(HumanBodyBones.Head, ahead, 22f * c);
            // forelegs: drawn up under the chest in the air; in death GroundFit lays them down
            foreach (var arm in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }) Turn(arm, side, (38f + 5f * sway) * tuck + 8f * flinch);
            foreach (var arm in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }) Turn(arm, side, -(72f + 6f * sway) * tuck);
            foreach (var arm in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand }) Turn(arm, side, 55f * tuck);
            // hind legs: trailing in the air, spread to the sides in death
            for (int s = -1; s <= 1; s += 2)
            {
                bool left = s < 0;
                Turn(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, side, (42f + 5f * sway) * tuck);
                Turn(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, ahead, s * legSpread * c);
                Turn(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, side, (30f + 4f * sway) * tuck + 25f * c);
                Turn(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, side, 48f * tuck + 30f * c);
            }
        }

        void Turn(HumanBodyBones bone, Vector3 axis, float degrees)
        {
            var t = animator.GetBoneTransform(bone);
            if (t != null && degrees != 0f) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }
    }
}
