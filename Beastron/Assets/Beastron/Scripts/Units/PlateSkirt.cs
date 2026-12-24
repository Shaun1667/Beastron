using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// A skirt of hard plates, cut into a left and a right half that hang from the hips: each half swings with the thigh under it, but only part of the way,
    /// so that the plates give way to a stride without looking like trousers. Sits next to the Animator; runs after the legs have been fitted to the ground.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class PlateSkirt : MonoBehaviour
    {
        [Tooltip("Share of the thigh's swing that its half of the skirt follows.")]
        [Range(0f, 1f)] public float share = 0.7f;
        [Tooltip("Furthest a half swings, in degrees.")]
        public float maxAngle = 60f;

        [SerializeField, HideInInspector] Transform[] halves, thighs;
        [SerializeField, HideInInspector] Quaternion[] halfRest, thighRest;      // local; halves and thighs both hang on the hips

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Animator owner, Transform left, Transform right)
        {
            halves = new[] { left, right };
            thighs = new[] { owner.GetBoneTransform(HumanBodyBones.LeftUpperLeg), owner.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
            halfRest = System.Array.ConvertAll(halves, h => h.localRotation); thighRest = System.Array.ConvertAll(thighs, t => t.localRotation);
        }

        void LateUpdate()
        {
            if (halves == null) return;
            for (int i = 0; i < halves.Length; i++)
            {
                Quaternion swing = thighs[i].localRotation * Quaternion.Inverse(thighRest[i]);
                float angle = Quaternion.Angle(Quaternion.identity, swing), wanted = Mathf.Min(angle * share, maxAngle);
                halves[i].localRotation = (angle > 0.01f ? Quaternion.Slerp(Quaternion.identity, swing, wanted / angle) : Quaternion.identity) * halfRest[i];
            }
        }
    }
}
