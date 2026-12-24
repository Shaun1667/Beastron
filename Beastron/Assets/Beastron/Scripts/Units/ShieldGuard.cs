using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Keeps a tower shield standing in front of the unit whatever the hand does: it stays upright and faces forward, and only leans
    /// as far with the hand as the current animator state allows. Sits on the shield's own bone, a child of the hand that grips it.
    /// States tagged <see cref="UprightWeapon.StateTag"/> hold it steady, in <see cref="LooseTag"/> (death) the hand
    /// lets go: the shield drops to the ground where it stands and tips over forwards.
    /// </summary>
    public class ShieldGuard : MonoBehaviour
    {
        public const string LooseTag = "Loose";

        [Tooltip("Degrees the shield may lean with the hand while idling and moving.")]
        [Range(0f, 90f)] public float steadyFreedom = 8f;
        [Tooltip("Degrees the shield may lean with the hand in attacks and hit reactions.")]
        [Range(0f, 90f)] public float actionFreedom = 30f;
        [Tooltip("How far the wrist may turn so that the fist stays closed around the handle.")]
        [Range(0f, 90f)] public float maxWrist = 45f;
        [Tooltip("Seconds to change between steady, action and loose.")]
        public float blendTime = 0.25f;
        [Tooltip("The lowest corner is kept this far above the unit's feet.")]
        public float groundGap = 0.03f;
        [System.Serializable] public struct Ball { public Transform bone; public Vector3 center; public float radius; }
        [Tooltip("The unit's own body as balls, each around a point in the space of a bone: the arm holds the shield in front of them. Empty = not looked after.")]
        public Ball[] body = new Ball[0];

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 restPosition;       // in the hand
        [SerializeField, HideInInspector] Quaternion restRotation;    // in the hand
        [SerializeField, HideInInspector] Quaternion standRotation;   // relative to the unit, upright and facing forward
        [SerializeField, HideInInspector] Vector3 up;                 // the shield's upward direction in its own space
        [SerializeField, HideInInspector] Bounds box;                 // the shield's extent in its own space

        [Tooltip("Seconds the released shield takes to tip over.")]
        public float fallTime = 0.9f;
        [Tooltip("How far the released shield is thrown forwards, so that the legs of the falling unit do not end up in it.")]
        public float throwDistance = 0.75f;

        float freedom, loose, sinceDrop, ahead;
        bool dropped;
        Vector3 dropPoint;                // the lower edge when released, relative to the unit
        Quaternion dropRotation;

        /// <summary>
        /// Call in the T-pose with the shield held as in use: facing along the forearm, its top towards the thumb (forward).
        /// </summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            Transform unit = owner.transform, hand = transform.parent;
            Vector3 front = unit.InverseTransformDirection(hand.position - hand.parent.position); front.y = 0f;
            Quaternion rest = Quaternion.Inverse(unit.rotation) * transform.rotation;
            standRotation = Quaternion.Inverse(Quaternion.LookRotation(front, Vector3.forward)) * rest;
            up = Quaternion.Inverse(standRotation) * Vector3.up;
            bool any = false;
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (System.Array.IndexOf(r.bones, transform) < 0 || r.sharedMesh.boneWeights.Length == 0) continue;
                int bone = System.Array.IndexOf(r.bones, transform);
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (weights[i].boneIndex0 != bone || weights[i].weight0 < 0.5f) continue;
                    Vector3 p = transform.InverseTransformPoint(r.transform.TransformPoint(verts[i]));
                    if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; }
                }
            }
        }

        void OnEnable() { freedom = steadyFreedom; loose = 0f; ahead = 0f; dropped = false; }

        void LateUpdate()
        {
            if (animator == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            float step = Time.deltaTime / Mathf.Max(0.01f, blendTime);
            freedom = Mathf.MoveTowards(freedom, state.IsTag(UprightWeapon.StateTag) ? steadyFreedom : actionFreedom, step * 45f);
            loose = Mathf.MoveTowards(loose, state.IsTag(LooseTag) ? 1f : 0f, step);

            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            Transform unit = animator.transform, hand = transform.parent;
            Quaternion held = transform.rotation, stand = unit.rotation * standRotation;
            // a hand turned far away from the guard has no sensible lean to pass on, so its influence fades out
            float lean = freedom * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(90f, 150f, Quaternion.Angle(stand, held))));
            Quaternion target = Quaternion.RotateTowards(stand, held, lean);
            bool falling = state.IsTag(LooseTag);
            if (!falling && loose <= 0f) dropped = false;

            Quaternion wrist = Quaternion.FromToRotation(held * up, target * up);
            hand.rotation = Quaternion.RotateTowards(Quaternion.identity, wrist, maxWrist * (1f - loose)) * hand.rotation;
            transform.rotation = target;
            if (body.Length > 0)
            {
                ahead = Mathf.MoveTowards(ahead, falling ? 0f : Buried(unit), 4f * unit.lossyScale.x * Time.deltaTime);
                if (ahead > 0.001f && !falling)
                {
                    Reach(hand.parent.parent, hand.parent, hand, hand.position + target * Quaternion.Inverse(standRotation) * Vector3.forward * ahead);
                    transform.rotation = target;
                }
            }

            if (falling && !dropped)
            {
                dropped = true; sinceDrop = 0f;
                dropPoint = unit.InverseTransformPoint(transform.TransformPoint(Foot));
                dropRotation = Quaternion.Inverse(unit.rotation) * transform.rotation;
            }
            if (dropped) Fall(unit, falling);

            float lowest = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                lowest = Mathf.Min(lowest, Vector3.Dot(transform.TransformPoint(c) - unit.position, unit.up));
            }
            float below = groundGap * unit.lossyScale.y - lowest;
            if (below > 0f) transform.position += unit.up * below;
        }

        // How far the shield, taken as a disc, has to move the way it faces to be in front of the body.
        float Buried(Transform unit)
        {
            float scale = unit.lossyScale.x, most = 0f, disc = Mathf.Min(box.extents.magnitude, Vector3.Scale(box.extents, up).magnitude) * transform.lossyScale.x;
            Vector3 n = transform.rotation * Quaternion.Inverse(standRotation) * Vector3.forward;
            foreach (var ball in body)
            {
                Vector3 d = transform.TransformPoint(box.center) - ball.bone.TransformPoint(ball.center);
                float r = ball.radius * scale, along = Vector3.Dot(d, n), side = Mathf.Max(0f, (d - n * along).magnitude - disc);
                if (side < r) most = Mathf.Max(most, Mathf.Sqrt(r * r - side * side) - along);
            }
            return Mathf.Min(most, 0.4f * scale);
        }

        // Bends the elbow and turns the upper arm so that the hand gets to a point; the hand keeps its rotation.
        static void Reach(Transform upper, Transform lower, Transform hand, Vector3 target)
        {
            Quaternion keep = hand.rotation;
            Vector3 u = upper.position - lower.position, v = hand.position - lower.position;
            float a = u.magnitude, b = v.magnitude, d = Mathf.Clamp((target - upper.position).magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.995f);
            float bend = Mathf.Acos(Mathf.Clamp((a * a + b * b - d * d) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(bend - Vector3.Angle(u, v), Vector3.Cross(u, v).normalized) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(hand.position - upper.position, target - upper.position) * upper.rotation;
            hand.rotation = keep;
        }

        // The middle of the lower edge, in the shield's own space.
        Vector3 Foot => box.center - Vector3.Scale(box.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z))).magnitude * up;

        void Fall(Transform unit, bool falling)
        {
            if (falling) sinceDrop += Time.deltaTime;
            float tip = Mathf.Clamp01(sinceDrop / fallTime); tip *= tip;
            Quaternion straight = Quaternion.Slerp(dropRotation, standRotation, sinceDrop / (fallTime * 0.4f));
            Quaternion pose = unit.rotation * Quaternion.Euler(90f * tip, 0f, 0f) * straight;
            Vector3 foot = dropPoint; foot.y = Mathf.Max(0f, foot.y - 4.9f * sinceDrop * sinceDrop);
            float slide = 1f - Mathf.Clamp01(sinceDrop / fallTime);        // fast at first, then grinding to a halt
            foot.z += throwDistance * (1f - slide * slide);
            float w = falling ? 1f : Mathf.SmoothStep(0f, 1f, loose);      // back into the hand when the unit gets up again
            Vector3 grip = transform.position; Quaternion held = transform.rotation;
            transform.rotation = pose;
            transform.position += unit.TransformPoint(foot) - transform.TransformPoint(Foot);
            transform.SetPositionAndRotation(Vector3.Lerp(grip, transform.position, w), Quaternion.Slerp(held, transform.rotation, w));
        }
    }
}
