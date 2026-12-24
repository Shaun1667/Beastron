using System.Collections.Generic;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Lets the spiked ball of a flail hang and swing on its chain: points of fixed distance under gravity, the ball far heavier than the links,
    /// kept out of the ground and out of the body of the one who holds it. Sits on the first bone of the chain; every bone is one link, the last one is the ball.
    /// Runs after everything that moves the arm.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class FlailSwing : MonoBehaviour
    {
        public float gravity = 9.81f;
        [Tooltip("How fast a swing dies out, per second.")]
        public float damping = 1.2f;
        [Tooltip("Weight of a link compared with the ball.")]
        [Range(0.01f, 1f)] public float linkWeight = 0.05f;
        [Tooltip("Thickness (radius) of ball and links, in metres.")]
        public float ballRadius = 0.18f, linkRadius = 0.03f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Vector3 ballLocal;        // middle of the ball, in the last bone

        readonly List<Transform> bones = new List<Transform>();
        Quaternion[] rest; Vector3[] tip, now, was; float[] length;     // now[0] = where the chain hangs, now[last] = middle of the ball
        Transform[] from, to; static readonly float[] Radius = { 0.32f, 0.19f, 0.19f, 0.15f, 0.15f, 0.2f, 0.1f };
        Vector3 anchor;

        /// <summary>Middle of the ball in the world.</summary>
        public Vector3 Ball => now[now.Length - 1];
        /// <summary>Distance from the handle to the middle of the ball, 1 = chain fully stretched.</summary>
        public float Taut { get { float all = 0f; foreach (float l in length) all += l; return (Ball - now[0]).magnitude / all; } }

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Animator owner)
        {
            animator = owner;
            Transform last = transform; while (last.childCount > 0) last = last.GetChild(0);
            Bounds b = default; bool any = false;
            foreach (var r in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int k = System.Array.IndexOf(r.bones, last); if (k < 0) continue;
                var w = r.sharedMesh.boneWeights; var v = r.sharedMesh.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    if (w[i].boneIndex0 != k || w[i].weight0 < 0.9f) continue;
                    Vector3 p = last.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                    if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            ballLocal = b.center;
        }

        void Awake()
        {
            for (var t = transform; t != null; t = t.childCount > 0 ? t.GetChild(0) : null) bones.Add(t);
            int n = bones.Count;
            rest = new Quaternion[n]; tip = new Vector3[n]; length = new float[n]; now = new Vector3[n + 1]; was = new Vector3[n + 1];
            for (int i = 0; i < n; i++)
            {
                rest[i] = bones[i].localRotation;
                tip[i] = i + 1 < n ? bones[i + 1].localPosition : ballLocal;
                length[i] = (bones[i].TransformPoint(tip[i]) - bones[i].position).magnitude;
            }
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            from = new[] { B(HumanBodyBones.Hips), B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.RightLowerLeg), B(HumanBodyBones.Head), B(HumanBodyBones.RightLowerArm) };
            to = new[] { B(HumanBodyBones.UpperChest), B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.RightLowerLeg), B(HumanBodyBones.LeftFoot), B(HumanBodyBones.RightFoot), B(HumanBodyBones.Head), B(HumanBodyBones.RightHand) };
            Hang();
        }

        // Straight down from the handle, at rest.
        void Hang()
        {
            anchor = now[0] = was[0] = transform.position;
            for (int i = 0; i < length.Length; i++) now[i + 1] = was[i + 1] = now[i] + Vector3.down * length[i];
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 15f);
            if (dt <= 0f) return;
            Vector3 hand = transform.position;
            if ((hand - anchor).sqrMagnitude > 4f) Hang();      // moved elsewhere at once
            int steps = Mathf.CeilToInt(dt * 240f), last = now.Length - 1; float h = dt / steps, keep = Mathf.Exp(-damping * h);
            for (int s = 1; s <= steps; s++)
            {
                now[0] = Vector3.Lerp(anchor, hand, (float)s / steps);
                for (int i = 1; i <= last; i++)
                {
                    Vector3 p = now[i];
                    now[i] = p + (p - was[i]) * keep + Vector3.down * (gravity * h * h); was[i] = p;
                }
                for (int pass = 0; pass < 12; pass++)
                {
                    for (int i = 0; i < last; i++)
                    {
                        Vector3 d = now[i + 1] - now[i]; float m = d.magnitude; if (m < 1e-5f) continue;
                        float a = i == 0 ? 0f : 1f, b = i + 1 == last ? linkWeight : 1f;
                        d *= (m - length[i]) / (m * (a + b)); now[i] += d * a; now[i + 1] -= d * b;
                    }
                    for (int i = 1; i <= last; i++) now[i] = Outside(now[i], i == last ? ballRadius : linkRadius, i == last);
                }
                // no link gets longer, however hard the ball pulls
                float reach = 0f;
                for (int i = 1; i <= last; i++) { reach += length[i - 1]; now[i] = now[0] + Vector3.ClampMagnitude(now[i] - now[0], reach); }
            }
            anchor = hand;
            for (int i = 0; i < bones.Count; i++)
            {
                bones[i].localRotation = rest[i];
                Vector3 p = bones[i].position;
                bones[i].rotation = Quaternion.FromToRotation(bones[i].TransformPoint(tip[i]) - p, now[i + 1] - p) * bones[i].rotation;
            }
        }

        // Links near the handle may touch the arm that holds it, the ball may not.
        Vector3 Outside(Vector3 p, float radius, bool ball)
        {
            float scale = animator.transform.lossyScale.y;
            for (int k = 0; k < (ball ? from.Length : from.Length - 1); k++)
            {
                Vector3 a = from[k].position, d = to[k].position - a;
                Vector3 q = a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 1e-6f)), o = p - q;
                float clear = Radius[k] * scale + radius, m = o.magnitude;
                if (m < clear && m > 1e-4f) p = q + o * (clear / m);
            }
            Vector3 up = animator.transform.up; float low = Vector3.Dot(p - animator.transform.position, up) - radius;
            return low < 0f ? p - up * low : p;
        }
    }
}
