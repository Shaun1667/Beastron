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
    /// Bones: "Body", per leg "[Left|Right]Thigh..." with shin and foot below it; optional repair arms ("LeftArmMount", "Claw", "Torch", "Finger1"...),
    /// or "Head" and "Abdomen" for a spider that stabs with its front legs,
    /// or "Yaw", "Head" and "LeftBarrel"/"RightBarrel" for a turret that stands on its legs.
    /// A tank has no legs but "Chassis" and belt links "LeftBelt00"... (see track_belt.py), and may have "Boom", "Drill" and "Cupola".
    /// A two-legged walker has one "LeftThigh" chain, "Torso", "LeftGun" with "LeftBarrel" and "LeftPod" (and Right).
    /// A totem has "Bear", "Wolf", "Ram", "BandLow", "BandMid", "LeftHorn" and "LeftCharm1".
    /// A drone has "LeftRotorFront" and "LeftBladeFront" (and Right, Back), "LeftGun" with "LeftBarrel", and "Eye".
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

            if (bones.ContainsKey("LeftBelt00")) { Tank(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            if (bones.ContainsKey("Ram") && bones.ContainsKey("BandLow")) { Totem(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            if (bones.ContainsKey("Yaw") && bones.ContainsKey("Barrel") && !bones.Keys.Any(k => k.Contains("Thigh"))) { Tower(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            if (bones.ContainsKey("Skull") && bones.ContainsKey("BannerFront1")) { Watch(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            if (bones.ContainsKey("Reactor") && bones.ContainsKey("PylonFrontLeft")) { Core(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            if (bones.ContainsKey("Eagle") && bones.ContainsKey("Tusk1")) { Altar(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            if (bones.ContainsKey("Ramp") && bones.ContainsKey("Radar")) { Hangar(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            if (bones.ContainsKey("LeftRotorFront")) { Drone(go, bones, log); return Save(go, prefabPath, scenePath, log); }
            var walker = go.AddComponent<LegWalker>(); var legs = new List<LegWalker.Leg>();
            // neighbouring legs step in turn, the ones opposite each other in different groups: diagonal pairs with four legs, tripods with six
            foreach (var side in new[] { "Left", "Right" })
            {
                int i = side == "Left" ? 0 : 1;
                foreach (var thigh in bones.Values.Where(b => b.name.StartsWith(side + "Thigh")).OrderByDescending(b => b.position.z))
                    legs.Add(new LegWalker.Leg { thigh = thigh, shin = thigh.GetChild(0), foot = thigh.GetChild(0).GetChild(0), group = i++ % 2 });
            }
            walker.biped = legs.Count == 2;
            walker.CaptureRest(bones["Body"], legs.ToArray());
            foreach (var l in legs)
            {
                Vector3 low = Vector3.up * 1000f;
                foreach (var v in Vertices(go, l.foot)) if (v.y < low.y) low = v;
                l.tip = go.transform.InverseTransformPoint(low) - l.ankle;
            }
            walker.drop = Vertices(go, bones["Body"]).Min(v => v.y) - 0.02f;
            log.AppendLine("legs " + string.Join(", ", legs.Select(l => $"{l.thigh.name}>{l.shin.name}>{l.foot.name} group {l.group}")));

            if (bones.ContainsKey("Torch") && bones.ContainsKey("Claw"))
            {
                RepairArms.Arm A(string side, string tool) => new RepairArms.Arm { mount = bones[side + "ArmMount"], upper = bones[side + "UpperArm"], fore = bones[side + "Forearm"], tool = bones[tool] };
                var fingers = bones.Values.Where(b => b.name.StartsWith("Finger")).OrderBy(b => b.name).ToArray();
                go.AddComponent<RepairArms>().CaptureRest(walker, A("Left", "Claw"), 0.31f, A("Right", "Torch"), Reach(go, bones["Torch"]), fingers, bones["Eye"], bones["Radar"]);
                log.AppendLine($"repair arms, {fingers.Length} fingers, torch {Reach(go, bones["Torch"]):F3} m");
            }
            if (bones.ContainsKey("Head") && bones.ContainsKey("Abdomen"))
            {
                walker.stride = 0.42f; walker.lift = 0.2f; walker.splay = 0.2f; walker.footLean = -28f; walker.deadLean = new Vector3(1.5f, 0f, -2f); walker.dropTime = 0.7f;
                go.AddComponent<LegStab>().CaptureRest(walker, bones["Head"], bones["Abdomen"]);
                log.AppendLine($"spider, drop {walker.drop:F3}");
            }
            if (bones.ContainsKey("Cannon") && bones.ContainsKey("CannonBarrel"))       // scrap bot with the Titan's shoulder cannon
            {
                var barrel = bones["CannonBarrel"]; var v = Vertices(go, barrel).ToArray(); float end = v.Max(p => p.z); var rim = v.Where(p => p.z > end - 0.01f).ToArray();
                var muzzle = new Vector3((rim.Min(p => p.x) + rim.Max(p => p.x)) / 2f, (rim.Min(p => p.y) + rim.Max(p => p.y)) / 2f, end);
                go.AddComponent<ScrapCannon>().CaptureRest(walker, bones["Cannon"], barrel, muzzle);
                log.AppendLine($"scrap cannon, muzzle {muzzle:F3}");
            }
            if (bones.ContainsKey("Head") && !bones.ContainsKey("Abdomen") && legs.Count == 2 && !bones.ContainsKey("Yaw"))       // scrap bot with the Titan's head
            {
                var tip = Vertices(go, bones["Head"]).OrderByDescending(p => p.z).First();
                go.AddComponent<ScrapRam>().CaptureRest(walker, bones["Head"], tip);
                log.AppendLine($"scrap ram, tip {tip:F3}");
            }
            if (bones.ContainsKey("Torso") && bones.ContainsKey("LeftGun"))
            {
                walker.stride = 0.5f; walker.lift = 0.14f; walker.minStepTime = 0.3f; walker.maxStepTime = 0.5f; walker.hitScale = 0.45f; walker.breathing = 0.004f;
                walker.drop = 0.66f; walker.splay = 0.08f; walker.dropTime = 0.8f; walker.deadLean = new Vector3(9f, 0f, 4f);
                var barrels = new[] { bones["LeftBarrel"], bones["RightBarrel"] };
                var muzzles = barrels.Select(b => new Vector3(b.position.x, b.position.y, Vertices(go, b).Max(v => v.z))).ToArray();
                go.AddComponent<WalkerGuns>().CaptureRest(bones["Torso"], new[] { bones["LeftGun"], bones["RightGun"] }, barrels, muzzles, new[] { bones["LeftPod"], bones["RightPod"] });
                log.AppendLine($"biped walker, muzzles {muzzles[0]} {muzzles[1]}");
            }
            if (bones.ContainsKey("Yaw") && bones.ContainsKey("LeftBarrel"))
            {
                walker.splay = 0.145f; walker.dropTime = 0.7f; walker.deadLean = new Vector3(2f, 0f, -3f); walker.breathing = 0.0015f; walker.hitScale = 0.4f;
                var barrels = new[] { bones["LeftBarrel"], bones["RightBarrel"] };
                var muzzles = barrels.Select(b => new Vector3(b.position.x, b.position.y, Vertices(go, b).Max(v => v.z))).ToArray();
                go.AddComponent<RailTurret>().CaptureRest(walker, bones["Yaw"], bones["Head"], barrels, muzzles);
                log.AppendLine($"rail turret, drop {walker.drop:F3}, muzzles {muzzles[0]} {muzzles[1]}");
            }
            return Save(go, prefabPath, scenePath, log);
        }

        static void Tank(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            var drive = go.AddComponent<TrackDrive>();
            Transform[] Links(string side) => bones.Values.Where(b => b.name.StartsWith(side + "Belt")).OrderBy(b => b.name).ToArray();
            drive.CaptureRest(bones["Chassis"], bones["Body"], Links("Left"), Links("Right"));
            log.AppendLine($"belts {drive.Belts[0].links.Length} + {drive.Belts[1].links.Length} links, step {drive.Belts[0].step:F4} m, at {drive.Belts[0].side:F2} and {drive.Belts[1].side:F2}");
            if (!bones.ContainsKey("Drill")) return;
            var tip = Vertices(go, bones["Drill"]).OrderByDescending(v => v.z).First();
            go.AddComponent<DrillRam>().CaptureRest(drive, bones["Boom"], bones["Drill"], bones["Cupola"], bones.Values.Where(b => b.name.Contains("Exhaust")).ToArray(), tip);
            log.AppendLine($"drill, point at {tip}");
        }

        static void Tower(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            var tips = Vertices(go, bones["Barrel"]).ToArray(); float front = tips.Max(v => v.z);
            Vector3 muzzle = Vector3.zero; int n = 0; foreach (var v in tips) if (v.z > front - 0.03f) { muzzle += v; n++; }
            muzzle /= n; muzzle.x = go.transform.position.x;
            go.AddComponent<TowerGun>().CaptureRest(bones["Body"], bones["Yaw"], bones["Head"], bones["Barrel"], muzzle);
            log.AppendLine($"tower, muzzle {muzzle:F2}");
        }

        static void Core(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            Vector3 tip = Vertices(go, bones["Antenna"]).OrderByDescending(v => v.y).First();
            var pylons = new[] { "PylonFrontLeft", "PylonFrontRight", "PylonBackRight", "PylonBackLeft" }.Select(n => bones[n]).ToArray();   // round the reactor, the order they pump in
            go.AddComponent<ReactorCore>().CaptureRest(bones["Body"], bones["Reactor"], bones["Antenna"], pylons, tip);
            log.AppendLine($"core, {pylons.Length} pylons, antenna tip {tip:F2}");
        }

        static void Altar(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            var chains = bones.Values.Where(b => b.name.StartsWith("Banner") && b.name.EndsWith("1")).OrderBy(b => b.name).Select(b =>
            {
                var c = b.gameObject.AddComponent<SpringChain>();      // cloth on a rail: soft, heavy, well damped
                c.stiffness = 30f; c.damping = 2.5f; c.settle = 6f; c.gravity = 6f; c.falloff = 0.8f; c.maxAngle = 32f; return c;
            }).ToArray();
            var head = Vertices(go, bones["Eagle"]).Where(v => Mathf.Abs(v.x - go.transform.position.x) < 0.2f).ToArray(); float front = head.Max(v => v.z);
            Vector3 beak = Vector3.zero; int n = 0; foreach (var v in head) if (v.z > front - 0.03f) { beak += v; n++; }
            beak /= n;
            var tusks = bones.Values.Where(b => b.name.StartsWith("Tusk")).OrderBy(b => b.name).ToArray();
            go.AddComponent<SpiritAltar>().CaptureRest(bones["Body"], bones["Pole"], bones["Eagle"], tusks, chains, beak);
            log.AppendLine($"altar, {tusks.Length} tusks, {chains.Length} banners, beak {beak:F2}");
        }

        static void Hangar(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            var feet = bones.Values.Where(b => b.name.StartsWith("Foot")).OrderBy(b => b.name).ToArray();
            var blades = new[] { "BladeFrontLeft", "BladeFrontRight", "BladeBackRight", "BladeBackLeft" }.Select(n => bones[n]).ToArray();   // neighbours turn against each other
            go.AddComponent<HangarBay>().CaptureRest(bones["Body"], bones["Ramp"], bones["Radar"], bones["Drone"], feet, blades);
            log.AppendLine($"hangar, {feet.Length} feet, {blades.Length} blades");
        }

        static void Watch(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            var chains = bones.Values.Where(b => b.name.StartsWith("Banner") && b.name.EndsWith("1")).OrderBy(b => b.name).Select(b =>
            {
                var c = b.gameObject.AddComponent<SpringChain>();      // cloth on a rail: soft, heavy, well damped
                c.stiffness = 30f; c.damping = 2.5f; c.settle = 6f; c.gravity = 6f; c.falloff = 0.8f; c.maxAngle = 32f; return c;
            }).ToArray();
            var top = bones["Top"]; var platform = Vertices(go, top).ToArray(); float floor = platform.Min(v => v.y), roof = platform.Max(v => v.y);
            Vector3 perch = new Vector3(go.transform.position.x, Mathf.Lerp(floor, roof, 0.5f), go.transform.position.z);
            go.AddComponent<WatchTower>().CaptureRest(bones["Body"], bones["Frame"], top, bones["Skull"], chains, perch, 0.75f);
            log.AppendLine($"watchtower, {chains.Length} banners, perch {perch:F2}");

            // the archer: the rabbit with its bow, small enough to stand under the roof and shoot over the rail
            var rabbit = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Beastron/Art/Beast/Units/Rabbit/Prefabs/Rabbit.prefab");
            if (rabbit == null) return;
            float stand = Vertices(go, top).Where(v => Mathf.Abs(v.x - go.transform.position.x) < 0.45f && Mathf.Abs(v.z - go.transform.position.z) < 0.45f && v.y < Mathf.Lerp(floor, roof, 0.3f)).Max(v => v.y);
            var archer = (GameObject)PrefabUtility.InstantiatePrefab(rabbit); archer.name = "Archer";
            // seen small and from far: a low-poly copy of the rabbit's meshes is enough (swapped before it is moved and scaled: cloth is fitted at full size)
            if (System.IO.File.Exists(ArcherMesh)) log.AppendLine(LowMesh.Apply(archer, ArcherMesh));
            archer.transform.SetParent(top, true); archer.transform.SetPositionAndRotation(new Vector3(go.transform.position.x, stand, go.transform.position.z), go.transform.rotation);
            archer.transform.localScale = Vector3.one * (ArcherScale / top.lossyScale.x);
            var animator = archer.GetComponent<Animator>(); animator.runtimeAnimatorController = ArcherController(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(go)))).Replace('\\', '/') + "/Animations/BeastTower_Archer.controller", 1.1f);
            animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            go.GetComponent<WatchTower>().SetArcher(animator, archer.GetComponentInChildren<HeldBow>().transform);
            log.AppendLine($"archer on the floor at {stand:F2}, scale {ArcherScale}");
            log.AppendLine(log2);
        }

        public static float ArcherScale = 0.62f;
        public static string ArcherMesh = "Assets/Beastron/Art/Beast/Units/Rabbit/Mesh/BST_BS_UNIT_Rabbit_Low.fbx";

        // idle, and on the trigger "Shoot" a draw and release that fit into the time between two shots; "Dead" drops it
        static RuntimeAnimatorController ArcherController(string path, float interval)
        {
            var all = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Beastron/Art/Shared/Animations/Mixamo" }).Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()).Where(c => !c.name.StartsWith("__preview")).GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)); AssetDatabase.Refresh();
            AssetDatabase.DeleteAsset(path);
            var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger); ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;
            var idle = sm.AddState("BowIdle"); idle.motion = all["BowIdle"]; idle.tag = UprightWeapon.StateTag;
            var draw = sm.AddState("BowDraw"); draw.motion = all["BowDraw"]; draw.tag = HeldBow.DrawTag;
            var release = sm.AddState("BowRelease"); release.motion = all["BowRelease"]; release.tag = HeldBow.ReleaseTag;
            var death = sm.AddState("BowDeathBackward"); death.motion = all["BowDeathBackward"]; death.tag = ShieldGuard.LooseTag;
            float speed = Mathf.Max(1f, (all["BowDraw"].length + all["BowRelease"].length * 0.7f + 0.15f) / (interval * 0.92f)); draw.speed = release.speed = speed;
            var t = idle.AddTransition(draw); t.hasExitTime = false; t.hasFixedDuration = true; t.duration = 0.12f; t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Shoot");
            t = draw.AddTransition(release); t.hasExitTime = true; t.exitTime = 1f; t.hasFixedDuration = true; t.duration = 0.03f;
            t = release.AddTransition(draw); t.hasExitTime = true; t.exitTime = 0.7f; t.hasFixedDuration = true; t.duration = 0.12f; t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Shoot");
            t = release.AddTransition(idle); t.hasExitTime = true; t.exitTime = 0.9f; t.hasFixedDuration = true; t.duration = 0.2f;
            t = sm.AddAnyStateTransition(death); t.hasExitTime = false; t.hasFixedDuration = true; t.duration = 0.15f; t.canTransitionToSelf = false; t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Dead");
            t = death.AddTransition(idle); t.hasExitTime = false; t.hasFixedDuration = true; t.duration = 0.1f; t.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0f, "Dead");
            sm.defaultState = idle; EditorUtility.SetDirty(ctrl);
            log2 = $"archer clips: draw {all["BowDraw"].length:F2} s, release {all["BowRelease"].length:F2} s, speed {speed:F2}";
            return ctrl;
        }
        static string log2;

        static void Totem(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            var ram = bones["Ram"]; var horns = new[] { bones["LeftHorn"], bones["RightHorn"] };
            var gem = Vertices(go, ram).OrderByDescending(v => v.z).First();        // the gem sticks out furthest
            Vector3[] Hull(Transform joint, params Transform[] parts)
            {
                var all = parts.SelectMany(b => Vertices(go, b)).Select(p => go.transform.InverseTransformPoint(p) - go.transform.InverseTransformPoint(joint.position)).ToArray(); var far = new HashSet<Vector3>();
                for (int e = -90; e <= 90; e += 15) for (int a = 0; a < 360; a += 15)
                {
                    Vector3 d = Quaternion.Euler(-e, a, 0f) * Vector3.forward, best = all[0]; float most = float.MinValue;
                    foreach (var p in all) { float k = Vector3.Dot(p, d); if (k > most) { most = k; best = p; } }
                    far.Add(best);
                }
                return far.ToArray();
            }
            var wolfHull = Hull(bones["Wolf"], bones["Wolf"]); var ramHull = Hull(ram, ram, horns[0], horns[1]);
            go.AddComponent<TotemPole>().CaptureRest(bones["Body"], new[] { bones["Bear"], bones["Wolf"], ram }, horns, new[] { bones["BandLow"], bones["BandMid"] }, gem, wolfHull, ramHull);
            foreach (var side in new[] { "Left", "Right" })
            {
                var c = bones[side + "Charm1"].gameObject.AddComponent<SpringChain>();      // hangs loosely: gravity does most of the work
                c.stiffness = 12f; c.damping = 1.6f; c.gravity = 9.8f; c.falloff = 1f; c.maxAngle = 75f; c.ground = go.transform; c.radius = 0.11f;
            }
            log.AppendLine($"totem, gem {gem:F2}, {wolfHull.Length} + {ramHull.Length} contact points");
        }

        static void Drone(GameObject go, Dictionary<string, Transform> bones, System.Text.StringBuilder log)
        {
            var names = new[] { "LeftRotorFront", "RightRotorFront", "LeftRotorBack", "RightRotorBack" };
            var rotors = names.Select(n => new DroneFlight.Rotor { ring = bones[n], blade = bones[n.Replace("Rotor", "Blade")] }).ToArray();
            var guns = new[] { "Left", "Right" }.Select(s => new DroneFlight.Gun { mount = bones[s + "Gun"], barrel = bones[s + "Barrel"] }).ToArray();
            var muzzles = guns.Select(g =>
            {
                var v = Vertices(go, g.barrel).ToArray(); float end = v.Max(p => p.z); var rim = v.Where(p => p.z > end - 0.01f).ToArray();
                return new Vector3((rim.Min(p => p.x) + rim.Max(p => p.x)) / 2f, (rim.Min(p => p.y) + rim.Max(p => p.y)) / 2f, end);
            }).ToArray();
            var ground = new List<DroneFlight.Contact>();
            foreach (var b in bones.Values)
            {
                var v = Vertices(go, b).ToArray(); if (v.Length == 0 || b.name.Contains("Blade")) continue;
                var far = new HashSet<Vector3>();
                for (int e = -75; e <= 45; e += 30) for (int a = 0; a < 360; a += 30) { Vector3 d = Quaternion.Euler(-e, a, 0f) * Vector3.forward; far.Add(v.OrderByDescending(p => Vector3.Dot(p, d)).First()); }
                ground.AddRange(far.Select(p => new DroneFlight.Contact { bone = b, at = b.InverseTransformPoint(p) }));
            }
            var spins = rotors.Select(r => Lifting(go, r.blade)).ToArray();
            go.AddComponent<DroneFlight>().CaptureRest(bones["Body"], bones["Eye"], rotors, spins, guns, muzzles, ground.ToArray());
            log.AppendLine($"drone, spins {string.Join(" ", spins)}, muzzles {muzzles[0]:F3} {muzzles[1]:F3}, {ground.Count} contact points");
        }

        // which way a propeller has to turn (about up) to push air down: its higher edge leads
        static float Lifting(GameObject go, Transform blade)
        {
            float sum = 0f;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.bones.Contains(blade) && r.name.Contains("Blade")))
            {
                var v = r.sharedMesh.vertices.Select(p => r.transform.TransformPoint(p)).ToArray(); var w = r.sharedMesh.boneWeights; var t = r.sharedMesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (r.bones[w[t[i]].boneIndex0] != blade) continue;
                    Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f - blade.position; c.y = 0f;
                    if (c.magnitude > 0.12f && Mathf.Abs(n.normalized.y) > 0.3f) sum -= Vector3.Dot(n, Vector3.Cross(Vector3.up, c.normalized)) * Mathf.Sign(n.y);
                }
            }
            return Mathf.Sign(sum);
        }

        static string Save(GameObject go, string prefabPath, string scenePath, System.Text.StringBuilder log)
        {
            go.AddComponent<Beastron.Dev.MachineDemo>().enabled = false;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(prefabPath));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            log.AppendLine($"prefab {prefabPath} renderers={prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length} triangles={prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => r.sharedMesh.triangles.Length / 3)}");
            if (!string.IsNullOrEmpty(scenePath)) log.AppendLine(TestScene(prefab, scenePath));
            return log.ToString();
        }

        // world position of every vertex that follows a bone (machine parts are rigid: one bone each)
        static IEnumerable<Vector3> Vertices(GameObject go, Transform bone)
        {
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var w = r.sharedMesh.boneWeights; var v = r.sharedMesh.vertices;
                for (int i = 0; i < v.Length; i++) if (r.bones[w[i].boneIndex0] == bone) yield return r.transform.TransformPoint(v[i]);
            }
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
            if (inst.GetComponent<LegStab>() != null)
            {
                var block = new GameObject("Target"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(block, scene);
                Make(PrimitiveType.Cube, "Block", block.transform, new Vector3(0f, 0.2f, 1.72f), new Vector3(0.7f, 0.4f, 0.6f));
                demo.block = block; block.SetActive(false);
            }
            if (inst.GetComponent<ScrapRam>() != null)
            {
                var block = new GameObject("Target"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(block, scene);
                Make(PrimitiveType.Cube, "Block", block.transform, new Vector3(0f, 0.6f, 0.98f), new Vector3(0.7f, 1.2f, 0.5f));
                demo.block = block; block.SetActive(false);
            }
            if (inst.GetComponent<DrillRam>() != null)
            {
                var block = new GameObject("Wall"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(block, scene);
                Make(PrimitiveType.Cube, "Block", block.transform, new Vector3(0f, 0.9f, 3.0f), new Vector3(2.4f, 1.8f, 0.6f));
                demo.block = block; block.SetActive(false);
            }
            if (inst.GetComponent<RailTurret>() != null || inst.GetComponent<TotemPole>() != null || inst.GetComponent<WalkerGuns>() != null || inst.GetComponent<ScrapCannon>() != null || inst.GetComponent<TowerGun>() != null || inst.GetComponent<WatchTower>() != null || inst.GetComponent<ReactorCore>() != null || inst.GetComponent<SpiritAltar>() != null)
            {
                GameObject Target(string name, Vector3 at)
                {
                    var g = new GameObject(name); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene);
                    Make(PrimitiveType.Cube, "Block", g.transform, at, Vector3.one * 0.6f); g.SetActive(false); return g;
                }
                demo.block = Target("GroundTarget", new Vector3(4.5f, 0.5f, 7f)); demo.airBlock = Target("AirTarget", new Vector3(-2.5f, 4.2f, 5f));
            }
            if (inst.GetComponent<DroneFlight>() != null)
            {
                GameObject Target(string name, Vector3 at)
                {
                    var g = new GameObject(name); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene);
                    Make(PrimitiveType.Cube, "Block", g.transform, at, Vector3.one * 0.5f); g.SetActive(false); return g;
                }
                demo.block = Target("GroundTarget", new Vector3(1.2f, 0.4f, 3.2f)); demo.airBlock = Target("AirTarget", new Vector3(-2f, 3.1f, 4.5f));
                demo.places = new[] { new Vector3(-2.5f, 0f, -1.4f), new Vector3(2.5f, 0f, -1.4f) };
                demo.wingmen = demo.places.Select(p =>
                {
                    var w = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); w.name = "Wingman"; w.transform.SetPositionAndRotation(inst.transform.TransformPoint(p), inst.transform.rotation);
                    Object.DestroyImmediate(w.GetComponent<Beastron.Dev.MachineDemo>()); return w.GetComponent<DroneFlight>();
                }).ToArray();
            }
            foreach (var cam in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()))
            {
                cam.transform.position = new Vector3(2.6f, 1.9f, -4.2f); cam.transform.LookAt(new Vector3(0f, 0.8f, 0f));
                if (inst.GetComponent<TotemPole>() != null) { cam.transform.position = new Vector3(3.4f, 3.2f, -6f); cam.transform.LookAt(new Vector3(0f, 1.8f, 0f)); }
                if (inst.GetComponent<TowerGun>() != null || inst.GetComponent<WatchTower>() != null) { cam.transform.position = new Vector3(4.6f, 4.4f, -8.5f); cam.transform.LookAt(new Vector3(0f, 2.3f, 0f)); }
                if (inst.GetComponent<DroneFlight>() != null) { cam.transform.position = new Vector3(4.2f, 4.4f, -6.2f); cam.transform.LookAt(new Vector3(0f, 1.8f, 0f)); }
            }
            EditorSceneManager.SaveScene(scene, scenePath); EditorSceneManager.CloseScene(scene, true);
            return "scene " + scenePath;
        }
    }
}
