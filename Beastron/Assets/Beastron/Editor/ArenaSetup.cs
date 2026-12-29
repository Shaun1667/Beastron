using System.Collections.Generic;
using System.IO;
using System.Linq;
using Beastron.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>
    /// The battlefield out of its modelled pieces (SourceArt/Blender/scripts/arena/arena_build.py): floor tiles of one arena tile (2 m) for each side,
    /// a border, and the river with its walls and two bridges. <see cref="Import"/> makes a material and a prefab for every piece,
    /// <see cref="Build"/> lays them out in the open scene. The top of the floor is y = 0, where the units walk.
    /// </summary>
    public static class ArenaSetup
    {
        public const string Folder = "Assets/Beastron/Art/Shared/Arena/";
        const float Bed = -1.65f, Water = -0.55f, Bank = 1.7f;      // the river's floor and surface, and how far from the middle its walls stand

        const float LodBias = 2f;      // how many steps sooner than usual the rough pieces go to their simpler versions; smooth metal shows it at once and the stone slabs tear at the rim, so those keep Unity's own choice
        const float PanelTurn = -40f;      // the painted side of the beast pillar is not square to its front

        static readonly string[] Parts =
        {
            "RB_Arena_01_FloorPanel", "RB_Arena_02_FloorVent", "RB_Arena_03_Curb", "BS_Arena_01_FloorSlab", "BS_Arena_02_FloorCarved", "BS_Arena_03_Wall",
            "RV_Arena_01_BridgeDeck", "RV_Arena_02_BridgeRailing", "RV_Arena_03_BridgePier", "RV_Arena_04_MetalWall", "RV_Arena_05_RockBank",
            "RB_Arena_04_HighWall", "RB_Arena_05_WallPillar", "RB_Arena_06_Grandstand", "BS_Arena_04_HighWall", "BS_Arena_05_WallPillar", "BS_Arena_06_Grandstand",
        };

        /// <summary>RB_Arena_01_FloorPanel -> RB_Arena_FloorPanel, the name of its textures, material and prefab.</summary>
        static string Tag(string part) => part.Substring(0, 9) + part.Substring(12);

        /// <summary>All pieces, or only those whose name contains the given text.</summary>
        public static string Import(string only = "")
        {
            foreach (var sub in new[] { "Materials", "Prefabs" })
                if (!AssetDatabase.IsValidFolder(Folder + sub)) AssetDatabase.CreateFolder(Folder.TrimEnd('/'), sub);
            var log = new System.Text.StringBuilder();
            foreach (var part in Parts)
            {
                if (!part.Contains(only)) continue;
                string tag = Tag(part), fbx = Folder + "Mesh/BST_" + part + ".fbx";
                var model = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (model == null) { log.AppendLine(part + ": no model"); continue; }
                model.animationType = ModelImporterAnimationType.None; model.importAnimation = false; model.importBlendShapes = false; model.importCameras = false; model.importLights = false;
                model.materialImportMode = ModelImporterMaterialImportMode.None; model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.CalculateMikk;
                model.generateMeshLods = true;      // simpler versions inside the same mesh, picked by size on screen
                model.SaveAndReimport();
                Texture2D Tex(string kind, bool colour, bool normal)
                {
                    string path = Folder + "Textures/T_" + tag + "_" + kind + ".png"; var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) return null;
                    imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; imp.sRGBTexture = colour; imp.maxTextureSize = 2048; imp.mipmapEnabled = true;
                    imp.anisoLevel = 8; imp.SaveAndReimport();
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
                string matPath = Folder + "Materials/M_" + tag + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
                var mask = Tex("mask", false, false);
                m.SetTexture("_BaseMap", Tex("color", true, false)); m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", Tex("normal", false, true)); m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_MetallicGlossMap", mask); m.SetTexture("_OcclusionMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f); m.SetFloat("_Metallic", 0f); m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
                var mf = go.GetComponentInChildren<MeshFilter>(); var b = mf.sharedMesh.bounds;
                log.AppendLine($"{tag}: {mf.sharedMesh.triangles.Length / 3} tris, size {b.size.x:F2} x {b.size.y:F2} x {b.size.z:F2}, y {b.min.y:F2}..{b.max.y:F2}");
                PrefabUtility.SaveAsPrefabAsset(go, Folder + "Prefabs/" + tag + ".prefab"); Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static Material Plain(string name, Color color, float smoothness, bool clear = false)
        {
            string path = Folder + "Materials/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smoothness);
            if (clear)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            }
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>Lays the field out under a new "Arena" object in the open scene.</summary>
        public static string Build()
        {
            var root = new GameObject("Arena").transform; var groups = new Dictionary<string, Transform>(); int count = 0;
            Transform Group(string name)
            {
                if (!groups.TryGetValue(name, out var g)) { g = new GameObject(name).transform; g.SetParent(root, false); groups[name] = g; }
                return g;
            }
            GameObject Put(string tag, string group, Vector3 at, float yaw, Vector3? scale = null)
            {
                // what lies flat or low throws no shadow worth its cost; it still receives the shadows of the units. Not marked static: batching would drop the simpler versions
                bool flat = tag.Contains("Floor") || tag.Contains("Curb") || tag == "BS_Arena_Wall" || group == "River";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Prefabs/" + tag + ".prefab");
                if (prefab == null) return null;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Group(group)); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                if (scale.HasValue) g.transform.localScale = scale.Value;
                foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
                {
                    r.meshLodSelectionBias = tag.Contains("Grandstand") || tag == "BS_Arena_HighWall" || tag == "BS_Arena_WallPillar" || tag == "BS_Arena_Wall" ? LodBias : 0f; if (flat) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                count++; return g;
            }
            void Box(string name, Vector3 min, Vector3 max, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(Group("Ground"), false);
                g.transform.position = (min + max) / 2f; g.transform.localScale = max - min; g.GetComponent<Renderer>().sharedMaterial = m;
            }
            float w = Arena.HalfWidth, l = Arena.HalfLength, river = Arena.River, t = Arena.Tile, far = 30f;
            // what shows through the joints of the floor, and the land around the field
            Box("Under Robot", new Vector3(-w, -0.4f, -l), new Vector3(w, -0.03f, -river), Plain("UnderRobot", new Color(0.05f, 0.05f, 0.06f), 0.3f));
            Box("Under Beast", new Vector3(-w, -0.4f, river), new Vector3(w, -0.03f, l), Plain("UnderBeast", new Color(0.24f, 0.18f, 0.12f), 0.05f));
            var around = Plain("Surround", new Color(0.13f, 0.14f, 0.16f), 0.1f);
            Box("Around South", new Vector3(-w - far, -3f, -l - far), new Vector3(w + far, -0.2f, -l), around);
            Box("Around North", new Vector3(-w - far, -3f, l), new Vector3(w + far, -0.2f, l + far), around);
            Box("Around West", new Vector3(-w - far, -3f, -l), new Vector3(-w, -0.2f, l), around);
            Box("Around East", new Vector3(w, -3f, -l), new Vector3(w + far, -0.2f, l), around);
            Box("River Bed", new Vector3(-w, Bed - 0.4f, -river), new Vector3(w, Bed, river), Plain("RiverBed", new Color(0.1f, 0.12f, 0.12f), 0.2f));
            var water = GameObject.CreatePrimitive(PrimitiveType.Quad); water.name = "Water"; Object.DestroyImmediate(water.GetComponent<Collider>()); water.transform.SetParent(Group("Ground"), false);
            water.transform.SetPositionAndRotation(new Vector3(0f, Water, 0f), Quaternion.Euler(90f, 0f, 0f)); water.transform.localScale = new Vector3(w * 2f, river * 2f, 1f);
            var wr = water.GetComponent<Renderer>(); wr.sharedMaterial = Plain("Water", new Color(0.1f, 0.38f, 0.55f, 0.72f), 0.92f, true); wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // the floor: one piece per tile, turned by quarter turns so the repeats do not line up; now and then the special tile
            var rng = new System.Random(7); int cols = Mathf.RoundToInt(w * 2f / t), rows = Mathf.RoundToInt((l - river) / t);
            for (int side = -1; side <= 1; side += 2)
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        bool special = rng.Next(side < 0 ? 7 : 9) == 0; string tag = side < 0 ? (special ? "RB_Arena_FloorVent" : "RB_Arena_FloorPanel") : (special ? "BS_Arena_FloorCarved" : "BS_Arena_FloorSlab");
                        // the stone slabs come with a wide rim of earth: a little larger so the rims overlap, every other one a hair lower so they do not flicker
                        bool slab = tag == "BS_Arena_FloorSlab";
                        Put(tag, side < 0 ? "Floor Robot" : "Floor Beast", new Vector3(-w + t * (c + 0.5f), slab && (r + c) % 2 == 1 ? -0.012f : 0f, side * (river + t * (r + 0.5f))), 90f * rng.Next(4),
                            slab ? new Vector3(1.1f, 1f, 1.1f) : (Vector3?)null);
                    }
            // the border: along both sides and the back of each half
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "RB_Arena_Curb" : "BS_Arena_Wall", group = side < 0 ? "Border Robot" : "Border Beast"; float off = side < 0 ? 0.12f : 0.16f;
                for (int r = 0; r < rows; r++)
                    for (int x = -1; x <= 1; x += 2) Put(tag, group, new Vector3(x * (w + off), 0f, side * (river + t * (r + 0.5f))), -90f * x);
                for (int c = 0; c < cols; c++) Put(tag, group, new Vector3(-w + t * (c + 0.5f), 0f, side * (l + off)), side < 0 ? 0f : 180f);
            }
            // the river: a metal wall on the robot bank, rock on the beast bank, and a bridge on each lane
            for (int c = 0; c < cols; c++) Put("RV_Arena_MetalWall", "River", new Vector3(-w + t * (c + 0.5f), -0.02f, -Bank - 0.36f), 0f);
            for (float x = -w + 2f; x < w; x += 4f)
                Put("RV_Arena_RockBank", "River", new Vector3(x, Mathf.Abs(Mathf.Abs(x) - Arena.LaneX) < Arena.BridgeHalf + 2f ? -0.3f : -0.05f, Bank + 0.58f), 180f);
            foreach (float x in new[] { -Arena.LaneX, Arena.LaneX })
            {
                Put("RV_Arena_BridgeDeck", "Bridges", new Vector3(x, 0f, 0f), 0f);      // metal half on the robot bank
                Put("RV_Arena_BridgePier", "Bridges", new Vector3(x, -0.24f, 0f), 0f, new Vector3(1f, 1.1f, 1f));
                for (int s = -1; s <= 1; s += 2) Put("RV_Arena_BridgeRailing", "Bridges", new Vector3(x + s * (Arena.BridgeHalf - 0.06f), 0f, 0f), 90f);
            }

            // the stadium: a high wall around the field, a grandstand on top of it all round except over the river, and the same wall again as its outside
            const float WallAt = 1.1f, Ground = -0.2f, Deck = 3.2f, Behind = 0.5f, Depth = 5f, Gap = 2f;      // wall line outside the field, its foot, height of the stands' floor
            float Width(string tag) { var b = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Prefabs/" + tag + ".prefab").GetComponentInChildren<MeshFilter>().sharedMesh.bounds; return b.size.x; }
            // copies side by side from a to b, stretched a little so that they end exactly there; the front of a piece looks along its +z
            int Row(string tag, string group, Vector3 a, Vector3 b, float yaw, float overlap = 1f)
            {
                float len = (b - a).magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(len / Width(tag)));
                for (int i = 0; i < n; i++) Put(tag, group, Vector3.Lerp(a, b, (i + 0.5f) / n), yaw, new Vector3(len / n / Width(tag) * overlap, 1f, 1f));
                return n;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                string p = side < 0 ? "RB_Arena_" : "BS_Arena_", group = side < 0 ? "Stadium Robot" : "Stadium Beast";
                float wx = w + WallAt, wz = l + WallAt, ox = wx + Behind + Depth, oz = wz + Behind + Depth, back = side < 0 ? 0f : 180f, turned = side < 0 ? 90f : PanelTurn;
                Vector3 At(float x, float y, float z) => new Vector3(x, y, z * side);
                var fill = side < 0 ? Plain("UnderRobot", new Color(0.05f, 0.05f, 0.06f), 0.3f) : Plain("UnderBeast", new Color(0.24f, 0.18f, 0.12f), 0.05f);
                void Pillar(float x, float z, float yaw) => Put(p + "WallPillar", group, At(x, Ground, z), yaw + turned);
                void Fill(string name, float x0, float x1, float z0, float z1) => Box(name, new Vector3(Mathf.Min(x0, x1), -0.4f, Mathf.Min(z0 * side, z1 * side)), new Vector3(Mathf.Max(x0, x1), Deck, Mathf.Max(z0 * side, z1 * side)), fill);

                int n = Row(p + "HighWall", group, At(-wx, Ground, wz), At(wx, Ground, wz), back);
                for (int i = 1; i < n; i++) Pillar(Mathf.Lerp(-wx, wx, (float)i / n), wz, back);
                Row(p + "Grandstand", group, At(-wx, Deck, wz + Behind + Depth / 2f), At(wx, Deck, wz + Behind + Depth / 2f), back, 1.025f);
                Row(p + "HighWall", group, At(-ox, Ground, oz), At(ox, Ground, oz), back + 180f);
                Fill("Under Stand Back", -ox, ox, wz + 0.2f, oz);
                foreach (float x in new[] { -1f, 1f })
                {
                    float yaw = -90f * x;
                    n = Row(p + "HighWall", group, At(x * wx, Ground, 0f), At(x * wx, Ground, wz), yaw);
                    for (int i = 1; i < n; i++) Pillar(x * wx, wz * i / n, yaw);
                    Pillar(x * wx, 0.75f, yaw); Pillar(x * wx, wz, yaw - 45f * x * side);      // where the two sides meet over the river, and the corner of the field
                    Row(p + "Grandstand", group, At(x * (wx + Behind + Depth / 2f), Deck, Gap), At(x * (wx + Behind + Depth / 2f), Deck, wz), yaw, 1.025f);
                    Row(p + "HighWall", group, At(x * ox, Ground, 0f), At(x * ox, Ground, oz), yaw + 180f);
                    Pillar(x * ox, oz, yaw + 180f); Pillar(x * ox, 0.75f, yaw + 180f);
                    // the corners behind the field and the strip over the river are flat, laid with the tiles of the floor
                    void Floor(float x0, float x1, float z0, float z1)
                    {
                        int a = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / t)), b = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / t)); string tile = p + (side < 0 ? "FloorPanel" : "FloorSlab");
                        for (int i = 0; i < a; i++)
                            for (int j = 0; j < b; j++) Put(tile, group, At(x * Mathf.Lerp(x0, x1, (i + 0.5f) / a), Deck + ((i + j) % 2 == 1 ? 0.03f : 0.045f), Mathf.Lerp(z0, z1, (j + 0.5f) / b)), 0f, new Vector3((x1 - x0) / a / t, 1f, (z1 - z0) / b / t));
                    }
                    Floor(wx, ox, wz, oz); Floor(wx, ox, 0f, Gap);
                    Fill("Under Stand Side", x * (wx + 0.2f), x * ox, 0f, wz + 0.2f);
                }
            }
            return $"arena: {count} pieces";
        }

        /// <summary>Pictures of the arena scene from a few fixed places, for checking the layout without entering Play.</summary>
        public static string Shots(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var go = new GameObject("ShotCam") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>(); cam.fieldOfView = 55f; cam.farClipPlane = 400f; cam.nearClipPlane = 0.1f;
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt;
            var views = new (string name, Vector3 from, Vector3 at)[]
            {
                ("top", new Vector3(0f, 70f, -0.01f), Vector3.zero), ("map", new Vector3(0f, 58f, -50f), new Vector3(0f, 0f, -4f)),
                ("eye_robot", new Vector3(0f, 1.65f, -20f), new Vector3(0f, 1.2f, 0f)), ("eye_bridge", new Vector3(-8f, 1.65f, -6f), new Vector3(-11f, 0f, 0f)),
                ("eye_river", new Vector3(2f, 1.65f, -3.2f), new Vector3(-6f, -0.5f, 1.5f)), ("eye_beast", new Vector3(3f, 1.65f, 20f), new Vector3(-6f, 0.3f, 30f)),
                ("eye_corner", new Vector3(-14f, 1.65f, -27f), new Vector3(-18f, 0.2f, -32f)), ("floor_robot", new Vector3(0f, 3f, -14f), new Vector3(1.5f, 0f, -11f)),
                ("floor_beast", new Vector3(0f, 3f, 11f), new Vector3(1.5f, 0f, 14f)), ("bridge_top", new Vector3(11f, 9f, -0.01f), new Vector3(11f, 0f, 0f)),
                ("stand_robot", new Vector3(3f, 1.65f, -14f), new Vector3(-10f, 3f, -33f)), ("stand_beast", new Vector3(3f, 1.65f, 14f), new Vector3(-10f, 3f, 33f)),
                ("stand_river", new Vector3(4f, 1.65f, -8f), new Vector3(-19f, 3f, 1f)), ("outside", new Vector3(-55f, 28f, -60f), new Vector3(0f, 0f, -5f)),
                ("stand_above", new Vector3(8f, 12f, 2f), new Vector3(-20f, 1f, -28f)), ("stand_above_beast", new Vector3(8f, 12f, -2f), new Vector3(-20f, 1f, 28f)),
            };
            foreach (var v in views)
            {
                cam.fieldOfView = v.name == "map" ? 42f : 55f;      // the tablet's own lens
                cam.transform.position = v.from; cam.transform.LookAt(v.at); cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, v.name + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            }
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
            return views.Length + " pictures in " + outDir;
        }

        /// <summary>For Unity started with -executeMethod: pieces, scene, pictures. The folder for the pictures comes after -arenaShots.</summary>
        public static void Batch()
        {
            Debug.Log("ARENA import\n" + Import());
            Debug.Log("ARENA build\n" + GameSetup.Build());
            var args = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(args, "-arenaShots");
            if (i >= 0 && i + 1 < args.Length) { EditorSceneManager.OpenScene(GameSetup.ScenePath); Debug.Log("ARENA shots " + Shots(args[i + 1])); }
        }

        /// <summary>Scene and pictures only, when the pieces themselves have not changed.</summary>
        public static void BatchScene()
        {
            Debug.Log("ARENA build\n" + GameSetup.Build()); BatchShots();
        }

        public static void BatchShots()
        {
            var args = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(args, "-arenaShots");
            EditorSceneManager.OpenScene(GameSetup.ScenePath); Debug.Log("ARENA shots " + Shots(args[i + 1]));
        }
    }
}
