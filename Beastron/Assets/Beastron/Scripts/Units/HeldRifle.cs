using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Holds a long gun with both hands: it stays gripped by the right hand, points over the palm of the left hand and stands upright,
    /// and the left arm is then stretched or bent so that its palm really carries the fore-end. Clips made for a gun of another size
    /// keep working that way. In animator states with the tags <see cref="AimTag"/> and <see cref="FireTag"/> the butt is set against the right
    /// shoulder, the barrel points straight ahead and the head leans to the sight; a shot kicks the gun back. In animator states with the tag <see cref="ShieldGuard.LooseTag"/> (death) the left hand lets go.
    /// The gun is kept out of the ground at all times. Sits on the gun's own bone, a child of the right hand.
    /// </summary>
    public class HeldRifle : MonoBehaviour
    {
        [Tooltip("Where the left palm may carry the gun, in metres in front of the grip.")]
        public Vector2 foreEnd = new Vector2(0.42f, 0.8f);
        [Tooltip("How far the right wrist may turn to help; the gun turns in the grip for the rest.")]
        [Range(0f, 90f)] public float maxWrist = 35f;
        [Tooltip("Direction of the left fingers under the gun: 0 = across it, 90 = along the barrel.")]
        [Range(0f, 90f)] public float fingerAngle = 40f;
        [Tooltip("Seconds to take the gun with the left hand and to let go of it.")]
        public float blendTime = 0.2f;
        [Tooltip("The gun is kept this far above the unit's feet.")]
        public float groundGap = 0.02f;

        [Header("Aiming")]
        [Tooltip("Seconds to bring the butt to the shoulder and to take it down again.")]
        public float aimTime = 0.45f;
        [Tooltip("Place of the butt in the unit's own directions, from the point between right shoulder and neck.")]
        public Vector3 shoulderOffset = new Vector3(0f, 0.08f, 0.1f);
        [Tooltip("How far the head leans to the sight, in degrees.")]
        public float headLean = 15f;
        [Tooltip("Seconds from the start of the shot state to the shot.")]
        public float shotDelay = 0.1f;
        [Tooltip("Kick of a shot: metres back and degrees up.")]
        public Vector2 recoil = new Vector2(0.07f, 6f);

        /// <summary>Tag of animator states in which the gun is aimed.</summary>
        public const string AimTag = "RifleAim";
        /// <summary>Tag of the animator state that fires one shot.</summary>
        public const string FireTag = "RifleFire";

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 restPosition;       // in the hand
        [SerializeField, HideInInspector] Quaternion restRotation;    // in the hand
        [SerializeField, HideInInspector] Vector3 barrel, up;         // in the gun
        [SerializeField, HideInInspector] float[] underside;          // height of the gun's lower edge along `up`, every Step metres in front of the grip
        [SerializeField, HideInInspector] Vector3 muzzle, butt;       // in the gun
        [SerializeField, HideInInspector] Vector3[] outline;          // outermost points, in the gun
        [SerializeField, HideInInspector] Vector3 palm, palmNormal, fingers;   // in the left hand

        [SerializeField, HideInInspector] Vector3 buttPlate;          // middle of the butt, in the gun
        [SerializeField, HideInInspector] Vector3 shoulder;           // where the butt goes, in the upper chest
        [SerializeField, HideInInspector] Quaternion headRest;        // relative to the unit

        const float Step = 0.05f;
        float weight = 1f, aim;

        /// <summary>Muzzle position in the world, for shots and effects.</summary>
        public Vector3 Muzzle => transform.TransformPoint(muzzle);
        /// <summary>Direction of the barrel in the world.</summary>
        public Vector3 Barrel => transform.TransformDirection(barrel);

        /// <summary>Distance in metres between the left palm and the underside of the gun, for checks.</summary>
        public float PalmGap
        {
            get
            {
                Vector3 p = transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftHand).TransformPoint(palm));
                float d = Vector3.Dot(p, barrel);
                return transform.TransformVector(p - barrel * d - up * Under(d)).magnitude;
            }
        }
        /// <summary>How far the gun has slipped out of the right hand, in metres, for checks.</summary>
        public float GripSlip => Vector3.Distance(transform.position, transform.parent.TransformPoint(restPosition));

        /// <summary>Call in the bind pose (arms spread, palms down).</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int bone = System.Array.IndexOf(r.bones, transform);
                if (bone < 0) continue;
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                    if (weights[i].boneIndex0 == bone && weights[i].weight0 > 0.9f) points.Add(transform.InverseTransformPoint(r.transform.TransformPoint(verts[i])));
            }
            if (points.Count == 0) return;
            outline = new System.Collections.Generic.List<Vector3>(GroundFit.Outermost(points)).ToArray();

            // long axis of the gun, towards the end further from the grip; with the arms spread the thumb, and so the top of the gun, points to the front
            Vector3 mean = Vector3.zero, axis = Vector3.zero;
            foreach (var p in points) { mean += p / points.Count; if (p.sqrMagnitude > axis.sqrMagnitude) axis = p; }
            Vector3 far = axis;
            for (int k = 0; k < 30; k++)
            {
                Vector3 next = Vector3.zero;
                foreach (var p in points) next += (p - mean) * Vector3.Dot(p - mean, axis);
                axis = next.normalized;
            }
            barrel = Vector3.Dot(axis, far) < 0f ? -axis : axis;
            up = Vector3.ProjectOnPlane(transform.InverseTransformDirection(owner.transform.forward), barrel).normalized;

            float front = 0f, back = 0f;
            underside = new float[40];
            for (int k = 0; k < underside.Length; k++) underside[k] = float.MaxValue;
            foreach (var p in points)
            {
                float d = Vector3.Dot(p, barrel);
                if (d > front) { front = d; muzzle = p; }
                if (d < back) { back = d; butt = p; }
                int k = Mathf.RoundToInt(d / Step);
                if (k >= 0 && k < underside.Length) underside[k] = Mathf.Min(underside[k], Vector3.Dot(p, up));
            }

            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            Quaternion toGun = Quaternion.Inverse(Quaternion.LookRotation(barrel, up));
            foreach (var p in points)
                if (Vector3.Dot(p, barrel) < back + 0.04f) { low = Vector3.Min(low, toGun * p); high = Vector3.Max(high, toGun * p); }
            buttPlate = Quaternion.Inverse(toGun) * new Vector3((low.x + high.x) * 0.5f, (low.y + high.y) * 0.5f, back);

            Transform chest = Chest(owner), neck = owner.GetBoneTransform(HumanBodyBones.Neck), arm = owner.GetBoneTransform(HumanBodyBones.RightUpperArm), head = owner.GetBoneTransform(HumanBodyBones.Head);
            Vector3 pocket = arm.position; Vector3 across = Vector3.Project((neck != null ? neck : head).position - arm.position, owner.transform.right);
            shoulder = chest.InverseTransformPoint(pocket + across * 0.62f + owner.transform.TransformVector(shoulderOffset));
            headRest = Quaternion.Inverse(owner.transform.rotation) * head.rotation;

            Transform hand = owner.GetBoneTransform(HumanBodyBones.LeftHand), lower = owner.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Vector3 along = (hand.position - lower.position).normalized, down = -owner.transform.up;
            fingers = hand.InverseTransformDirection(along);
            palmNormal = hand.InverseTransformDirection(down);
            palm = Vector3.zero;
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int bone = System.Array.IndexOf(r.bones, hand);
                if (bone < 0) continue;
                // the palm: the lowest point of the hand between wrist and fingers
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                float length = 0f, depth = 0f;
                for (int i = 0; i < verts.Length; i++) if (weights[i].boneIndex0 == bone && weights[i].weight0 > 0.9f) length = Mathf.Max(length, Vector3.Dot(r.transform.TransformPoint(verts[i]) - hand.position, along));
                for (int i = 0; i < verts.Length; i++)
                {
                    if (weights[i].boneIndex0 != bone || weights[i].weight0 <= 0.9f) continue;
                    Vector3 p = r.transform.TransformPoint(verts[i]) - hand.position; float d = Vector3.Dot(p, along);
                    if (d > length * 0.4f && d < length * 0.6f && Mathf.Abs(Vector3.Dot(p, owner.transform.forward)) < 0.03f) depth = Mathf.Max(depth, Vector3.Dot(p, down));
                }
                if (length > 0.05f) palm = hand.InverseTransformPoint(hand.position + along * length * 0.5f + down * depth);
            }
        }

        void LateUpdate()
        {
            if (animator == null || underside == null || underside.Length == 0) return;
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            weight = Mathf.MoveTowards(weight, state.IsTag(ShieldGuard.LooseTag) ? 0f : 1f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
            float w = Mathf.SmoothStep(0f, 1f, weight);
            bool fire = state.IsTag(FireTag);
            aim = Mathf.MoveTowards(aim, fire || state.IsTag(AimTag) ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, aimTime));
            if (w > 0f) PointOverLeftHand(w);
            if (aim > 0f) Shoulder(Mathf.SmoothStep(0f, 1f, aim), fire ? state.normalizedTime * state.length - shotDelay : -1f);
            if (w > 0f) CarryWithLeftHand(w);
            KeepOutOfGround();
        }

        static Transform Chest(Animator a) => a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest) ?? a.GetBoneTransform(HumanBodyBones.Spine);

        // Butt against the shoulder, barrel straight ahead, head at the sight; the right arm follows the grip.
        void Shoulder(float a, float sinceShot)
        {
            Transform unit = animator.transform, right = transform.parent, head = animator.GetBoneTransform(HumanBodyBones.Head);
            float kick = sinceShot < 0f ? 0f : Mathf.Min(1f, sinceShot / 0.03f) * Mathf.Exp(-Mathf.Max(0f, sinceShot - 0.03f) / 0.12f);
            Quaternion look = unit.rotation * Quaternion.Euler(-recoil.y * kick, 0f, 0f);
            Quaternion rotation = Quaternion.Slerp(transform.rotation, look * Quaternion.Inverse(Quaternion.LookRotation(barrel, up)), a);
            Vector3 butt = Chest(animator).TransformPoint(shoulder) - unit.forward * (recoil.x * kick);
            Vector3 position = Vector3.Lerp(transform.position, butt - rotation * Vector3.Scale(buttPlate, transform.lossyScale), a);

            Quaternion handRotation = Quaternion.Slerp(right.rotation, rotation * Quaternion.Inverse(restRotation), a);
            Vector3 wrist = position - handRotation * Vector3.Scale(restPosition, right.lossyScale);
            Reach(animator.GetBoneTransform(HumanBodyBones.RightUpperArm), animator.GetBoneTransform(HumanBodyBones.RightLowerArm), right, wrist);
            right.rotation = handRotation;
            transform.SetPositionAndRotation(position, rotation);
            head.rotation = Quaternion.Slerp(head.rotation, unit.rotation * Quaternion.Euler(0f, 0f, -headLean) * headRest, a);
        }

        void PointOverLeftHand(float w)
        {
            Transform unit = animator.transform, right = transform.parent, hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Quaternion inGun = Quaternion.LookRotation(barrel, up);
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 to = hand.TransformPoint(palm) - transform.position;
                float fore = Mathf.Clamp(to.magnitude, foreEnd.x, foreEnd.y);
                Vector3 line = to.normalized, side = Vector3.Cross(unit.up, line).normalized, top = Vector3.Cross(line, side);
                // the palm lies under the barrel, not on its axis
                float drop = Mathf.Atan2(-Under(fore), fore) * Mathf.Rad2Deg;
                line = Quaternion.AngleAxis(-drop, side) * line; top = Quaternion.AngleAxis(-drop, side) * top;
                Quaternion want = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(line, top) * Quaternion.Inverse(inGun), w);
                Quaternion turn = want * Quaternion.Inverse(transform.rotation);
                right.rotation = Quaternion.RotateTowards(Quaternion.identity, turn, pass == 0 ? maxWrist : 0f) * right.rotation;
                transform.rotation = want;
            }
        }

        // Left hand under the fore-end, palm up, fingers around its right side.
        void CarryWithLeftHand(float w)
        {
            Transform hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            float fore = Mathf.Clamp(Vector3.Dot(hand.TransformPoint(palm) - transform.position, transform.TransformDirection(barrel)), foreEnd.x, foreEnd.y);
            Vector3 b = transform.TransformDirection(barrel), u = transform.TransformDirection(up), r = Vector3.Cross(u, b);
            Vector3 along = Quaternion.AngleAxis(-fingerAngle, u) * r;
            Quaternion grip = Quaternion.LookRotation(along, u) * Quaternion.Inverse(Quaternion.LookRotation(fingers, palmNormal));
            Quaternion handRotation = Quaternion.Slerp(hand.rotation, grip, w);
            Transform upper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            float reach = (lower.position - upper.position).magnitude + (hand.position - lower.position).magnitude;
            Vector3 palmOffset = handRotation * Vector3.Scale(palm, hand.lossyScale), wrist = hand.position;
            for (float d = fore; d >= foreEnd.x - 0.001f; d -= 0.02f)      // slide back along the gun until the arm reaches
            {
                wrist = transform.position + b * d + u * Under(d) - palmOffset;
                if ((wrist - upper.position).magnitude < reach * 0.985f) break;
            }
            Reach(upper, lower, hand, Vector3.Lerp(hand.position, wrist, w));
            hand.rotation = handRotation;
        }

        float Under(float d)
        {
            float x = Mathf.Clamp(d / Step, 0f, underside.Length - 1.001f); int k = (int)x;
            return Mathf.Min(underside[k], underside[k + 1]);
        }

        // Two-bone reach that keeps the elbow in the plane it is in.
        static void Reach(Transform upper, Transform lower, Transform hand, Vector3 target)
        {
            float a = (lower.position - upper.position).magnitude, b = (hand.position - lower.position).magnitude;
            Vector3 to = target - upper.position; float c = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            Vector3 bend = Vector3.ProjectOnPlane(lower.position - upper.position, to).normalized;
            if (bend == Vector3.zero) bend = Vector3.ProjectOnPlane(-upper.up, to).normalized;
            float cos = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
            Vector3 elbow = upper.position + to.normalized * (a * cos) + bend * (a * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, upper.position + to.normalized * c - lower.position) * lower.rotation;
        }

        void KeepOutOfGround()
        {
            Transform unit = animator.transform;
            float gap = groundGap * unit.lossyScale.y, grip = Height(unit, transform.position);
            foreach (var e in new[] { muzzle, butt })
            {
                Vector3 end = transform.TransformPoint(e), d = end - transform.position;
                if (Height(unit, end) >= gap) continue;
                float rise = Mathf.Clamp((gap - grip) / d.magnitude, -1f, 1f);
                Vector3 flat = Vector3.ProjectOnPlane(d, unit.up).normalized;
                if (flat == Vector3.zero) flat = unit.forward;
                transform.rotation = Quaternion.FromToRotation(d, flat * Mathf.Sqrt(1f - rise * rise) + unit.up * rise) * transform.rotation;
            }
            float lowest = grip;
            foreach (var p in outline) lowest = Mathf.Min(lowest, Height(unit, transform.TransformPoint(p)));
            if (lowest < gap) transform.position += unit.up * (gap - lowest);
        }

        static float Height(Transform unit, Vector3 p) => Vector3.Dot(p - unit.position, unit.up);
    }
}
