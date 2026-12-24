using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Closes the big hands of a robot into fists in animator states with the tag <see cref="FistTag"/>, or while <see cref="clench"/> is set,
    /// opens them wide in states with <see cref="OpenTag"/>, and lets them hang loosely otherwise.
    /// The fingers of a hand move together: one bone turns about the knuckles, a second one about their middle joints. Sits next to the Animator.
    /// </summary>
    public class FistGrip : MonoBehaviour
    {
        /// <summary>Tags of animator states in which the hands are clenched, or spread.</summary>
        public const string FistTag = "Fist", OpenTag = "OpenHand";

        [Tooltip("Set by game code to clench the fists whatever the animation.")]
        public bool clench;
        [Tooltip("Degrees each joint is closed from the modelled pose: loose, clenched and spread.")]
        public float loose = 10f, closed = 40f, open = -12f;
        [Tooltip("Degrees per second.")]
        public float speed = 260f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform[] fingers;
        [SerializeField, HideInInspector] Quaternion[] rest;
        [SerializeField, HideInInspector] Vector3[] hinge;      // in the finger's parent; a positive turn closes
        float angle;

        /// <summary>How far the fingers are closed now, in degrees.</summary>
        public float Angle => angle;

        /// <summary>Call in the bind pose: arms out to the sides, palms down.</summary>
        public void CaptureRest(Animator owner, Transform[] fingerBones)
        {
            animator = owner; fingers = fingerBones;
            rest = new Quaternion[fingers.Length]; hinge = new Vector3[fingers.Length];
            for (int i = 0; i < fingers.Length; i++)
            {
                rest[i] = fingers[i].localRotation;
                Vector3 outward = Vector3.ProjectOnPlane(fingers[i].position - owner.transform.position, owner.transform.up).normalized;
                hinge[i] = fingers[i].parent.InverseTransformDirection(Vector3.Cross(owner.transform.up, outward) * -1f);
                // the turn has to take the finger tips, which point outward, down
                if (Vector3.Dot(Quaternion.AngleAxis(30f, fingers[i].parent.TransformDirection(hinge[i])) * outward, owner.transform.up) > 0f) hinge[i] = -hinge[i];
            }
        }

        void LateUpdate()
        {
            if (animator == null || fingers == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            float goal = clench || state.IsTag(FistTag) ? closed : state.IsTag(OpenTag) ? open : loose;
            angle = Mathf.MoveTowards(angle, goal, speed * Time.deltaTime);
            for (int i = 0; i < fingers.Length; i++) fingers[i].localRotation = Quaternion.AngleAxis(angle, hinge[i]) * rest[i];
        }
    }
}
