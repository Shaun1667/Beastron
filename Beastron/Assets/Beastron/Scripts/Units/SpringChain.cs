using System.Collections.Generic;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Makes a chain of bones (a tail, ears, a hanging strap) lag behind and swing back, without physics bodies.
    /// Put it on the first bone of the chain; every bone follows its first child.
    /// </summary>
    public class SpringChain : MonoBehaviour
    {
        [Tooltip("Pull back to the rest direction, in 1/s^2 (higher = stiffer; 250 swings about 2.5 times a second).")]
        public float stiffness = 250f;
        [Tooltip("How fast the swing dies out.")]
        public float damping = 10f;
        [Tooltip("Downward pull in m/s^2.")]
        public float gravity = 2f;
        [Tooltip("Each bone further down the chain is this much softer.")]
        [Range(0.3f, 1f)] public float falloff = 0.85f;
        [Tooltip("Largest bend of one bone away from its rest direction, in degrees.")]
        [Range(0f, 90f)] public float maxAngle = 28f;

        [Tooltip("Optional: the unit; the chain is then kept above the ground it stands on, so that a tail does not sink in when the unit falls.")]
        public Transform ground;
        [Tooltip("Thickness (radius) of the chain above that ground, in metres.")]
        public float radius = 0.04f;

        struct Link { public Transform bone; public Quaternion restLocal; public Vector3 tipLocal; public float length; public Vector3 tip, vel; public float stiff; }
        readonly List<Link> links = new List<Link>();

        void Awake()
        {
            float s = stiffness; Vector3 lastTip = Vector3.up * 0.1f;
            for (var t = transform; t != null; t = t.childCount > 0 ? t.GetChild(0) : null)
            {
                var l = new Link { bone = t, restLocal = t.localRotation, stiff = s };
                l.tipLocal = t.childCount > 0 ? t.GetChild(0).localPosition : lastTip;   // the last bone borrows its parent's length
                lastTip = l.tipLocal;
                l.tip = t.TransformPoint(l.tipLocal);
                l.length = (l.tip - t.position).magnitude;
                links.Add(l); s *= falloff;
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (dt <= 0f) return;
            float keep = Mathf.Exp(-damping * dt);
            for (int i = 0; i < links.Count; i++)
            {
                var l = links[i];
                l.bone.localRotation = l.restLocal;
                Vector3 rest = l.bone.TransformPoint(l.tipLocal);
                Vector3 next = l.tip + l.vel * (keep * dt) + (rest - l.tip) * (l.stiff * dt * dt) + Vector3.down * (gravity * dt * dt);
                Vector3 d = next - l.bone.position;
                Vector3 restDir = (rest - l.bone.position).normalized;
                next = l.bone.position + Vector3.RotateTowards(restDir, d.normalized, maxAngle * Mathf.Deg2Rad, 0f) * l.length;
                if (ground != null)
                {
                    float low = Vector3.Dot(next - ground.position, ground.up) - radius;
                    if (low < 0f) next = l.bone.position + (next - ground.up * low - l.bone.position).normalized * l.length;
                }
                l.vel = (next - l.tip) / dt; l.tip = next; links[i] = l;
                l.bone.rotation = Quaternion.FromToRotation(rest - l.bone.position, next - l.bone.position) * l.bone.rotation;
            }
        }
    }
}
