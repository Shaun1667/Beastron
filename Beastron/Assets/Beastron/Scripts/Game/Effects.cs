using UnityEngine;

namespace Beastron.Game
{
    /// <summary>Stand-in effects for the prototype: a line for a shot, a ring for a blast. They remove themselves.</summary>
    public class Effects : MonoBehaviour
    {
        static Material material;
        public static Material Shared => material != null ? material : material = new Material(Shader.Find("Sprites/Default"));

        LineRenderer line; float life, total, grow; Color color;

        public static void Tracer(Vector3 from, Vector3 to, Color color, float width = 0.08f, float seconds = 0.1f)
        {
            var e = Make(color, seconds, width); e.line.positionCount = 2; e.line.SetPosition(0, from); e.line.SetPosition(1, to);
        }

        public static void Ring(Vector3 at, float radius, Color color, float seconds = 0.45f)
        {
            var e = Make(color, seconds, 0.25f); e.grow = radius; e.transform.position = at + Vector3.up * 0.15f; e.line.loop = true; e.line.positionCount = 40; e.line.useWorldSpace = false; e.Shape(0.2f);
        }

        static Effects Make(Color color, float seconds, float width)
        {
            var e = new GameObject("Effect").AddComponent<Effects>(); e.line = e.gameObject.AddComponent<LineRenderer>();
            e.line.sharedMaterial = Shared; e.line.startWidth = e.line.endWidth = width; e.line.startColor = e.line.endColor = color;
            e.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; e.color = color; e.life = e.total = seconds; return e;
        }

        void Shape(float radius) { for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20f; line.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius); } }

        void Update()
        {
            life -= Time.deltaTime; if (life <= 0f) { Destroy(gameObject); return; }
            float k = 1f - life / total; var c = color; c.a = 1f - k * k; line.startColor = line.endColor = c;
            if (grow > 0f) Shape(Mathf.Lerp(0.2f, grow, Mathf.Sqrt(k)));
        }
    }
}
