using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Keeps a bow out of the ground when the hand that holds it comes low (crouching, falling over): the bow turns around the grip
    /// until its lower end rests on the ground. In animator states with the tag <see cref="DrawTag"/> the string follows the other hand
    /// once that hand has reached it, and the bow turns to point along the arrow; leaving such a state lets the string go.
    /// Sits on the bow's own bone, a child of the hand; the middle of the string has a bone "BowString" below it.
    /// With an arrow (<see cref="SetArrow"/>) one lies on the drawn string.
    /// </summary>
    public class HeldBow : MonoBehaviour
    {
        [Tooltip("The bow is kept this far above the unit's feet.")]
        public float groundGap = 0.02f;
        [Tooltip("The drawing hand takes the string when it comes this close to the line of the arrow.")]
        public float catchDistance = 0.12f;
        [Tooltip("Longest draw, from the string at rest.")]
        public float maxDraw = 0.55f;

        [Tooltip("Lean of the upright bow while aiming, in degrees.")]
        public float cant = 12f;
        [Tooltip("Seconds to raise the bow upright and to lower it again.")]
        public float aimBlend = 0.2f;
        [Tooltip("Part of the release state in which the bow is still held up.")]
        [Range(0f, 1f)] public float releaseHold = 0.5f;

        /// <summary>Tag of the animator state in which the arrow is let go.</summary>
        public const string ReleaseTag = "BowRelease";
        /// <summary>Tag of the animator states in which the string is drawn.</summary>
        public const string DrawTag = "BowDraw";
        /// <summary>How far the string is drawn right now, in metres.</summary>
        public float Draw { get; private set; }

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 restPosition;       // in the hand
        [SerializeField, HideInInspector] Quaternion restRotation;    // in the hand
        [SerializeField, HideInInspector] Vector3[] ends;             // the two ends, in the bow's own space
        [SerializeField, HideInInspector] Transform bowString;
        [SerializeField, HideInInspector] Vector3 stringRest;         // in the bow
        [SerializeField, HideInInspector] Transform drawHand;
        [SerializeField, HideInInspector] Vector3 fingers;            // in the drawing hand
        [SerializeField, HideInInspector] Transform arrow;            // a child of the bow: 1 long, from the nock at its origin to the tip at +z
        [SerializeField, HideInInspector] float arrowLength;          // in the bow
        [SerializeField, HideInInspector] Vector3 arrowRest;          // where the shaft passes the bow, just above the grip; in the bow

        bool caught;
        float arrowShown;
        float letGo = -1f, letGoDraw;       // time since the string was let go, and how far it was drawn
        float aim;
        Vector3 aimLine;                    // from the grip to the drawing hand, in the unit

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            Vector3 first = Vector3.zero, second = Vector3.zero;
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r.bones.Length == 0 || System.Array.IndexOf(r.bones, transform) < 0) continue;
                int bone = System.Array.IndexOf(r.bones, transform);
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < verts.Length; i++)
                    {
                        if (weights[i].boneIndex0 != bone || weights[i].weight0 < 0.9f) continue;
                        Vector3 p = transform.InverseTransformPoint(r.transform.TransformPoint(verts[i]));
                        if (pass == 0) { if (p.sqrMagnitude > first.sqrMagnitude) first = p; }
                        else if (Vector3.Dot(p, first) < Vector3.Dot(second, first)) second = p;
                    }
            }
            // with the arms spread the thumb, and so the upper end of the bow, points to the front
            ends = Vector3.Dot(transform.TransformDirection(first - second), owner.transform.forward) > 0f ? new[] { first, second } : new[] { second, first };

            bowString = transform.Find("BowString");
            if (bowString == null) return;
            stringRest = bowString.localPosition;
            bool left = transform.IsChildOf(owner.GetBoneTransform(HumanBodyBones.LeftHand));
            drawHand = owner.GetBoneTransform(left ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Vector3 arm = drawHand.position - owner.GetBoneTransform(left ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm).position;
            fingers = drawHand.InverseTransformPoint(drawHand.position + arm * 0.28f);
        }

        /// <summary>Call after CaptureRest. The arrow sits on the string from the moment the drawing hand takes it, and is gone when the string is let go.</summary>
        public void SetArrow(Transform shaft)
        {
            arrow = shaft; arrowLength = (stringRest.magnitude + maxDraw + 0.04f) / 0.9f;      // at full draw the whole head, a tenth of the arrow, is past the bow
            arrowRest = (ends[0] - ends[1]).normalized * 0.065f;
            arrow.localPosition = stringRest; arrow.localRotation = Quaternion.LookRotation(arrowRest - stringRest, ends[0] - ends[1]); arrow.localScale = Vector3.zero;
        }

        void PullString()
        {
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool drawing = state.IsTag(DrawTag);
            Vector3 hand = drawHand.TransformPoint(fingers), axis = stringRest.normalized;
            if (drawing && !caught)
            {
                Vector3 p = transform.InverseTransformPoint(hand);
                float along = Vector3.Dot(p, axis);
                caught = along > 0f && (p - axis * along).magnitude < catchDistance && along < stringRest.magnitude + maxDraw * 0.5f;
            }
            if (!drawing && caught) { caught = false; letGo = 0f; letGoDraw = Draw; }

            // from catching the string until the bow is lowered after the shot
            bool aiming = caught || (state.IsTag(ReleaseTag) && state.normalizedTime < releaseHold);
            aim = Mathf.MoveTowards(aim, aiming ? 1f : 0f, Time.deltaTime / aimBlend);
            Transform unit = animator.transform;
            if (caught) aimLine = unit.InverseTransformDirection(hand - transform.position).normalized;
            if (aim > 0f && aimLine != Vector3.zero) StandUp(unit.TransformDirection(aimLine), unit, Mathf.SmoothStep(0f, 1f, aim));

            Vector3 target = stringRest;
            if (caught)
            {
                target = transform.InverseTransformPoint(hand);
                if (Vector3.Dot(target, axis) < stringRest.magnitude) target = stringRest;     // not behind the string yet
                Vector3 pull = Vector3.ClampMagnitude(target - stringRest, maxDraw);
                target = stringRest + pull; Draw = pull.magnitude;
            }
            else
            {
                Draw = 0f;
                if (letGo >= 0f)        // the string snaps back and trembles for a moment
                {
                    letGo += Time.deltaTime;
                    target += axis * (letGoDraw * 0.12f * Mathf.Exp(-letGo * 14f) * Mathf.Cos(letGo * 110f));
                    if (letGo > 0.5f) letGo = -1f;
                }
            }
            bowString.localPosition = target;

            if (arrow == null) return;
            arrowShown = caught ? Mathf.MoveTowards(arrowShown, 1f, Time.deltaTime / 0.1f) : 0f;
            if (caught)
            {
                arrow.localPosition = target;
                arrow.localRotation = Quaternion.LookRotation(arrowRest - target, ends[0] - ends[1]);     // over the hand that holds the bow
            }
            arrow.localScale = Vector3.one * (arrowLength * arrowShown);
        }

        // Turns the bow so that the string faces the given way and the bow stands nearly upright; forearm and wrist share the roll.
        void StandUp(Vector3 line, Transform unit, float w)
        {
            Transform wrist = transform.parent, forearm = wrist.parent;
            Vector3 up = Quaternion.AngleAxis(cant, line) * Vector3.ProjectOnPlane(unit.up, line).normalized;
            Vector3 axis = (wrist.position - forearm.position).normalized;
            Vector3 across = transform.TransformDirection(ends[0] - ends[1]);
            float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(across, axis), Vector3.ProjectOnPlane(up, axis), axis) * w;
            forearm.rotation = Quaternion.AngleAxis(roll * 0.5f, axis) * forearm.rotation;
            wrist.rotation = Quaternion.AngleAxis(roll * 0.5f, axis) * wrist.rotation;
            Quaternion inBow = Quaternion.LookRotation(stringRest, ends[0] - ends[1]);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(line, up) * Quaternion.Inverse(inBow), w);
        }

        void LateUpdate()
        {
            if (animator == null) return;
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            if (bowString != null) PullString();
            Transform unit = animator.transform;
            float gap = groundGap * unit.lossyScale.y;
            float grip = Height(unit, transform.position);
            if (grip < gap) { transform.position += unit.up * (gap - grip); grip = gap; }
            for (int pass = 0; pass < 2; pass++)
                foreach (var e in ends)
                {
                    Vector3 end = transform.TransformPoint(e), d = end - transform.position;
                    if (Height(unit, end) >= gap) continue;
                    float length = d.magnitude, rise = Mathf.Clamp((gap - grip) / length, -1f, 1f);
                    Vector3 flat = Vector3.ProjectOnPlane(d, unit.up).normalized;
                    if (flat == Vector3.zero) flat = unit.forward;
                    transform.rotation = Quaternion.FromToRotation(d, flat * Mathf.Sqrt(1f - rise * rise) + unit.up * rise) * transform.rotation;
                }
            float lowest = Mathf.Min(Height(unit, transform.TransformPoint(ends[0])), Height(unit, transform.TransformPoint(ends[1])));
            if (lowest < gap) transform.position += unit.up * (gap - lowest);
        }

        static float Height(Transform unit, Vector3 p) => Vector3.Dot(p - unit.position, unit.up);
    }
}
