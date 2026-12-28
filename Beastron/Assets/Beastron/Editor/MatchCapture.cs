using System.Linq;
using Beastron.Game;
using UnityEditor;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>
    /// Records a running match for checking it without watching: every few frames a picture of the whole field (o_NN.png), one from close by of the unit whose name
    /// starts with <see cref="Follow"/> (c_NN.png), and a line per unit in log.txt. Runs the game at a fixed 30 frames per second of game time.
    /// </summary>
    public static class MatchCapture
    {
        /// <summary>Start of the name of the unit to watch from close by; the newest one that fits.</summary>
        public static string Follow = "";
        static string dir; static int total, every, shots, start; static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();

        public static string Begin(string outDir, int shotCount = 40, int everyFrames = 45)
        {
            if (!EditorApplication.isPlaying) return "not playing";
            System.IO.Directory.CreateDirectory(outDir);
            dir = outDir; total = shotCount; every = everyFrames; shots = 0; start = Time.frameCount; log.Clear();
            Time.captureFramerate = 30;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            return "recording " + total + " shots";
        }

        static void Shot(Camera cam, Vector3 from, Vector3 at, string file, int w, int h)
        {
            Vector3 p = cam.transform.position; Quaternion r = cam.transform.rotation; var screen = cam.targetTexture; float aspect = cam.aspect;
            cam.transform.position = from; cam.transform.LookAt(at);
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.aspect = (float)w / h; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            cam.targetTexture = screen; cam.aspect = aspect; RenderTexture.active = null; cam.transform.SetPositionAndRotation(p, r);
            System.IO.File.WriteAllBytes(file, tex.EncodeToPNG()); Object.Destroy(rt); Object.Destroy(tex);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; Time.captureFramerate = 0; return; }
            if (Time.frameCount - start >= (shots + 1) * every)
            {
                shots++;
                var match = Object.FindFirstObjectByType<Match>(); var hud = Object.FindFirstObjectByType<Hud>(); var cam = hud != null && hud.map != null ? hud.map : Camera.main;
                log.Append($"# {shots} t {Time.timeSinceLevelLoad:F1} left {match.TimeLeft:F0} energy {match.sides[0].energy:F1}/{match.sides[1].energy:F1} towers lost {match.sides[0].TowersLost}/{match.sides[1].TowersLost} played {match.Played} over {match.Over} winner {match.Winner}\n");
                Entity watch = null;
                foreach (var e in Object.FindObjectsByType<Entity>(FindObjectsSortMode.None).OrderBy(x => x.team).ThenBy(x => x.name))
                {
                    var brain = e.GetComponent<UnitBrain>(); var an = e.GetComponent<Animator>(); string clip = "";
                    if (an != null && an.runtimeAnimatorController != null) { var c = an.GetCurrentAnimatorClipInfo(0); clip = c.Length > 0 ? c[0].clip.name : ""; }
                    Vector3 p = e.transform.position; float low = float.MaxValue; bool nan = float.IsNaN(p.x + p.y + p.z);
                    foreach (var r in e.GetComponentsInChildren<Renderer>()) { var b = r.bounds; if (float.IsNaN(b.min.y)) nan = true; else low = Mathf.Min(low, b.min.y); }
                    log.Append($"{e.name} hp {e.health:F0}/{e.maxHealth:F0} at {p.x:F1} {p.z:F1} y {p.y:F2} low {low:F2} target {(brain != null && brain.Target != null ? brain.Target.name : "-")} {clip}{(brain != null ? $" blows {brain.Strikes} late {brain.Late}" : "")}{(e.untargetable ? " untargetable" : "")}{(brain != null && brain.Awakened ? " awakened" : "")}{(nan ? " NaN" : "")}\n");
                    if (Follow != "" && e.name.StartsWith(Follow) && (watch == null || e.Alive && !watch.Alive)) watch = e;
                }
                Shot(cam, cam.transform.position, cam.transform.position + cam.transform.forward, $"{dir}/o_{shots:00}.png", 960, 720);
                if (watch != null)
                {
                    float size = Mathf.Max(3f, watch.card.aimHeight * 2.2f); Vector3 c = watch.transform.position + Vector3.up * watch.card.aimHeight * 0.7f;
                    Shot(cam, c + new Vector3(0.9f, 0.7f, -1.3f) * size, c, $"{dir}/c_{shots:00}.png", 640, 480);
                }
            }
            if (shots < total) { EditorApplication.QueuePlayerLoopUpdate(); return; }
            System.IO.File.WriteAllText(dir + "/log.txt", log.ToString());
            Time.captureFramerate = 0; EditorApplication.update -= Tick;
        }
    }
}
