using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>Gives a humanoid prefab that was built before GroundFit existed what RigSetup gives new ones: the fallen body lies on the ground instead of in it,
    /// and its tail stays above the ground. The prefab is changed in place; the model is not imported again.</summary>
    public static class GroundFitSetup
    {
        // bones of weapons that keep themselves out of the ground
        static readonly string[] Own = { "Shield", "Bow", "Staff", "Railgun", "Hammer", "Flail1" };

        public static string Apply(string prefabPath, bool wrists = false)
        {
            var go = PrefabUtility.LoadPrefabContents(prefabPath);
            var log = new System.Text.StringBuilder(System.IO.Path.GetFileNameWithoutExtension(prefabPath) + ":");
            try
            {
                var animator = go.GetComponent<Animator>();
                if (animator == null || !animator.isHuman) return log + " no humanoid animator";
                var weapons = go.GetComponentsInChildren<Transform>().Where(t => Own.Contains(t.name) && t.GetComponent<SkinnedMeshRenderer>() == null).ToList();
                // a long tail would hold the fallen body up: it is left out and lies on the ground by itself
                foreach (var tail in go.GetComponentsInChildren<Beastron.Units.SpringChain>().Where(c => c.name == "Tail1"))
                {
                    var (root, end) = Thickness(go, tail.transform);
                    tail.ground = go.transform; tail.radius = end; tail.rootRadius = root;
                    weapons.Add(tail.transform);
                    log.Append($" tail radius {root:F3}..{end:F3}");
                }
                var fit = go.GetComponent<Beastron.Units.GroundFit>();
                if (fit == null) fit = go.AddComponent<Beastron.Units.GroundFit>();
                fit.CaptureRest(animator, weapons); fit.wrists = wrists;
                log.Append($" ground fit, left out: {string.Join(",", weapons.Select(w => w.name))}");
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(go); }
            return log.ToString();
        }

        // How thick the tail is at its first and at its last bone: the furthest a vertex of that bone lies from the bone's line.
        static (float root, float end) Thickness(GameObject go, Transform first)
        {
            var chain = new List<Transform>();
            for (var t = first; t != null; t = t.childCount > 0 ? t.GetChild(0) : null) chain.Add(t);
            var far = new float[chain.Count];
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var weights = r.sharedMesh.boneWeights; var verts = r.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    int k = chain.IndexOf(r.bones[weights[i].boneIndex0]);
                    if (k < 0) continue;
                    Vector3 a = chain[k].position, b = k + 1 < chain.Count ? chain[k + 1].position : a + (a - chain[k - 1].position);
                    Vector3 p = r.transform.TransformPoint(verts[i]), axis = (b - a).normalized;
                    float along = Vector3.Dot(p - a, axis);
                    if (along < 0f || along > (b - a).magnitude) continue;      // the rounded ends reach past the bone
                    far[k] = Mathf.Max(far[k], Vector3.ProjectOnPlane(p - a, axis).magnitude);
                }
            }
            return (far[0], far[far.Length - 1]);
        }
    }
}
