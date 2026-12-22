using UnityEditor;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>Play-mode check of a rig test scene: renders the unit from the front and the back every few frames and logs the clip that was playing.</summary>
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

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            int f = Time.frameCount - start;
            if (f > 0 && f % every == 0 && f / every > shots)
            {
                shots = f / every;
                var an = Object.FindFirstObjectByType<Animator>();
                var clips = an.GetCurrentAnimatorClipInfo(0);
                log.Append(shots + " " + (clips.Length > 0 ? clips[0].clip.name : "") + "\n");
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
