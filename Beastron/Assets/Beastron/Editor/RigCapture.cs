using UnityEditor;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>Play-mode check of a rig test scene: renders the unit from the front and the back every few frames and logs the clip that was playing,
    /// the lowest point of the body and of a weapon with its own bone, and for a rifle its direction and how well both hands hold it.</summary>
    public static class RigCapture
    {
        static string dir; static int start, shots, total, every; static float size;
        static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();

        /// <param name="unitHeight">Unit height in metres; sets the camera distance.</param>
        public static string Begin(string outDir, float unitHeight, int shotCount = 62, int everyFrames = 12)
        {
            if (!EditorApplication.isPlaying) return "not playing";
            System.IO.Directory.CreateDirectory(outDir);
            dir = outDir; size = unitHeight; total = shotCount; every = everyFrames; shots = 0; start = Time.frameCount; log.Clear();
            Time.captureFramerate = 30;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            return "recording " + total + " shots";
        }

        static string Measure(Animator an)
        {
            var rifle = an.GetComponentInChildren<Beastron.Units.HeldRifle>();
            float body = float.MaxValue, weapon = float.MaxValue;
            var mesh = new Mesh();
            foreach (var r in an.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.BakeMesh(mesh, true);
                var m = r.transform.localToWorldMatrix; float low = float.MaxValue;
                foreach (var v in mesh.vertices) low = Mathf.Min(low, m.MultiplyPoint3x4(v).y - an.transform.position.y);
                if (rifle != null && System.Array.IndexOf(r.bones, rifle.transform) >= 0 && r.name.Contains(rifle.name)) weapon = Mathf.Min(weapon, low); else body = Mathf.Min(body, low);
            }
            Object.Destroy(mesh);
            string s = $" body {body:F2}";
            if (rifle == null) return s;
            Vector3 b = an.transform.InverseTransformDirection(rifle.Barrel);
            return s + $" weapon {weapon:F2} yaw {Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg:F0} pitch {Mathf.Asin(Mathf.Clamp(b.y, -1f, 1f)) * Mathf.Rad2Deg:F0} palm {rifle.PalmGap:F3} grip {rifle.GripSlip:F3}";
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            int f = Time.frameCount - start;
            if (f > 0 && f % every == 0 && f / every > shots)
            {
                shots = f / every;
                var an = Object.FindFirstObjectByType<Animator>();
                var clips = an.GetCurrentAnimatorClipInfo(0);
                log.Append(shots + " " + (clips.Length > 0 ? clips[0].clip.name : "") + Measure(an) + "\n");
                Vector3 c = an.GetBoneTransform(HumanBodyBones.Hips).position;
                var cam = Camera.main;
                for (int k = 0; k < 2; k++)
                {
                    cam.transform.position = c + (k == 0 ? new Vector3(0.6f, 0.25f, -1.15f) : new Vector3(-0.9f, 0.25f, 0.9f)) * size;
                    cam.transform.LookAt(c);
                    var rt = new RenderTexture(512, 512, 24); cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(512, 512, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); tex.Apply();
                    cam.targetTexture = null; RenderTexture.active = null;
                    System.IO.File.WriteAllBytes($"{dir}/a{k}_{shots:00}.png", tex.EncodeToPNG());
                    Object.Destroy(rt); Object.Destroy(tex);
                }
            }
            if (shots < total) { EditorApplication.QueuePlayerLoopUpdate(); return; }
            System.IO.File.WriteAllText(dir + "/log.txt", log.ToString());
            Time.captureFramerate = 0; EditorApplication.update -= Tick;
        }
    }
}
