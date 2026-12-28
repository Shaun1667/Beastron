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
            var pose = DumpMeshes ? new System.IO.BinaryWriter(System.IO.File.Create($"{dir}/m_{shots:00}.bin")) : null;
            var tris = DumpMeshes && shots == 1 ? new System.IO.BinaryWriter(System.IO.File.Create($"{dir}/tris.bin")) : null;
            string lowest = "";
            foreach (var r in an.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.BakeMesh(mesh, true);
                var m = r.transform.localToWorldMatrix; float low = float.MaxValue;
                var verts = mesh.vertices; pose?.Write(verts.Length);
                if (tris != null) { tris.Write(r.name); var t = mesh.triangles; tris.Write(t.Length); foreach (int i in t) tris.Write(i); }
                int at = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(verts[i]); if (p.y - an.transform.position.y < low) { low = p.y - an.transform.position.y; at = i; }
                    if (pose != null) { pose.Write(p.x); pose.Write(p.y); pose.Write(p.z); }
                }
                if (r.GetComponent<Cloth>() != null) continue;      // baked without its simulation: not where it is seen
                if (low < body) lowest = r.name + "/" + r.bones[r.sharedMesh.boneWeights[at].boneIndex0].name;
                if (rifle != null && System.Array.IndexOf(r.bones, rifle.transform) >= 0 && r.name.Contains(rifle.name) || r.name.Contains("_Hammer") && an.GetComponentInChildren<Beastron.Units.HeldHammer>() != null) weapon = Mathf.Min(weapon, low); else body = Mathf.Min(body, low);
            }
            Object.Destroy(mesh); pose?.Dispose(); tris?.Dispose();
            string s = $" body {body:F3} {lowest}";
            if (an.TryGetComponent<Beastron.Units.SelfDestruct>(out var bomb)) s += $" fuse {bomb.Fuse:F2} blasts {bomb.Blasts} gone {bomb.Gone}";
            if (an.TryGetComponent<Beastron.Units.PodLauncher>(out var pods)) s += $" launching {pods.Launching} off {pods.Off:F1} shots {pods.Shots}";
            if (an.TryGetComponent<Beastron.Units.FistGrip>(out var fist)) s += $" fist {fist.Angle:F0}";
            if (an.TryGetComponent<Beastron.Units.ShoulderCharge>(out var charge)) s += $" charge {charge.Weight:F1} off {charge.Off:F0}";
            var flail = an.GetComponentInChildren<Beastron.Units.FlailSwing>();
            if (flail != null) s += $" taut {flail.Taut:F2} ball {flail.Ball.y - an.transform.position.y:F2}";
            if (an.TryGetComponent<Beastron.Units.DragonFlight>(out var dragon)) s += $" lift {dragon.Lift:F2} breath {dragon.Breath:F1} aim {Mathf.Asin(Mathf.Clamp(dragon.Aim.y, -1f, 1f)) * Mathf.Rad2Deg:F0} wing {dragon.WingLow:F2}";
            var hammer = an.GetComponentInChildren<Beastron.Units.HeldHammer>();
            if (hammer != null) s += $" slam {hammer.Slam:F1} joined {hammer.Joined:F1} fist {hammer.FistGap:F3} low {hammer.Lowest:F2}";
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
                var toWorld = r.transform.localToWorldMatrix; bool shell = r.name.EndsWith("Shell") || r.name.EndsWith("Thorax") || r.name.EndsWith("Hull");
                foreach (var v in verts)
                {
                    Vector3 p = toWorld.MultiplyPoint3x4(v); float y = p.y - m.transform.position.y;
                    if (y < low) { low = y; lowest = r.name; }
                    if (shell) belly = Mathf.Min(belly, y);
                    if (pose != null) { pose.Write(p.x); pose.Write(p.y); pose.Write(p.z); }
                }
            }
            Object.Destroy(mesh); pose?.Dispose(); tris?.Dispose();
            if (m.TryGetComponent<Beastron.Units.TrackDrive>(out var drive))
            {
                string tank = $" low {low:F3} {lowest} belly {belly:F3} slip {slip:F4} speed {drive.Speed:F2}"; slip = 0f;
                if (m.TryGetComponent<Beastron.Units.DrillRam>(out var ram)) tank += $" spin {ram.Spin:F0} dug {ram.Dug:F2} tip {(ram.Tip - m.transform.position).magnitude:F2}";
                return tank;
            }
            if (m.TryGetComponent<Beastron.Units.DroneFlight>(out var drone))
            {
                string d = $" low {low:F3} {lowest} belly {belly:F3} lift {drone.Lift:F2} power {drone.Power:F2} tilts {string.Join("/", System.Array.ConvertAll(drone.Rotors, r => r.tilt.ToString("F0")))} guns {drone.Guns[0].yaw:F1}/{drone.Guns[0].pitch:F1} {drone.Guns[1].yaw:F1}/{drone.Guns[1].pitch:F1} up {drone.Body.up.y:F2} shots {drone.Shots}";
                if (drone.target != null) for (int g = 0; g < 2; g++) d += $" off {Vector3.Cross(drone.Direction(g), drone.target.position - drone.Muzzle(g)).magnitude:F3}";
                return d;
            }
            if (m.TryGetComponent<Beastron.Units.TotemPole>(out var totem))
            {
                string t = $" low {low:F3} {lowest} yaw {totem.Yaw:F0} charge {totem.Charge:F2} fold {totem.Fold:F2} shots {totem.Shots} pulses {totem.Pulses}";
                if (totem.target != null) t += $" off {Vector3.Angle(Vector3.ProjectOnPlane(totem.Direction, Vector3.up), Vector3.ProjectOnPlane(totem.target.position - m.transform.position, Vector3.up)):F1}";
                return t;
            }
            if (m.TryGetComponent<Beastron.Units.ReactorCore>(out var core))
                return $" low {low:F3} {lowest} swell {core.Swell:F3} charge {core.Charge:F2} fold {core.Fold:F2} shots {core.Shots} muzzle {m.transform.InverseTransformPoint(core.Muzzle):F2}";
            if (m.TryGetComponent<Beastron.Units.SpiritAltar>(out var altar))
            {
                string t = $" low {low:F3} {lowest} yaw {altar.Yaw:F0} tusk {altar.Lean:F1} charge {altar.Charge:F2} fold {altar.Fold:F2} shots {altar.Shots} muzzle {m.transform.InverseTransformPoint(altar.Muzzle):F2}";
                if (altar.target != null) t += $" off {Vector3.Angle(Vector3.ProjectOnPlane(altar.Direction, Vector3.up), Vector3.ProjectOnPlane(altar.target.position - m.transform.position, Vector3.up)):F1}";
                return t;
            }
            if (m.TryGetComponent<Beastron.Units.HangarBay>(out var hangar))
                return $" low {low:F3} {lowest} fold {hangar.Fold:F2} ready {(hangar.Ready ? 1 : 0)} power {hangar.Power:F2} launches {hangar.Launches} drone {m.transform.InverseTransformPoint(hangar.Drone.position):F2} size {hangar.Drone.lossyScale.y / m.transform.lossyScale.y:F2}";
            if (m.TryGetComponent<Beastron.Units.WatchTower>(out var watch))
                return $" low {low:F3} {lowest} lean {watch.Lean:F1} fold {watch.Fold:F2} shots {watch.Shots} muzzle {m.transform.InverseTransformPoint(watch.Muzzle):F2} aim {watch.AimError:F1}";
            if (m.TryGetComponent<Beastron.Units.TowerGun>(out var tower))
            {
                string t = $" low {low:F3} {lowest} yaw {tower.Yaw:F0} pitch {tower.Pitch:F1} slide {tower.Slide:F2} charge {tower.Charge:F2} fold {tower.Fold:F2} shots {tower.Shots}";
                if (tower.target != null) t += $" off {Vector3.Cross(tower.Direction, tower.target.position - tower.Muzzle).magnitude:F3}";
                return t;
            }
            foreach (var l in m.GetComponent<Beastron.Units.LegWalker>().Legs) { miss = Mathf.Max(miss, (l.foot.position - l.at).magnitude); feet += l.swing < 1f ? "^" : "_"; }
            var arms = m.GetComponent<Beastron.Units.RepairArms>(); string s = $" low {low:F3} {lowest} belly {belly:F3} miss {miss:F3} feet {feet}";
            if (m.TryGetComponent<Beastron.Units.ScrapCannon>(out var sc)) s += $" yaw {sc.Yaw:F0} pitch {sc.Pitch:F1} shots {sc.Shots} off {sc.Off:F2}";
            if (m.TryGetComponent<Beastron.Units.ScrapRam>(out var sr)) s += $" strikes {sr.Strikes} tip {m.transform.InverseTransformPoint(sr.Tip):F2}";
            if (m.TryGetComponent<Beastron.Units.WalkerGuns>(out var wg)) s += $" yaw {wg.Yaw:F0} spin {wg.Spin:F2} shots {wg.Shots} missiles {wg.Missiles} off {wg.Off:F1}";
            if (arms != null && arms.repairing) s += $" weld {(arms.TorchTip - m.transform.TransformPoint(arms.weldPoint)).magnitude:F3} hold {(arms.ClawTip - m.transform.TransformPoint(arms.holdPoint)).magnitude:F3}";
            var stab = m.GetComponent<Beastron.Units.LegStab>();
            if (m.TryGetComponent<Beastron.Units.RailTurret>(out var gun))
            {
                s += $" yaw {gun.Yaw:F0} pitch {gun.Pitch:F1} slide {gun.Slide:F2} charge {gun.Charge:F2} fold {gun.Fold:F2} shots {gun.Shots}";
                if (gun.target != null) s += $" off {Vector3.Cross(gun.Direction, gun.target.position - gun.Muzzle).magnitude:F3}";     // how far the line of fire passes the target
            }
            if (stab != null && stab.attacking) s += $" stab {stab.Miss(0):F3} {stab.Miss(1):F3}";
            return s;
        }

        // how fast the belt links lying on the ground slide along the track, in m/s; 0 = the belts roll
        static float slip; static Vector3[] links; static int linkFrame;
        static void MeasureSlip(Beastron.Units.TrackDrive d)
        {
            if (Time.frameCount == linkFrame) return;
            var all = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.SelectMany(d.Belts, b => b.links)); var now = System.Array.ConvertAll(all, t => t.position);
            if (links != null && links.Length == now.Length && Time.frameCount == linkFrame + 1 && d.slip == 0f && d.machineOffset == Vector3.zero)
                for (int i = 0; i < now.Length; i++)
                {
                    Vector3 local = d.transform.InverseTransformPoint(now[i]);
                    if (local.y < 0.06f && Mathf.Abs(local.z) < 0.35f) slip = Mathf.Max(slip, Mathf.Abs(Vector3.Dot(now[i] - links[i], d.transform.forward)) / Time.deltaTime);
                }
            links = now; linkFrame = Time.frameCount;
        }

        /// <summary>Other camera places than the usual two, in unit heights from the middle of the machine and turning with it.</summary>
        public static Vector3[] Views;
        /// <summary>Moves the point the cameras look at, in metres.</summary>
        public static Vector3 Focus;
        /// <summary>The cameras look at this instead of the unit, e.g. at the archer of a tower.</summary>
        public static Transform Follow;

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            var tank = Object.FindFirstObjectByType<Beastron.Units.TrackDrive>(); if (tank != null) MeasureSlip(tank);
            int f = Time.frameCount - start;
            if (f > 0 && f % every == 0 && f / every > shots)
            {
                shots = f / every;
                Vector3 c;
                var machine = Object.FindFirstObjectByType<Beastron.Dev.MachineDemo>();
                if (machine != null)    // moved by scripts, no Animator
                {
                    log.Append(shots + " " + machine.State + MeasureMachine(machine) + "\n");
                    c = tank != null ? tank.transform.position + Vector3.up * 0.6f : machine.TryGetComponent<Beastron.Units.RailTurret>(out _) ? machine.transform.position + Vector3.up * 1.4f : machine.GetComponent<Beastron.Units.IMachine>().Body.position;
                }
                else
                {
                    var an = Object.FindFirstObjectByType<Animator>();
                    var clips = an.GetCurrentAnimatorClipInfo(0);
                    log.Append(shots + " " + (clips.Length > 0 ? clips[0].clip.name : "") + Measure(an) + "\n");
                    c = an.GetBoneTransform(HumanBodyBones.Hips).position;
                }
                if (Follow != null) c = Follow.position;
                c += Focus; var cam = Camera.main;
                for (int k = 0; k < 2; k++)
                {
                    cam.transform.position = c + (k == 0 ? new Vector3(0.6f, 0.25f, -1.15f) : new Vector3(-0.9f, 0.25f, 0.9f)) * size;
                    if (Views != null && machine != null) cam.transform.position = c + machine.transform.rotation * Views[k] * size;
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
