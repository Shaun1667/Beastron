using System.Collections.Generic;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Keeps the body out of the ground in animator states with the tag <see cref="ShieldGuard.LooseTag"/> (death): clips made for a person put
    /// long shins, big hands or back plates below it. The hips are lifted for trunk and legs; an arm is turned at the shoulder until it lies on the ground. Runs before the scripts that hold weapons.
    /// Sits next to the Animator.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GroundFit : MonoBehaviour
    {
        [Tooltip("Parts may sink this far into the ground.")]
        public float allowed = 0.02f;
        [Tooltip("Seconds to fade in and out.")]
        public float blendTime = 0.2f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform[] bones;
        [SerializeField, HideInInspector] Vector3[] points;           // outermost points of the body, each in its bone

        [SerializeField, HideInInspector] int[] limb;                 // per point: 0 = trunk and legs, 1 = left arm, 2 = right arm

        float weight;

        /// <summary>Call in the bind pose. Parts that hang on one of the given bones are left out.</summary>
        public void CaptureRest(Animator owner, List<Transform> weapons)
        {
            animator = owner;
            var b = new List<Transform>(); var p = new List<Vector3>(); var l = new List<int>();
            Transform left = owner.GetBoneTransform(HumanBodyBones.LeftUpperArm), right = owner.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var perBone = new Dictionary<int, List<Vector3>>();
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    int k = weights[i].boneIndex0;
                    if (!perBone.TryGetValue(k, out var list)) perBone[k] = list = new List<Vector3>();
                    list.Add(r.bones[k].InverseTransformPoint(r.transform.TransformPoint(verts[i])));
                }
                foreach (var pair in perBone)
                {
                    if (weapons.Exists(w => r.bones[pair.Key].IsChildOf(w))) continue;
                    Transform bone = r.bones[pair.Key];
                    int part = bone.IsChildOf(left) ? 1 : bone.IsChildOf(right) ? 2 : 0;
                    foreach (var q in Outermost(pair.Value)) { b.Add(bone); p.Add(q); l.Add(part); }
                }
            }
            bones = b.ToArray(); points = p.ToArray(); limb = l.ToArray();
        }

        /// <summary>The outermost points of a part in 26 directions.</summary>
        public static HashSet<Vector3> Outermost(List<Vector3> all)
        {
            var found = new HashSet<Vector3>();
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && y == 0 && z == 0) continue;
                Vector3 d = new Vector3(x, y, z), best = all[0];
                foreach (var q in all) if (Vector3.Dot(q, d) > Vector3.Dot(best, d)) best = q;
                found.Add(best);
            }
            return found;
        }

        void LateUpdate()
        {
            if (animator == null || bones == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, state.IsTag(ShieldGuard.LooseTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
            if (weight <= 0f) return;
            float floor = -allowed * transform.lossyScale.y;
            float lift = floor - Height(Lowest(0));
            if (lift > 0f) animator.GetBoneTransform(HumanBodyBones.Hips).position += transform.up * (lift * weight);
            LayArm(1, animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), floor);
            LayArm(2, animator.GetBoneTransform(HumanBodyBones.RightUpperArm), floor);
        }

        void LayArm(int part, Transform arm, float floor)
        {
            Quaternion before = arm.rotation;
            for (int pass = 0; pass < 4; pass++)      // another point may be the lowest after the turn
            {
                Vector3 low = Lowest(part), d = low - arm.position;
                if (Height(low) >= floor) break;
                float rise = Mathf.Clamp((floor + 0.002f - Height(arm.position)) / d.magnitude, -1f, 1f);
                Vector3 flat = Vector3.ProjectOnPlane(d, transform.up).normalized;
                if (flat == Vector3.zero) flat = transform.forward;
                arm.rotation = Quaternion.FromToRotation(d, flat * Mathf.Sqrt(1f - rise * rise) + transform.up * rise) * arm.rotation;
            }
            arm.rotation = Quaternion.Slerp(before, arm.rotation, weight);
        }

        Vector3 Lowest(int part)
        {
            Vector3 best = transform.position + transform.up * 1000f;
            for (int i = 0; i < bones.Length; i++)
            {
                if (limb[i] != part) continue;
                Vector3 p = bones[i].TransformPoint(points[i]);
                if (Height(p) < Height(best)) best = p;
            }
            return best;
        }

        float Height(Vector3 p) => Vector3.Dot(p - transform.position, transform.up);
    }
}
