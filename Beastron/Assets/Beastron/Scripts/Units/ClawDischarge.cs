using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Works the clawed hands of a unit that throws electricity: in animator states with the tag <see cref="FireTag"/>, or while <see cref="firing"/> is set,
    /// the fingers spread and tremble; otherwise they rest half closed. Sits next to the Animator; every finger is a bone of its own on the hand.
    /// </summary>
    public class ClawDischarge : MonoBehaviour
    {
        /// <summary>Tag of animator states that discharge.</summary>
        public const string FireTag = "ClawFire";

        [Tooltip("Set by game code to keep the claws discharging whatever the animation.")]
        public bool firing;
        [Tooltip("Degrees the fingers open while discharging, and close at rest, from the modelled pose.")]
        public float open = 24f, rest = -8f;
        [Tooltip("Seconds to open or close.")]
        public float openTime = 0.2f;
        [Tooltip("Degrees and speed of the trembling while discharging.")]
        public float tremble = 2.5f, trembleSpeed = 18f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform[] fingers;
        [SerializeField, HideInInspector] Quaternion[] restRotation;
        [SerializeField, HideInInspector] Vector3[] hinge;      // in the hand; a positive turn spreads the finger

        /// <summary>0 = at rest, 1 = fully open and discharging; for effects.</summary>
        public float Charge { get; private set; }

        /// <summary>Call in the bind pose, with straight arms.</summary>
        public void CaptureRest(Animator owner, Transform[] fingerBones)
        {
            animator = owner; fingers = fingerBones;
            restRotation = new Quaternion[fingers.Length]; hinge = new Vector3[fingers.Length];
            for (int i = 0; i < fingers.Length; i++)
            {
                Transform hand = fingers[i].parent;
                Vector3 along = (hand.position - hand.parent.position).normalized;
                Vector3 outward = Vector3.ProjectOnPlane(fingers[i].position - hand.position, along).normalized;
                restRotation[i] = fingers[i].localRotation;
                hinge[i] = hand.InverseTransformDirection(Vector3.Cross(along, outward));
            }
        }

        void LateUpdate()
        {
            if (animator == null || fingers == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            Charge = Mathf.MoveTowards(Charge, firing || state.IsTag(FireTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, openTime));
            float spread = Mathf.Lerp(rest, open, Mathf.SmoothStep(0f, 1f, Charge));
            for (int i = 0; i < fingers.Length; i++)
            {
                float shake = (Mathf.PerlinNoise(Time.time * trembleSpeed, i * 7.3f) - 0.5f) * 2f * tremble * Charge;
                fingers[i].localRotation = Quaternion.AngleAxis(spread + shake, hinge[i]) * restRotation[i];
            }
        }
    }
}
