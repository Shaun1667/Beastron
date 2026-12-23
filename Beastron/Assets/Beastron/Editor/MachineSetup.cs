using System.Collections.Generic;
using System.Linq;
using Beastron.Units;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>
    /// Turns a machine that is not built like a person (FBX from SourceArt/Blender/scripts/rig/rig_parts.py) into a prefab that scripts move instead of clips.
    /// Bones: "Body", per leg "[Left|Right]Thigh..." with shin and foot below it; optional repair arms ("LeftArmMount", "Claw", "Torch", "Finger1"...).
    /// </summary>
    public static class MachineSetup
    {
        public static string Setup(string fbxPath, string prefabPath, string scenePath)
        {
            var log = new System.Text.StringBuilder();
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
            imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;   // "None" would import plain meshes without bones
            imp.importAnimation = false; imp.importBlendShapes = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
            imp.SaveAndReimport();

            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath));
            go.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
            if (go.TryGetComponent<Animator>(out var unused)) Object.DestroyImmediate(unused);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
            var bones = go.GetComponentsInChildren<Transform>().Where(t => t.GetComponent<Renderer>() == null).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());

            var walker = go.AddComponent<LegWalker>(); var legs = new List<LegWalker.Leg>();
            // neighbouring legs step in turn, the ones opposite each other in different groups: diagonal pairs with four legs, tripods with six
            foreach (var side in new[] { "Left", "Right" })
            {
                int i = side == "Left" ? 0 : 1;
                foreach (var thigh in bones.Values.Where(b => b.name.StartsWith(side + "Thigh")).OrderByDescending(b => b.position.z))
                    legs.Add(new LegWalker.Leg { thigh = thigh, shin = thigh.GetChild(0), foot = thigh.GetChild(0).GetChild(0), group = i++ % 2 });
            }
            walker.CaptureRest(bones["Body"], legs.ToArray());
            log.AppendLine("legs " + string.Join(", ", legs.Select(l => $"{l.thigh.name}>{l.shin.name}>{l.foot.name} group {l.group}")));

            if (bones.ContainsKey("Torch") && bones.ContainsKey("Claw"))
            {
                RepairArms.Arm A(string side, string tool) => new RepairArms.Arm { mount = bones[side + "ArmMount"], upper = bones[side + "UpperArm"], fore = bones[side + "Forearm"], tool = bones[tool] };
                var fingers = bones.Values.Where(b => b.name.StartsWith("Finger")).OrderBy(b => b.name).ToArray();
                go.AddComponent<RepairArms>().CaptureRest(walker, A("Left", "Claw"), 0.31f, A("Right", "Torch"), Reach(go, bones["Torch"]), fingers, bones["Eye"], bones["Radar"]);
                log.AppendLine($"repair arms, {fingers.Length} fingers, torch {Reach(go, bones["Torch"]):F3} m");
            }
            go.AddComponent<Beastron.Dev.MachineDemo>().enabled = false;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(prefabPath));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            log.AppendLine($"prefab {prefabPath} renderers={prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length} triangles={prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => r.sharedMesh.triangles.Length / 3)}");
            if (!string.IsNullOrEmpty(scenePath)) log.AppendLine(TestScene(prefab, scenePath));
            return log.ToString();
        }

        // distance from a tool's wrist to its farthest vertex
        static float Reach(GameObject go, Transform tool)
        {
            float far = 0f;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.bones.Length > 0 && r.bones.Contains(tool) && r.name.Contains(tool.name)))
                foreach (var v in r.sharedMesh.vertices) far = Mathf.Max(far, (r.transform.TransformPoint(v) - tool.position).magnitude);
            return far;
        }

        static string TestScene(GameObject prefab, string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            inst.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            GameObject Make(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size)
            {
                var g = GameObject.CreatePrimitive(type); g.name = name; Object.DestroyImmediate(g.GetComponent<Collider>());
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene);
                g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = size; return g;
            }
            Make(PrimitiveType.Plane, "Floor", null, Vector3.zero, Vector3.one * 2f);
            var demo = inst.GetComponent<Beastron.Dev.MachineDemo>(); demo.enabled = true;
            if (inst.GetComponent<RepairArms>() != null)
            {
                var block = new GameObject("RepairBlock"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(block, scene);
                Make(PrimitiveType.Cube, "Block", block.transform, new Vector3(0f, 0.3f, 0.92f), new Vector3(0.5f, 0.6f, 0.34f));
                Make(PrimitiveType.Cylinder, "Knob", block.transform, new Vector3(-0.16f, 0.66f, 0.85f), new Vector3(0.09f, 0.07f, 0.09f));
                demo.block = block; block.SetActive(false);
            }
            foreach (var cam in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()))
            {
                cam.transform.position = new Vector3(2.6f, 1.9f, -4.2f); cam.transform.LookAt(new Vector3(0f, 0.8f, 0f));
            }
            EditorSceneManager.SaveScene(scene, scenePath); EditorSceneManager.CloseScene(scene, true);
            return "scene " + scenePath;
        }
    }
}
