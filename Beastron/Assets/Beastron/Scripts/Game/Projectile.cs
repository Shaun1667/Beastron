using UnityEngine;

namespace Beastron.Game
{
    /// <summary>
    /// A shot on its way: it follows its target and reports when it is there; whoever fired it deals the damage then. Should the target fall first, it flies on to
    /// where the target was. Arrows and shells travel in a low arc. The shapes are stand-ins, but for the arrow of the bow units.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        static Mesh ball, box; static MaterialPropertyBlock block;

        Shot kind; Entity target; Vector3 at, to; float speed, arc, total, flown, age; Color color; System.Action<Entity, Vector3> landed; LineRenderer streak; bool done;

        public static void Launch(CardData card, Vector3 from, Entity target, Color color, System.Action<Entity, Vector3> landed)
        {
            var p = new GameObject("Shot " + card.shot).AddComponent<Projectile>();
            p.kind = card.shot; p.at = from; p.target = target; p.to = target.Aim.position; p.speed = Mathf.Max(1f, card.shotSpeed); p.color = color; p.landed = landed;
            p.total = Mathf.Max(0.01f, Vector3.Distance(from, p.to)); p.arc = p.total * (p.kind == Shot.Arrow ? 0.05f : p.kind == Shot.Shell ? 0.09f : 0f);
            p.transform.SetPositionAndRotation(from, Quaternion.LookRotation(p.to - from + Vector3.forward * 1e-4f));
            p.Build(card);
        }

        void Build(CardData card)
        {
            if (ball == null) { ball = Resources.GetBuiltinResource<Mesh>("Sphere.fbx"); box = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); block = new MaterialPropertyBlock(); }
            Color bright = Color.Lerp(color, Color.white, 0.55f);
            switch (kind)
            {
                case Shot.Bullet:
                    streak = gameObject.AddComponent<LineRenderer>(); streak.sharedMaterial = Effects.Shared; streak.positionCount = 2; streak.startWidth = 0.09f; streak.endWidth = 0.02f;
                    streak.startColor = bright; streak.endColor = new Color(color.r, color.g, color.b, 0f); streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    streak.SetPosition(0, at); streak.SetPosition(1, at);
                    break;
                case Shot.Arrow:
                    if (card.shotMesh != null && card.shotMaterial != null) Body(card.shotMesh, card.shotMaterial, Vector3.zero, Vector3.one * 1.1f, Color.white, false);      // the mesh is 1 long, from the nock to the tip
                    else Body(box, Effects.Shared, Vector3.forward * 0.5f, new Vector3(0.035f, 0.035f, 1f), new Color(0.75f, 0.6f, 0.4f), true);
                    Trail(0.05f, 0.12f, new Color(1f, 1f, 1f, 0.45f));
                    break;
                case Shot.Shell:
                    Body(ball, Effects.Shared, Vector3.zero, Vector3.one * 0.26f, new Color(0.16f, 0.15f, 0.14f), true); Trail(0.16f, 0.22f, new Color(1f, 0.6f, 0.2f, 0.8f));
                    break;
                default:
                    Body(ball, Effects.Shared, Vector3.zero, Vector3.one * 0.34f, bright, true); Trail(0.24f, 0.25f, color);
                    break;
            }
        }

        void Body(Mesh mesh, Material material, Vector3 at, Vector3 size, Color tint, bool tinted)
        {
            var g = new GameObject("Body"); g.transform.SetParent(transform, false); g.transform.localPosition = at; g.transform.localScale = size;
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (tinted) { block.SetColor("_Color", tint); r.SetPropertyBlock(block); }
        }

        void Trail(float width, float seconds, Color tint)
        {
            var t = gameObject.AddComponent<TrailRenderer>(); t.sharedMaterial = Effects.Shared; t.time = seconds; t.startWidth = width; t.endWidth = 0f; t.minVertexDistance = 0.05f;
            t.startColor = tint; t.endColor = new Color(tint.r, tint.g, tint.b, 0f); t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Update()
        {
            float dt = Time.deltaTime; age += dt;
            if (done) return;
            if (target != null && target.Alive) to = target.Aim.position;
            Vector3 d = to - at; float step = speed * dt, far = d.magnitude;
            if (far <= step || age > 6f) { Arrive(); return; }
            at += d / far * step; flown += step;
            float k = Mathf.Clamp01(1f - (far - step) / total); Vector3 shown = at + Vector3.up * (arc * 4f * k * (1f - k)), way = shown - transform.position;
            if (way.sqrMagnitude > 1e-8f) transform.rotation = Quaternion.LookRotation(way);
            transform.position = shown;
            if (streak != null) { streak.SetPosition(0, shown); streak.SetPosition(1, shown - transform.forward * Mathf.Min(1.4f, flown)); }
        }

        void Arrive()
        {
            done = true; transform.position = to;
            if (kind == Shot.Shell) Effects.Ring(to, 0.8f, new Color(1f, 0.6f, 0.2f), 0.25f);
            else if (kind == Shot.Bolt) Effects.Ring(to, 0.55f, color, 0.2f);
            landed?.Invoke(target != null && target.Alive ? target : null, to);
            // the trail fades out behind it
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            if (streak != null) streak.enabled = false;
            Destroy(gameObject, 0.3f);
        }
    }
}
