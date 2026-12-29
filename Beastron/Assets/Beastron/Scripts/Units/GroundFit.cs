using System.Collections.Generic;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Keeps the body out of the ground in animator states with the tag <see cref="ShieldGuard.LooseTag"/> (death): clips made for a person put
    /// long shins, big hands or back plates below it. The hips are lifted for trunk and legs; an arm is turned at the shoulder until it lies on the ground.
    /// In all other states a foot that dips into the ground (long feet under a high ankle) is turned at the ankle until its sole rests on it. Runs before the scripts that hold weapons.
    /// Sits next to the Animator.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GroundFit : MonoBehaviour
    {
        [Tooltip("Parts may sink this far into the ground.")]
        public float allowed = 0.02f;
        [Tooltip("Seconds to fade in and out.")]
        public float blendTime = 0.2f;
        [Tooltip("For a blade that is part of the hand: the wrist turns until the blade is out of the ground, in all states.")]
        public bool wrists;
        [Tooltip("Above 0: a foot that is a tall block under a high ankle. Height of the ankle over the sole, in the unit's own size; the hips are lifted until both ankles are at least this high, so that the feet need not be turned.")]
        public float ankleHeight;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform[] bones;
        [SerializeField, HideInInspector] Vector3[] points;           // outermost points of the body, each in its bone

        [SerializeField, HideInInspector] int[] limb;                 // per point: 0 = trunk and legs, 1 = left arm, 2 = right arm, 3 = left foot, 4 = right foot

        [SerializeField, HideInInspector] bool[] held;                // per point: in a hand or on something that hand holds

        // per point, four each: the bones its skin follows, where it is in each of them and how much it follows it. Soft skin near a joint is not where its first bone alone would put it.
        [SerializeField, HideInInspector] Transform[] skinBones;
        [SerializeField, HideInInspector] Vector3[] skinPoints;
        [SerializeField, HideInInspector] float[] skinWeights;

        float weight;

        /// <summary>Call in the bind pose. Parts that hang on one of the given bones are left out, and so is cloth that hangs freely.</summary>
        public void CaptureRest(Animator owner, List<Transform> weapons)
        {
            animator = owner;
            var b = new List<Transform>(); var p = new List<Vector3>(); var l = new List<int>(); var h = new List<bool>();
            var sb = new List<Transform>(); var sp = new List<Vector3>(); var sw = new List<float>();
            Transform leftHand = owner.GetBoneTransform(HumanBodyBones.LeftHand), rightHand = owner.GetBoneTransform(HumanBodyBones.RightHand);
            Transform left = owner.GetBoneTransform(HumanBodyBones.LeftUpperArm), right = owner.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform leftFoot = owner.GetBoneTransform(HumanBodyBones.LeftFoot), rightFoot = owner.GetBoneTransform(HumanBodyBones.RightFoot);
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var perBone = new Dictionary<int, List<Vector3>>(); var vertex = new Dictionary<(int, Vector3), int>();
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                var free = r.GetComponent<Cloth>() != null ? r.sharedMesh.colors : new Color[0];      // red = how free the cloth is
                for (int i = 0; i < verts.Length; i++)
                {
                    if (i < free.Length && free[i].r > 0.1f) continue;
                    int k = weights[i].boneIndex0;
                    if (!perBone.TryGetValue(k, out var list)) perBone[k] = list = new List<Vector3>();
                    list.Add(r.bones[k].InverseTransformPoint(r.transform.TransformPoint(verts[i])));
                    vertex[(k, list[list.Count - 1])] = i;
                }
                foreach (var pair in perBone)
                {
                    if (weapons.Exists(w => r.bones[pair.Key].IsChildOf(w))) continue;
                    Transform bone = r.bones[pair.Key];
                    // of a feathered wing only the thick shoulder carries the body, not the feathers hanging from it
                    if (bone.name == "LeftWing" || bone.name == "RightWing") pair.Value.RemoveAll(q => Vector3.Distance(bone.TransformPoint(q), bone.position) > 0.28f * owner.transform.lossyScale.y);
                    if (pair.Value.Count == 0) continue;
                    int part = bone.IsChildOf(left) ? 1 : bone.IsChildOf(right) ? 2 : bone.IsChildOf(leftFoot) ? 3 : bone.IsChildOf(rightFoot) ? 4 : 0;
                    foreach (var q in Outermost(pair.Value))
                    {
                        b.Add(bone); p.Add(q); l.Add(part); h.Add(bone.IsChildOf(leftHand) || bone.IsChildOf(rightHand));
                        var w = weights[vertex[(pair.Key, q)]]; Vector3 world = bone.TransformPoint(q);
                        void Follow(int index, float share) { sb.Add(r.bones[index]); sp.Add(r.bones[index].InverseTransformPoint(world)); sw.Add(share); }
                        Follow(w.boneIndex0, w.weight0); Follow(w.boneIndex1, w.weight1); Follow(w.boneIndex2, w.weight2); Follow(w.boneIndex3, w.weight3);
                    }
                }
            }
            bones = b.ToArray(); points = p.ToArray(); limb = l.ToArray(); held = h.ToArray();
            skinBones = sb.ToArray(); skinPoints = sp.ToArray(); skinWeights = sw.ToArray();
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

        void OnDisable() { weight = 0f; }

        void LateUpdate()
        {
            if (animator == null || bones == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, state.IsTag(ShieldGuard.LooseTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
            float floor = -allowed * transform.lossyScale.y;
            if (weight < 1f)
            {
                if (ankleHeight > 0f)
                {
                    float low = Mathf.Min(Height(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position), Height(animator.GetBoneTransform(HumanBodyBones.RightFoot).position));
                    float lacking = ankleHeight * transform.lossyScale.y - low;
                    if (lacking > 0f) animator.GetBoneTransform(HumanBodyBones.Hips).position += transform.up * (lacking * (1f - weight));
                }
                Lay(3, animator.GetBoneTransform(HumanBodyBones.LeftFoot), floor, 1f - weight);
                Lay(4, animator.GetBoneTransform(HumanBodyBones.RightFoot), floor, 1f - weight);
                float left = floor - Mathf.Min(Height(Lowest(3)), Height(Lowest(4)));    // the ankle itself is too low
                if (left > 0f) animator.GetBoneTransform(HumanBodyBones.Hips).position += transform.up * (left * (1f - weight));
            }
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (weight > 0f)
            {
                float lift = floor - Height(Lowest(0));
                if (lift > 0f) hips.position += transform.up * lift;      // in full also while fading: the feet have had only their share so far
                if (TryGetComponent<DragonFlight>(out var flight)) flight.SettleWings();
            }
            if (wrists && held != null && held.Length == bones.Length)
            {
                Lay(5, animator.GetBoneTransform(HumanBodyBones.LeftHand), floor, 1f);
                Lay(6, animator.GetBoneTransform(HumanBodyBones.RightHand), floor, 1f);
            }
            if (weight <= 0f) return;
            Lay(1, animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), floor, weight);
            Lay(2, animator.GetBoneTransform(HumanBodyBones.RightUpperArm), floor, weight);
            // an arm that lies under the body cannot be turned out of the ground: the body lies on it
            float under = floor - Mathf.Min(Height(Lowest(1)), Height(Lowest(2)));
            if (under > 0f) hips.position += transform.up * (under * weight);
        }

        // Turns an arm at the shoulder, or a foot at the ankle, until its lowest point is on the ground.
        void Lay(int part, Transform limbRoot, float floor, float amount)
        {
            Quaternion before = limbRoot.rotation;
            for (int pass = 0; pass < 4; pass++)      // another point may be the lowest after the turn
            {
                Vector3 low = Lowest(part), d = low - limbRoot.position;
                if (Height(low) >= floor) break;
                float rise = Mathf.Clamp((floor + 0.002f - Height(limbRoot.position)) / d.magnitude, -1f, 1f);
                Vector3 flat = Vector3.ProjectOnPlane(d, transform.up).normalized;
                if (flat == Vector3.zero) flat = transform.forward;
                limbRoot.rotation = Quaternion.FromToRotation(d, flat * Mathf.Sqrt(1f - rise * rise) + transform.up * rise) * limbRoot.rotation;
            }
            limbRoot.rotation = Quaternion.Slerp(before, limbRoot.rotation, amount);
        }

        // The trunk (0) includes the feet; 5 and 6 are the hands with what they hold.
        Vector3 Lowest(int part)
        {
            Vector3 best = transform.position + transform.up * 1000f;
            bool blended = skinWeights != null && skinWeights.Length == 4 * bones.Length;
            for (int i = 0; i < bones.Length; i++)
            {
                if (part == 5 || part == 6 ? limb[i] != part - 4 || !held[i] : limb[i] != part && !(part == 0 && (limb[i] == 3 || limb[i] == 4))) continue;
                Vector3 p = Vector3.zero;
                if (blended) for (int j = 4 * i; j < 4 * i + 4; j++) { if (skinWeights[j] > 0f) p += skinBones[j].TransformPoint(skinPoints[j]) * skinWeights[j]; }
                else p = bones[i].TransformPoint(points[i]);      // a prefab from before the skin was stored
                if (Height(p) < Height(best)) best = p;
            }
            return best;
        }

        float Height(Vector3 p) => Vector3.Dot(p - transform.position, transform.up);
    }
}
