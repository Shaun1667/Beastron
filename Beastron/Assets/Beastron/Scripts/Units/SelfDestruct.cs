using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// The bomb of a walking bomb goes off: in animator states with the tag <see cref="StateTag"/>, or while <see cref="armed"/> is set, the round body swells and throbs
    /// faster and faster, shakes, and after <see cref="fuseTime"/> raises <see cref="Exploded"/> and the unit is no longer drawn (the blast itself is an effect of the game).
    /// Head and arms keep their size and ride on the growing shell. Leaving the state brings the unit back, for the rig test. Sits next to the Animator.
    /// </summary>
    public class SelfDestruct : MonoBehaviour
    {
        public const string StateTag = "Explode";

        [Tooltip("Set by game code to start the fuse whatever the animation.")]
        public bool armed;
        [Tooltip("Seconds from arming to the blast.")]
        public float fuseTime = 1.6f;
        [Tooltip("How much the body has grown at the end, and how much it throbs on top of that, as a share of its size.")]
        public float swell = 0.16f, throb = 0.035f;
        [Tooltip("Degrees the body shakes at the end.")]
        public float shake = 2.5f;

        /// <summary>Raised once when the fuse has run out.</summary>
        public event System.Action Exploded;
        /// <summary>0..1: how far the fuse has burnt, for sound and glow.</summary>
        public float Fuse { get; private set; }
        public int Blasts { get; private set; }
        public bool Gone => gone;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform body;
        [SerializeField, HideInInspector] Transform[] riders;      // what hangs on the body: neck and shoulders
        [SerializeField, HideInInspector] Renderer[] renderers;
        float phase; bool gone, swollen;

        public void CaptureRest(Animator owner)
        {
            animator = owner; body = owner.GetBoneTransform(HumanBodyBones.UpperChest);
            riders = new Transform[body.childCount]; for (int i = 0; i < riders.Length; i++) riders[i] = body.GetChild(i);
            renderers = GetComponentsInChildren<Renderer>();
        }

        void Show(bool on) { foreach (var r in renderers) r.enabled = on; }

        void LateUpdate()
        {
            if (animator == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (!armed && !state.IsTag(StateTag))
            {
                if (gone) Show(true);
                if (swollen) { body.localScale = Vector3.one; foreach (var r in riders) r.localScale = Vector3.one; }
                gone = swollen = false; Fuse = phase = 0f;
                return;
            }
            float dt = Time.deltaTime;
            Fuse = Mathf.Min(1f, Fuse + dt / Mathf.Max(0.05f, fuseTime));
            if (Fuse >= 1f && !gone) { gone = true; Blasts++; Show(false); Exploded?.Invoke(); }
            phase += dt * (8f + 34f * Fuse);
            float s = 1f + swell * Fuse * Fuse + throb * (0.3f + Fuse) * Mathf.Sin(phase);
            body.localScale = Vector3.one * s; foreach (var r in riders) r.localScale = Vector3.one / s; swollen = true;
            body.localRotation *= Quaternion.Euler(Mathf.Sin(phase * 1.7f) * shake * Fuse, 0f, Mathf.Cos(phase * 2.3f) * shake * Fuse);
        }
    }
}
