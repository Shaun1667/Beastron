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
        [Tooltip("How fast each bone stops swinging against the bone it hangs on. 0 = off. A long chain needs it (about 1.5 x the square root of the stiffness): without it every bone passes the swing on a little bigger.")]
        public float settle = 0f;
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
        [Tooltip("Radius at the root of a chain that tapers to the radius above at its end. 0 = the same thickness all along.")]
        public float rootRadius = 0f;

        /// <summary>1 = no strength left (a dead body): the chain only hangs and falls. Set by the script that knows the state.</summary>
        [System.NonSerialized] public float limp;
        /// <summary>Turns the whole chain against the body, in world space, spread over its first three bones: a tail that trails behind a body leaning forward in flight. Set every frame by the script that leans the body.</summary>
        [System.NonSerialized] public Quaternion turn = Quaternion.identity;

        struct Link { public Transform bone; public Quaternion restLocal; public Vector3 tipLocal; public float length; public Vector3 tip, vel, lastRest; public float stiff; }
        readonly List<Link> links = new List<Link>();

        void Awake()
        {
            float s = stiffness; Vector3 lastTip = Vector3.up * 0.1f;
            for (var t = transform; t != null; t = t.childCount > 0 ? t.GetChild(0) : null)
            {
                var l = new Link { bone = t, restLocal = t.localRotation, stiff = s };
                l.tipLocal = t.childCount > 0 ? t.GetChild(0).localPosition : lastTip;   // the last bone borrows its parent's length
                lastTip = l.tipLocal;
                l.tip = l.lastRest = t.TransformPoint(l.tipLocal);
                l.length = (l.tip - t.position).magnitude;
                links.Add(l); s *= falloff;
            }
        }

        // switched on again somewhere else (a unit that is used again): at rest there, not flung over from where it was
        void OnEnable()
        {
            limp = 0f; turn = Quaternion.identity;
            for (int i = 0; i < links.Count; i++)
            {
                var l = links[i]; l.bone.localRotation = l.restLocal;
                l.tip = l.lastRest = l.bone.TransformPoint(l.tipLocal); l.vel = Vector3.zero; links[i] = l;
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (dt <= 0f) return;
            float keep = Mathf.Exp(-damping * dt);
            Quaternion part = Quaternion.Slerp(Quaternion.identity, turn, 1f / Mathf.Min(3, links.Count));
            for (int i = 0; i < links.Count; i++)
            {
                var l = links[i];
                l.bone.localRotation = l.restLocal;
                if (i < 3) l.bone.rotation = part * l.bone.rotation;
                Vector3 rest = l.bone.TransformPoint(l.tipLocal);
                Vector3 v = l.vel * keep;
                if (settle > 0f) { Vector3 carried = (rest - l.lastRest) / dt; v = carried + (v - carried) * Mathf.Exp(-settle * dt); }
                l.lastRest = rest;
                Vector3 next = l.tip + v * dt + (rest - l.tip) * (l.stiff * (1f - 0.985f * limp) * dt * dt) + Vector3.down * (Mathf.Lerp(gravity, 25f, limp) * dt * dt);
                Vector3 d = next - l.bone.position;
                Vector3 restDir = (rest - l.bone.position).normalized;
                next = l.bone.position + Vector3.RotateTowards(restDir, d.normalized, Mathf.Lerp(maxAngle, 50f, limp) * Mathf.Deg2Rad, 0f) * l.length;
                if (ground != null)
                {
                    float low = Vector3.Dot(next - ground.position, ground.up) - (rootRadius > 0f ? Mathf.Lerp(rootRadius, radius, (i + 1f) / links.Count) : radius);
                    if (low < 0f) next = l.bone.position + (next - ground.up * low - l.bone.position).normalized * l.length;
                }
                l.vel = (next - l.tip) / dt; l.tip = next; links[i] = l;
                l.bone.rotation = Quaternion.FromToRotation(rest - l.bone.position, next - l.bone.position) * l.bone.rotation;
            }
        }
    }
}
