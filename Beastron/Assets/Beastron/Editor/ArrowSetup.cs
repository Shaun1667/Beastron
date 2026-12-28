using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>The arrow of the bow units: one small mesh (1 long, from the nock at the origin to the tip at +z) with a three-colour texture.
    /// <see cref="Apply"/> puts it on the bow of a prefab, where <see cref="Beastron.Units.HeldBow"/> shows it while the string is drawn.</summary>
    public static class ArrowSetup
    {
        public const string Folder = "Assets/Beastron/Art/Shared/Props/Arrow";
        /// <summary>Set before <see cref="Apply"/> to build the mesh again after its shape was changed here.</summary>
        public static bool Rebuild;

        public static string Apply(string prefabPath)
        {
            var go = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var bow = go.GetComponentInChildren<Beastron.Units.HeldBow>();
                if (bow == null) return prefabPath + ": no bow";
                Add(bow);
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                return prefabPath + ": arrow on " + bow.name;
            }
            finally { PrefabUtility.UnloadPrefabContents(go); }
        }

        /// <summary>Gives the bow its arrow, a child of the bow's bone; an arrow it already has is kept.</summary>
        public static void Add(Beastron.Units.HeldBow bow)
        {
            var old = bow.transform.Find("Arrow");
            var arrow = old != null ? old.gameObject : new GameObject("Arrow");
            arrow.transform.SetParent(bow.transform, false);
            if (!arrow.TryGetComponent<MeshFilter>(out var filter)) filter = arrow.AddComponent<MeshFilter>();
            filter.sharedMesh = Mesh();
            if (!arrow.TryGetComponent<MeshRenderer>(out var r)) r = arrow.AddComponent<MeshRenderer>();
            r.sharedMaterial = Material();
            bow.SetArrow(arrow.transform);
        }

        static Mesh Mesh()
        {
            string path = Folder + "/Arrow.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null && !Rebuild) return mesh;
            System.IO.Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, float u) { t.Add(v.Count); t.Add(v.Count + 2); t.Add(v.Count + 1); v.Add(a); v.Add(b); v.Add(c); for (int i = 0; i < 3; i++) uv.Add(new Vector2(u, 0.5f)); }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u) { Tri(a, b, c, u); Tri(a, c, d, u); }
            const float wood = 1f / 6f, steel = 0.5f, feather = 5f / 6f, radius = 0.012f, neck = 0.9f;     // thicker than a real arrow: it has to be seen from far
            Vector3 Ring(int i, float r, float z) { float a = i * Mathf.PI / 3f; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z); }
            for (int i = 0; i < 6; i++)     // shaft, closed at the nock
            {
                Quad(Ring(i, radius, 0f), Ring(i, radius, neck), Ring(i + 1, radius, neck), Ring(i + 1, radius, 0f), wood);
                Tri(Vector3.zero, Ring(i, radius, 0f), Ring(i + 1, radius, 0f), wood);
            }
            for (int i = 0; i < 4; i++)     // head: a four-sided point with a short back
            {
                Vector3 a = Quaternion.Euler(0f, 0f, i * 90f) * new Vector3(0.036f, 0f, neck), b = Quaternion.Euler(0f, 0f, i * 90f + 90f) * new Vector3(0.036f, 0f, neck);
                Tri(a, new Vector3(0f, 0f, 1f), b, steel); Tri(b, new Vector3(0f, 0f, neck - 0.03f), a, steel);
            }
            for (int i = 0; i < 3; i++)     // three feathers, seen from both sides
            {
                var turn = Quaternion.Euler(0f, 0f, i * 120f + 90f);
                Vector3 a = turn * new Vector3(radius, 0f, 0.03f), b = turn * new Vector3(0.05f, 0f, 0.02f), c = turn * new Vector3(0.05f, 0f, 0.13f), d = turn * new Vector3(radius, 0f, 0.18f);
                Quad(a, b, c, d, feather); Quad(d, c, b, a, feather);
            }
            bool made = mesh == null;
            if (made) mesh = new Mesh { name = "Arrow" }; else mesh.Clear();      // the asset is kept: prefabs point at it
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (made) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            Rebuild = false;
            return mesh;
        }

        static Material Material()
        {
            string path = Folder + "/M_Arrow.mat", texPath = Folder + "/T_Arrow_color.png";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            System.IO.Directory.CreateDirectory(Folder);
            var tex = new Texture2D(3, 1, TextureFormat.RGB24, false);      // wood, steel, feather
            tex.SetPixels(new[] { new Color(0.50f, 0.36f, 0.22f), new Color(0.62f, 0.63f, 0.66f), new Color(0.72f, 0.20f, 0.12f) }); tex.Apply();
            System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false; imp.npotScale = TextureImporterNPOTScale.None;      // 3 wide: not stretched to 4, which mixes the colours
             imp.textureCompression = TextureImporterCompression.Uncompressed; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Arrow" };
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath)); mat.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
