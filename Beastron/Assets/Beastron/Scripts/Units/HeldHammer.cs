using System.Collections.Generic;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// A long hammer or axe for two hands. It never leaves the right hand. In animator states with the tag <see cref="CarryTag"/> it is carried across the
    /// body, its shaft running through both hands. In every other state it follows the right hand alone, as the clip swings it, and the left hand
    /// takes hold of the shaft whenever the clip brings it near (the blow) and lets go when it is thrown wide (winding up).
    /// Two blows get help, because their clips are made for a short weapon and would drag a long one through the body afterwards: with the tag <see cref="SlamTag"/> the
    /// head comes down on the ground in front of the unit and rests there for a moment, with <see cref="SweepTag"/> it swings round; both then go back to carrying.
    /// In states with the tag <see cref="ShieldGuard.LooseTag"/> (death) the left hand stays off. The weapon is kept out of the ground at all times.
    /// Sits on the weapon's own bone, a child of the right hand, which lies on the middle line of the shaft.
    /// </summary>
    public class HeldHammer : MonoBehaviour
    {
        public const string CarryTag = "HammerCarry", SlamTag = "HammerSlam", SweepTag = "HammerSweep";

        [Tooltip("Where the left hand may hold the shaft, in metres from the right hand towards the head.")]
        public Vector2 foreHand = new Vector2(0.35f, 0.7f);
        [Tooltip("The same towards the lower end, used while the hammer lies on the ground: the right hand has then crossed over.")]
        public Vector2 rearHand = new Vector2(0.28f, 0.55f);
        [Tooltip("The left hand joins when the clip brings it closer to the shaft than the first distance, and is quite free beyond the second.")]
        public Vector2 joinDistance = new Vector2(0.45f, 0.8f);
        [Tooltip("How far the right wrist may turn to help while carrying; the shaft turns in the grip for the rest.")]
        [Range(0f, 90f)] public float maxWrist = 60f;
        [Tooltip("While carrying, both hands are held this much further to the front than in the clip, in metres, so that the shaft clears the belly and the belt.")]
        public float carryForward = 0.1f;
        [Tooltip("Seconds to change between carrying and swinging, and for the left hand to take hold or let go.")]
        public float blendTime = 0.2f;
        [Tooltip("The weapon is kept this far above the unit's feet.")]
        public float groundGap = 0.02f;

        [Tooltip("When the dead unit's hand is lower than this, in metres, the weapon tips over onto the ground.")]
        public float fallHeight = 0.45f;

        [Header("Blows")]
        [Tooltip("Seconds into the slam clip: the hammer starts to come down, hits the ground, is lifted again.")]
        public Vector3 slamTimes = new Vector3(0.66f, 0.82f, 1.3f);
        [Tooltip("Where the head hits the ground, in the unit's own directions.")]
        public Vector3 slamPoint = new Vector3(0f, 0f, 1.7f);
        [Tooltip("How high the head is lifted in front of the unit before the hammer is turned across the body again, in metres.")]
        public float liftHeight = 1f;
        [Tooltip("Seconds into the sweep clip after which the hammer is carried again.")]
        public float sweepEnd = 1.25f;
        [Tooltip("Seconds to lift the hammer from the ground, or to catch it after the sweep.")]
        public float recoverTime = 0.35f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 restPosition;       // in the right hand
        [SerializeField, HideInInspector] Quaternion restRotation;    // in the right hand
        [SerializeField, HideInInspector] Vector3 shaft;              // towards the head, in the weapon
        [SerializeField, HideInInspector] Vector3 face;               // out of a striking face, in the weapon
        [SerializeField, HideInInspector] Vector3[] outline;          // outermost points, in the weapon
        [SerializeField, HideInInspector] Vector3 hole, thumb;        // in the left hand: middle of the closed fist, and where the shaft comes out at the thumb

        float carry = 1f, joined = 1f, slam, fall;
        bool behind;        // the left hand holds below the right one

        /// <summary>1 = the head is on the ground.</summary>
        public float Slam => slam;

        /// <summary>1 = the left hand holds the shaft.</summary>
        public float Joined => joined;
        /// <summary>Distance between the left fist and the middle line of the shaft, in metres, for checks.</summary>
        public float FistGap
        {
            get
            {
                Vector3 d = animator.GetBoneTransform(HumanBodyBones.LeftHand).TransformPoint(hole) - transform.position;
                return Vector3.ProjectOnPlane(d, transform.TransformDirection(shaft)).magnitude;
            }
        }
        /// <summary>Height of the lowest point of the weapon above the unit's feet, for checks.</summary>
        public float Lowest
        {
            get { float low = float.MaxValue; foreach (var p in outline) low = Mathf.Min(low, Height(transform.TransformPoint(p))); return low; }
        }

        /// <summary>Call in the bind pose (arms spread, palms down), where the weapon lies in the right hand pointing to the front.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            shaft = transform.InverseTransformDirection(owner.transform.forward);
            face = transform.InverseTransformDirection(owner.transform.right);     // the forearm swings in the plane of shaft and arm
            var points = new List<Vector3>();
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int bone = System.Array.IndexOf(r.bones, transform);
                if (bone < 0) continue;
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                    if (weights[i].boneIndex0 == bone && weights[i].weight0 > 0.9f) points.Add(transform.InverseTransformPoint(r.transform.TransformPoint(verts[i])));
            }
            outline = new List<Vector3>(GroundFit.Outermost(points)).ToArray();
            // the left hand is the mirror image of the right one
            var hand = owner.GetBoneTransform(HumanBodyBones.LeftHand);
            Vector3 mirrored = owner.transform.InverseTransformPoint(transform.position); mirrored.x = -mirrored.x;
            hole = hand.InverseTransformPoint(owner.transform.TransformPoint(mirrored));
            thumb = hand.InverseTransformDirection(owner.transform.forward);
        }

        void LateUpdate()
        {
            if (animator == null || outline == null || outline.Length == 0) return;
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool carried = state.IsTag(CarryTag), loose = state.IsTag(ShieldGuard.LooseTag);
            float step = Time.deltaTime / Mathf.Max(0.01f, blendTime);
            float time = state.normalizedTime * state.length;
            bool slamming = state.IsTag(SlamTag) && time > slamTimes.x && time < slamTimes.z, over = state.IsTag(SlamTag) && time >= slamTimes.z || state.IsTag(SweepTag) && time > sweepEnd;
            float recover = Time.deltaTime / Mathf.Max(0.01f, recoverTime);
            carry = Mathf.MoveTowards(carry, carried || over ? 1f : 0f, over ? recover : step);
            // afterwards it is lifted in front of the unit and only then turned across the body: the way back to the clip's own pose leads through the legs
            bool lifting = state.IsTag(SlamTag) && over && carry < 1f && slam > 0f;
            slam = Mathf.MoveTowards(slam, slamming || lifting ? 1f : 0f, slamming ? Time.deltaTime / Mathf.Max(0.01f, slamTimes.y - slamTimes.x) : recover);
            if (slam > 0f) BringDown(slam * slam * (3f - 2f * slam), lifting ? 2f * liftHeight * carry : 0f);
            if (carry > 0f) HoldForward(Mathf.SmoothStep(0f, 1f, carry));
            if (carry > 0f) PointThroughLeftHand(Mathf.SmoothStep(0f, 1f, carry));
            // once the dead unit's hand is down on the ground the weapon tips over instead of standing on its end
            fall = loose && Height(transform.position) < fallHeight * animator.transform.lossyScale.y ? Mathf.MoveTowards(fall, 1f, Time.deltaTime / 0.45f) : loose ? fall : 0f;
            if (fall > 0f) TipOver(fall * fall);
            KeepOutOfGround();

            float near = 1f - Mathf.InverseLerp(joinDistance.x, joinDistance.y, OffShaft());
            // it changes sides by letting go first
            if (slamming && joined <= 0.35f) behind = true;
            if (!slamming && joined <= 0f) behind = false;
            joined = Mathf.MoveTowards(joined, loose || behind != slamming ? 0f : carried || slamming || over ? 1f : near, step);
            if (joined > 0f) TakeWithLeftHand(Mathf.SmoothStep(0f, 1f, joined));
        }

        // from where the clip has the left fist to the nearest place it may hold
        float OffShaft()
        {
            Vector3 fist = animator.GetBoneTransform(HumanBodyBones.LeftHand).TransformPoint(hole), axis = transform.TransformDirection(shaft);
            float d = Mathf.Clamp(Vector3.Dot(fist - transform.position, axis), foreHand.x, foreHand.y);
            return Vector3.Distance(fist, transform.position + axis * d);
        }

        void TipOver(float w)
        {
            Vector3 up = animator.transform.up, axis = transform.TransformDirection(shaft), flat = Vector3.ProjectOnPlane(axis, up);
            Vector3 away = Vector3.ProjectOnPlane(transform.position - animator.GetBoneTransform(HumanBodyBones.Chest).position, up).normalized;     // away from the body when it stands nearly upright
            flat = (flat + away * 0.35f).normalized;
            transform.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(axis, flat), w) * transform.rotation;
        }

        // shaft towards the point on the ground (KeepOutOfGround then lets the head lie on it), a striking face down
        void BringDown(float w, float lift)
        {
            Vector3 to = animator.transform.TransformPoint(slamPoint + Vector3.up * lift) - transform.position, down = -animator.transform.up;
            Vector3 side = transform.TransformDirection(face); if (Vector3.Dot(side, down) < 0f) down = -down;     // the hammer has two faces: use the nearer one
            Quaternion want = Quaternion.LookRotation(to, down) * Quaternion.Inverse(Quaternion.LookRotation(shaft, face));
            Quaternion turned = Quaternion.Slerp(transform.rotation, want, w), turn = turned * Quaternion.Inverse(transform.rotation);
            transform.parent.rotation = Quaternion.RotateTowards(Quaternion.identity, turn, maxWrist) * transform.parent.rotation;
            transform.rotation = turned;
        }

        void HoldForward(float w)
        {
            Vector3 by = animator.transform.forward * (carryForward * w * animator.transform.lossyScale.y);
            Forward(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, by);
            Forward(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, by);
        }

        void Forward(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, Vector3 by)
        {
            Transform hand = animator.GetBoneTransform(end); Quaternion rotation = hand.rotation;
            Reach(animator.GetBoneTransform(upper), animator.GetBoneTransform(lower), hand, hand.position + by);
            hand.rotation = rotation;
        }

        void PointThroughLeftHand(float w)
        {
            Transform right = transform.parent, left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 line = left.TransformPoint(hole) - transform.position;
                Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(transform.TransformDirection(shaft), line), w);
                Quaternion want = turn * transform.rotation;
                right.rotation = Quaternion.RotateTowards(Quaternion.identity, turn, pass == 0 ? maxWrist : 0f) * right.rotation;
                transform.rotation = want;
            }
        }

        void TakeWithLeftHand(float w)
        {
            Transform hand = animator.GetBoneTransform(HumanBodyBones.LeftHand), upper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Vector3 axis = transform.TransformDirection(shaft);
            Vector2 range = behind ? new Vector2(-rearHand.y, -rearHand.x) : foreHand;
            float at = Mathf.Clamp(Vector3.Dot(hand.TransformPoint(hole) - transform.position, axis), range.x, range.y);
            Quaternion rotation = Quaternion.Slerp(hand.rotation, Quaternion.FromToRotation(hand.TransformDirection(thumb), axis) * hand.rotation, w);
            Vector3 offset = rotation * Vector3.Scale(hole, hand.lossyScale), wrist = hand.position;
            float reach = ((lower.position - upper.position).magnitude + (hand.position - lower.position).magnitude) * 0.985f, best = float.MaxValue;
            for (float d = range.x; d <= range.y + 0.001f; d += 0.02f)      // the nearest place the arm reaches, or else the one it misses least
            {
                Vector3 p = transform.position + axis * d - offset;
                float cost = Mathf.Abs(d - at) + 100f * Mathf.Max(0f, (p - upper.position).magnitude - reach);
                if (cost < best) { best = cost; wrist = p; }
            }
            Reach(upper, lower, hand, Vector3.Lerp(hand.position, wrist, w));
            hand.rotation = rotation;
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

        // Turns the weapon about the right hand until none of it is in the ground; what is then left is lifted.
        void KeepOutOfGround()
        {
            Vector3 up = animator.transform.up; float gap = groundGap * animator.transform.lossyScale.y;
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 low = transform.position; float height = float.MaxValue;
                foreach (var q in outline) { Vector3 p = transform.TransformPoint(q); if (Height(p) < height) { height = Height(p); low = p; } }
                if (height >= gap) return;
                Vector3 d = low - transform.position;
                float rise = Mathf.Clamp((gap + 0.002f - Height(transform.position)) / d.magnitude, -1f, 1f);
                Vector3 flat = Vector3.ProjectOnPlane(d, up).normalized;
                if (flat == Vector3.zero) flat = animator.transform.forward;
                transform.rotation = Quaternion.FromToRotation(d, flat * Mathf.Sqrt(1f - rise * rise) + up * rise) * transform.rotation;
            }
            float lowest = Lowest;
            if (lowest < gap) transform.position += up * (gap - lowest);
        }

        float Height(Vector3 p) => Vector3.Dot(p - animator.transform.position, animator.transform.up);
    }
}
