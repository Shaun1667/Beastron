using UnityEditor;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>Gives a humanoid unit's prefab its <see cref="Beastron.Units.WreckRebuild"/>: each shoulder with its arm turns into one small bot when the unit
    /// lies dead; the first bot also takes the head. The bots are built by SourceArt/Blender/scripts/rig/scrap_bot.py and set up with <see cref="MachineSetup"/>.</summary>
    public static class WreckSetup
    {
        public static string Apply(string prefabPath, string leftBotPath, string rightBotPath)
        {
            var left = AssetDatabase.LoadAssetAtPath<GameObject>(leftBotPath); var right = AssetDatabase.LoadAssetAtPath<GameObject>(rightBotPath);
            if (left == null || right == null) return "wreck: bot prefab missing";
            var go = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var animator = go.GetComponent<Animator>();
                if (animator == null || !animator.isHuman) return prefabPath + ": not a humanoid";
                if (!go.TryGetComponent<Beastron.Units.WreckRebuild>(out var wreck)) wreck = go.AddComponent<Beastron.Units.WreckRebuild>();
                wreck.pieces = new[]
                {
                    new Beastron.Units.WreckRebuild.Piece { source = animator.GetBoneTransform(HumanBodyBones.LeftShoulder), extras = new[] { animator.GetBoneTransform(HumanBodyBones.Head) }, bot = left },
                    new Beastron.Units.WreckRebuild.Piece { source = animator.GetBoneTransform(HumanBodyBones.RightShoulder), extras = new Transform[0], bot = right },
                };
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                return prefabPath + ": wreck rebuilds from " + wreck.pieces[0].source.name + " (+" + wreck.pieces[0].extras[0].name + ") and " + wreck.pieces[1].source.name;
            }
            finally { PrefabUtility.UnloadPrefabContents(go); }
        }
    }
}
