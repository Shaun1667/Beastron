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

        /// <summary>Also writes every machine mesh of every shot (m_NN.bin, triangles in tris.bin) for a collision check outside Unity.</summary>
        public static bool DumpMeshes = false;

        // lowest point, how far the feet are from where they should stand, and how close the tools are to their targets
        static string MeasureMachine(Beastron.Dev.MachineDemo m)
        {
            float low = float.MaxValue, miss = 0f, belly = float.MaxValue; string lowest = "", feet = ""; var mesh = new Mesh();
            var pose = DumpMeshes ? new System.IO.BinaryWriter(System.IO.File.Create($"{dir}/m_{shots:00}.bin")) : null;
            var tris = DumpMeshes && shots == 1 ? new System.IO.BinaryWriter(System.IO.File.Create($"{dir}/tris.bin")) : null;
            foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.BakeMesh(mesh, true);
                var verts = mesh.vertices; pose?.Write(verts.Length);
                if (tris != null) { tris.Write(r.name); var t = mesh.triangles; tris.Write(t.Length); foreach (int i in t) tris.Write(i); }
                var toWorld = r.transform.localToWorldMatrix; bool shell = r.name.EndsWith("Shell") || r.name.EndsWith("Thorax");
                foreach (var v in verts)
                {
                    Vector3 p = toWorld.MultiplyPoint3x4(v); float y = p.y - m.transform.position.y;
                    if (y < low) { low = y; lowest = r.name; }
                    if (shell) belly = Mathf.Min(belly, y);
                    if (pose != null) { pose.Write(p.x); pose.Write(p.y); pose.Write(p.z); }
                }
            }
            Object.Destroy(mesh); pose?.Dispose(); tris?.Dispose();
            foreach (var l in m.GetComponent<Beastron.Units.LegWalker>().Legs) { miss = Mathf.Max(miss, (l.foot.position - l.at).magnitude); feet += l.swing < 1f ? "^" : "_"; }
            var arms = m.GetComponent<Beastron.Units.RepairArms>(); string s = $" low {low:F3} {lowest} belly {belly:F3} miss {miss:F3} feet {feet}";
            if (arms != null && arms.repairing) s += $" weld {(arms.TorchTip - m.transform.TransformPoint(arms.weldPoint)).magnitude:F3} hold {(arms.ClawTip - m.transform.TransformPoint(arms.holdPoint)).magnitude:F3}";
            var stab = m.GetComponent<Beastron.Units.LegStab>();
            if (stab != null && stab.attacking) s += $" stab {stab.Miss(0):F3} {stab.Miss(1):F3}";
            return s;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            int f = Time.frameCount - start;
            if (f > 0 && f % every == 0 && f / every > shots)
            {
                shots = f / every;
                Vector3 c;
                var machine = Object.FindFirstObjectByType<Beastron.Dev.MachineDemo>();
                if (machine != null)    // moved by scripts, no Animator
                {
                    log.Append(shots + " " + machine.State + MeasureMachine(machine) + "\n");
                    c = machine.GetComponent<Beastron.Units.LegWalker>().Body.position;
                }
                else
                {
                    var an = Object.FindFirstObjectByType<Animator>();
                    var clips = an.GetCurrentAnimatorClipInfo(0);
                    log.Append(shots + " " + (clips.Length > 0 ? clips[0].clip.name : "") + Measure(an) + "\n");
                    c = an.GetBoneTransform(HumanBodyBones.Hips).position;
                }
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
