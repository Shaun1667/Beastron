using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// A hose with both ends fixed: the first bone stays where it is on the body, the last one follows another bone (the weapon arm), and the
    /// bones in between are laid along a curve of about the hose's own length that leaves both ends straight. The curve swings a little behind the
    /// movement. Sits on the first bone of the chain (Hose1, Hose2, ...); runs after the scripts that move the arms.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class HoseBetween : MonoBehaviour
    {
        [Tooltip("How fast the slack swings back, per second squared.")]
        public float stiffness = 180f;
        [Tooltip("How fast the swinging dies down, per second.")]
        public float damping = 12f;
        [Tooltip("Largest swing in metres.")]
        public float maxSwing = 0.12f;

        [SerializeField, HideInInspector] Transform end;              // the bone the far end is fixed to
        [SerializeField, HideInInspector] Transform[] bones;
        [SerializeField, HideInInspector] float[] along;              // place of each bone along the hose, 0..1
        [SerializeField, HideInInspector] float length;
        [SerializeField, HideInInspector] Vector3 startPosition, startDirection;      // in the first bone's parent
        [SerializeField, HideInInspector] Vector3 endPosition, endDirection;          // in the end bone; both directions point into the hose
        [SerializeField, HideInInspector] Quaternion startRotation, endRotation;      // first and last bone, in the parent and in the end bone
        [SerializeField, HideInInspector] Vector3 boneAxis;           // direction of the hose in each bone

        const int Samples = 32;
        readonly Vector3[] line = new Vector3[Samples + 1];
        readonly float[] walked = new float[Samples + 1];
        Vector3 middle, speed;
        bool started;

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Transform endBone)
        {
            end = endBone;
            var list = new System.Collections.Generic.List<Transform>();
            for (Transform t = transform; t != null; t = t.childCount > 0 ? t.GetChild(0) : null) list.Add(t);
            bones = list.ToArray();
            int n = bones.Length;
            along = new float[n];
            for (int i = 1; i < n; i++) along[i] = along[i - 1] + Vector3.Distance(bones[i - 1].position, bones[i].position);
            // the last bone is as long as the one before
            Vector3 last = bones[n - 1].position + (bones[n - 1].position - bones[n - 2].position);
            length = along[n - 1] + Vector3.Distance(last, bones[n - 1].position);
            for (int i = 0; i < n; i++) along[i] /= length;
            Vector3 first = (bones[1].position - bones[0].position).normalized;
            boneAxis = bones[0].InverseTransformDirection(first);
            startPosition = transform.parent.InverseTransformPoint(bones[0].position);
            startDirection = transform.parent.InverseTransformDirection(first);
            startRotation = Quaternion.Inverse(transform.parent.rotation) * bones[0].rotation;
            endPosition = end.InverseTransformPoint(last);
            endDirection = end.InverseTransformDirection((bones[n - 1].position - last).normalized);
            endRotation = Quaternion.Inverse(end.rotation) * bones[n - 1].rotation;
        }

        void LateUpdate()
        {
            if (end == null || bones == null || bones.Length < 3) return;
            Vector3 a = transform.parent.TransformPoint(startPosition), da = transform.parent.TransformDirection(startDirection);
            Vector3 b = end.TransformPoint(endPosition), db = end.TransformDirection(endDirection);
            float full = length * transform.parent.lossyScale.x;

            // handles as long as it takes for the curve to have the hose's length
            float lo = 0.05f * full, hi = 1.5f * full;
            for (int i = 0; i < 14; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Lay(a, a + da * mid, b + db * mid, b, Vector3.zero) < full) lo = mid; else hi = mid;
            }
            Vector3 p1 = a + da * lo, p2 = b + db * lo;

            // the slack lags behind the movement
            Vector3 rest = (a + 3f * p1 + 3f * p2 + b) / 8f;
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (!started || (middle - rest).sqrMagnitude > full * full) { middle = rest; speed = Vector3.zero; started = true; }
            for (int i = 0; i < 2; i++)
            {
                speed += ((rest - middle) * stiffness - speed * damping) * (dt * 0.5f);
                middle += speed * (dt * 0.5f);
            }
            Vector3 swing = Vector3.ClampMagnitude(middle - rest, maxSwing * transform.parent.lossyScale.x);
            float total = Lay(a, p1, p2, b, swing);

            // turn each bone along the curve without twisting it, then share out the twist left over at the far end
            int n = bones.Length;
            Quaternion q = transform.parent.rotation * startRotation;
            var turns = new Quaternion[n]; var heads = new Vector3[n];
            for (int i = 0; i < n; i++) heads[i] = At(along[i] * total);
            for (int i = 0; i < n; i++)
            {
                Vector3 to = (i < n - 1 ? heads[i + 1] : b) - heads[i];
                q = Quaternion.FromToRotation(q * boneAxis, to) * q;
                turns[i] = q;
            }
            Vector3 axis = q * boneAxis;
            Quaternion want = end.rotation * endRotation;
            want = Quaternion.FromToRotation(want * boneAxis, axis) * want;
            (want * Quaternion.Inverse(q)).ToAngleAxis(out float twist, out Vector3 about);
            if (twist > 180f) twist -= 360f;
            if (Vector3.Dot(about, axis) < 0f) twist = -twist;
            for (int i = 0; i < n; i++) bones[i].SetPositionAndRotation(heads[i], Quaternion.AngleAxis(twist * i / (n - 1), turns[i] * boneAxis) * turns[i]);
        }

        // Samples the curve; returns its length.
        float Lay(Vector3 a, Vector3 p1, Vector3 p2, Vector3 b, Vector3 swing)
        {
            line[0] = a; walked[0] = 0f;
            for (int i = 1; i <= Samples; i++)
            {
                float t = i / (float)Samples, s = 1f - t;
                line[i] = s * s * s * a + 3f * s * s * t * p1 + 3f * s * t * t * p2 + t * t * t * b + swing * (16f * s * s * t * t);
                walked[i] = walked[i - 1] + Vector3.Distance(line[i - 1], line[i]);
            }
            return walked[Samples];
        }

        Vector3 At(float d)
        {
            int i = 1;
            while (i < Samples && walked[i] < d) i++;
            return Vector3.Lerp(line[i - 1], line[i], Mathf.InverseLerp(walked[i - 1], walked[i], d));
        }
    }
}
