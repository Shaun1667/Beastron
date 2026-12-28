using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>
    /// For a unit that only stands in as part of something bigger (the archer on a tower): swaps its meshes for those of a low-poly copy of its model
    /// (SourceArt/Blender/scripts/rig/low_copy.py: same skeleton, same mesh names, fewer triangles). Bones are matched by name; cloth is fitted to the new mesh.
    /// </summary>
    public static class LowMesh
    {
        /// <summary>The unit must be in its bind pose.</summary>
        public static string Apply(GameObject unit, string lowFbxPath)
        {
            var imp = AssetImporter.GetAtPath(lowFbxPath) as ModelImporter;
            if (imp == null) return "low mesh: no model at " + lowFbxPath;
            if (imp.animationType != ModelImporterAnimationType.Generic || !imp.isReadable || imp.importAnimation)
            {
                imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                imp.importAnimation = false; imp.importBlendShapes = false; imp.isReadable = true;     // cloth reads the vertex colours
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
                imp.SaveAndReimport();
            }
            var low = AssetDatabase.LoadAssetAtPath<GameObject>(lowFbxPath).GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bones = unit.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            int before = 0, after = 0; var log = new System.Text.StringBuilder();
            foreach (var r in unit.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var from = low.FirstOrDefault(x => x.name == r.name);
                if (from == null) { log.Append($"\n  {r.name}: not in the low model, kept"); continue; }
                var missing = from.bones.Where(b => !bones.ContainsKey(b.name)).Select(b => b.name).ToArray();
                if (missing.Length > 0) { log.Append($"\n  {r.name}: bones {string.Join(",", missing)} missing, kept"); continue; }
                before += r.sharedMesh.triangles.Length / 3; after += from.sharedMesh.triangles.Length / 3;
                bool cloth = r.TryGetComponent<Cloth>(out var old);
                CapsuleCollider[] colliders = null; float stretch = 0f, bend = 0f, damping = 0f, frequency = 0f;
                if (cloth)      // the particles belong to the mesh: the cloth is made again on the new one
                {
                    colliders = old.capsuleColliders; stretch = old.stretchingStiffness; bend = old.bendingStiffness; damping = old.damping; frequency = old.clothSolverFrequency;
                    Object.DestroyImmediate(old);
                }
                r.sharedMesh = from.sharedMesh;
                r.bones = from.bones.Select(b => bones[b.name]).ToArray();
                if (from.rootBone != null) r.rootBone = bones[from.rootBone.name];
                r.localBounds = from.localBounds;
                if (!cloth) continue;
                var made = r.gameObject.AddComponent<Cloth>();
                log.Append("\n  " + RigSetup.FitCloth(made, r));
                made.capsuleColliders = colliders; made.stretchingStiffness = stretch; made.bendingStiffness = bend; made.damping = damping; made.clothSolverFrequency = frequency;
                made.friction = 0.3f; made.worldVelocityScale = 0.5f; made.worldAccelerationScale = 0.5f; made.useGravity = true;
            }
            return $"low mesh: {before} -> {after} triangles{log}";
        }
    }
}
