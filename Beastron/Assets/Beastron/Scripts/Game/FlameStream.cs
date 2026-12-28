using Beastron.Units;
using UnityEngine;

namespace Beastron.Game
{
    /// <summary>The dragon's fire while it breathes: a stand-in stream from its mouth to whatever it burns, as strong as the breath.</summary>
    public class FlameStream : MonoBehaviour
    {
        const int Points = 10;
        DragonFlight dragon; System.Func<Transform> aim; LineRenderer line; Vector3 last;

        public void Init(DragonFlight owner, System.Func<Transform> target)
        {
            dragon = owner; aim = target;
            var g = new GameObject("Flame"); g.transform.SetParent(transform, false);
            line = g.AddComponent<LineRenderer>(); line.sharedMaterial = Effects.Shared; line.positionCount = Points; line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.numCapVertices = 4;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.18f), new Keyframe(0.7f, 1.3f), new Keyframe(1f, 1.9f)); line.enabled = false;
        }

        void LateUpdate()
        {
            if (line == null || dragon == null) return;
            var to = aim(); if (to != null) last = to.position;
            float strength = to != null ? Mathf.Clamp01((dragon.Breath - 0.35f) / 0.65f) : 0f;
            line.enabled = strength > 0.01f; if (!line.enabled) return;
            Vector3 from = dragon.Mouth, way = last - from; float t = Time.time;
            Vector3 side = Vector3.Cross(Vector3.up, way).normalized;
            for (int i = 0; i < Points; i++)
            {
                float k = i / (Points - 1f), wave = (Mathf.PerlinNoise(t * 9f, k * 3f) - 0.5f) * 0.9f * k;
                line.SetPosition(i, from + way * k + side * wave + Vector3.up * ((Mathf.PerlinNoise(k * 3f, t * 7f) - 0.5f) * 0.6f * k));
            }
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.5f), new GradientColorKey(new Color(0.9f, 0.2f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0.95f * strength, 0f), new GradientAlphaKey(0.8f * strength, 0.6f), new GradientAlphaKey(0f, 1f) });
            line.colorGradient = g;
        }
    }
}
