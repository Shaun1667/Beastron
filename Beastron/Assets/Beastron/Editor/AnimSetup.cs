using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>Imports Mixamo clips (FBX for Unity, without skin) as Humanoid animations and builds a demo controller that plays them in a row.</summary>
    public static class AnimSetup
    {
        public const string Folder = "Assets/Beastron/Art/Shared/Animations/Mixamo";
        static readonly string[] Looping = { "Idle", "Walk", "Run" };
        /// <summary>Set before BuildDemoController: feet follow the clip on legs of other proportions, in all states.</summary>
        public static bool FootIK = false;
        /// <summary>Set before BuildDemoController: seconds the demo stays in the death pose before it starts over (for what happens to a wreck, see WreckRebuild).</summary>
        public static float DeathHold = 0f;

        /// <summary>Degrees each clip is turned so that a weapon worn as the forearm, without a wrist to correct it, points straight ahead.</summary>
        static readonly Dictionary<string, float> Turn = new Dictionary<string, float> { { "PistolIdle", -19f }, { "HandCannonFire", -13.5f } };

        /// <summary>States whose clip name contains one of these keep a held staff upright (see UprightWeapon).</summary>
        static readonly string[] Upright = { "Idle", "Walk", "Run", "ReactSmall" };

        public static string ImportClips(string[] only = null)
        {
            var log = new System.Text.StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                string name = System.IO.Path.GetFileNameWithoutExtension(path).Replace("Mixamo@", "");
                if (only != null && !only.Contains(name)) continue;
                bool loop = Looping.Any(name.Contains);
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importAnimation = true;
                var clips = imp.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = name;
                    c.loopTime = loop;
                    c.lockRootRotation = true; c.keepOriginalOrientation = true;
                    if (Turn.TryGetValue(name, out float turn)) c.rotationOffset = turn;
                    c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                    c.lockRootPositionXZ = loop; c.keepOriginalPositionXZ = true;
                }
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
                log.AppendLine($"{name}: human={(avatar != null && avatar.isValid && avatar.isHuman)} clip={(clip != null ? clip.length.ToString("F2") + "s" : "none")} loop={loop}");
            }
            return log.ToString();
        }

        /// <summary>One state per entry ("Clip" or "State=Clip"), tagged for the scripts on the prefab that pose weapons, wings and the like.</summary>
        static List<AnimatorState> AddStates(AnimatorStateMachine sm, string[] order, Dictionary<string, AnimationClip> all, string prefabPath)
        {
            var states = new List<AnimatorState>();
            bool claws = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<Beastron.Units.ClawDischarge>() != null;
            bool dish = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<Beastron.Units.DishScan>() != null;
            bool fists = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<Beastron.Units.FistGrip>() != null;
            bool charge = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<Beastron.Units.ShoulderCharge>() != null;
            bool dragon = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<Beastron.Units.DragonFlight>() != null;
            bool hammer = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponentInChildren<Beastron.Units.HeldHammer>() != null;
            var staff = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponentInChildren<Beastron.Units.UprightWeapon>(); bool spear = staff != null && staff.Spear;
            bool halo = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponentInChildren<Beastron.Units.FloatingHalo>() != null;
            foreach (var entry in order)
            {
                // "State=Clip" plays a clip a second time under another state name
                string n = entry.Contains("=") ? entry.Substring(entry.IndexOf('=') + 1) : entry, stateName = entry.Contains("=") ? entry.Substring(0, entry.IndexOf('=')) : entry;
                var s = sm.AddState(stateName); s.motion = all[n]; states.Add(s);
                if (Upright.Any(n.Contains)) s.tag = Beastron.Units.UprightWeapon.StateTag;
                if (n.Contains("Death") || n.Contains("Dying")) s.tag = Beastron.Units.ShieldGuard.LooseTag;
                if (spear && (n.Contains("MeleeAttack") || n.Contains("MagicAttack"))) s.tag = Beastron.Units.UprightWeapon.ThrustTag;
                if (spear && (n.Contains("CastSpell") || n.Contains("MagicArea"))) s.tag = Beastron.Units.UprightWeapon.StateTag;     // raised with both hands
                if (n == "BowDraw" || n == "BowOverdraw") s.tag = Beastron.Units.HeldBow.DrawTag;
                if (n == "BowRelease") s.tag = Beastron.Units.HeldBow.ReleaseTag;
                // feet go where the clip puts them, also on legs of other proportions
                if (FootIK || n.StartsWith("Rifle")) s.iKOnFeet = true;
                if (n == "PistolWalk" || n == "PistolIdle") s.tag = Beastron.Units.ArmAim.StateTag;   // only the waist turns, so that the steps stay straight
                if (n == "HandCannonFire") s.tag = Beastron.Units.SpinBarrel.FireTag;
                if (n == "MutantBreathingIdle" && stateName == n) s.tag = Beastron.Units.PodLauncher.FireTag;   // a braced stance that keeps facing ahead; only units with rocket pods react
                if (claws && (n.Contains("Magic") || n.Contains("CastSpell"))) s.tag = Beastron.Units.ClawDischarge.FireTag;
                if (dish && (n.Contains("Magic") || n.Contains("Cast"))) s.tag = Beastron.Units.DishScan.HackTag;
                if (fists && (n.Contains("Punch") || n.Contains("MeleeAttack"))) s.tag = Beastron.Units.FistGrip.FistTag;
                if (fists && n.Contains("Roaring")) s.tag = Beastron.Units.FistGrip.OpenTag;
                if (charge && n.Contains("Run")) s.tag = Beastron.Units.ShoulderCharge.StateTag;
                if (dragon && stateName == "Breath") s.tag = Beastron.Units.DragonFlight.BreathTag;     // the hover clip again: the script does the breathing; a roar clip throws the body about in the air
                if (dragon && (n.Contains("Walk") || n == "OrcIdle")) s.tag = Beastron.Units.DragonFlight.GroundTag;     // shown once on its feet, wings folded
                if (dragon && stateName == "Strike") s.tag = Beastron.Units.DragonFlight.StrikeTag;
                if (dragon && stateName.StartsWith("Ground")) s.tag = Beastron.Units.DragonFlight.GroundTag;
                if (hammer && (n == "RifleIdle" || n == "RifleWalk" || n == "RifleRun")) s.tag = Beastron.Units.HeldHammer.CarryTag;     // both hands in front of the body
                if (hammer && n == "StandingMeleeAttackDownward") s.tag = Beastron.Units.HeldHammer.SlamTag;
                if (hammer && n == "StandingMeleeAttackHorizontal") s.tag = Beastron.Units.HeldHammer.SweepTag;
                if (halo && !spear && (n.Contains("Magic") || n.Contains("CastSpell"))) s.tag = Beastron.Units.FloatingHalo.CastTag;     // the ring spins up
                if (stateName == "Explode") s.tag = Beastron.Units.SelfDestruct.StateTag;     // only a walking bomb reacts
                if (n == "RifleRaise") s.tag = Beastron.Units.HeldRifle.AimTag;
                if (n == "RifleFire") s.tag = Beastron.Units.HeldRifle.FireTag;
            }
            return states;
        }

        /// <summary>
        /// Controller for a unit in play: Idle and Move (float "Speed" above 0.1), the attack states one after another for as long as bool "Attacking" is set
        /// (their speed fitted so that <paramref name="hits"/> blows take <paramref name="interval"/> seconds each), and Death on bool "Dead".
        /// Entries as for the demo controller; the states get the same tags.
        /// </summary>
        public static AnimatorController BuildGameController(string controllerPath, string idle, string move, string[] attacks, int hits, float interval, string death, string prefabPath)
        {
            var all = AssetDatabase.FindAssets("t:Model", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()).Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(controllerPath));
            AssetDatabase.DeleteAsset(controllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float); ctrl.AddParameter("Attacking", AnimatorControllerParameterType.Bool); ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;
            var order = new[] { idle, move }.Concat(attacks).Append(death).ToArray();
            var states = AddStates(sm, order, all, prefabPath);
            AnimatorState idleState = states[0], moveState = states[1], deathState = states[states.Count - 1]; var hit = states.Skip(2).Take(attacks.Length).ToArray();
            float total = hit.Sum(s => ((AnimationClip)s.motion).length), speed = Mathf.Clamp(total / Mathf.Max(0.05f, interval * hits), 0.6f, 2.5f);
            AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float blend)
            {
                var t = from.AddTransition(to); t.hasExitTime = false; t.hasFixedDuration = true; t.duration = blend; return t;
            }
            Link(idleState, moveState, 0.15f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            Link(moveState, idleState, 0.15f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            foreach (var from in new[] { idleState, moveState }) Link(from, hit[0], 0.12f).AddCondition(AnimatorConditionMode.If, 0f, "Attacking");
            for (int i = 0; i < hit.Length; i++)
            {
                hit[i].speed = speed;
                var next = Link(hit[i], hit[(i + 1) % hit.Length], hit.Length > 1 && attacks[(i + 1) % hit.Length].EndsWith("BowRelease") ? 0.03f : 0.1f);
                next.hasExitTime = true; next.exitTime = 1f; next.AddCondition(AnimatorConditionMode.If, 0f, "Attacking");
                Link(hit[i], idleState, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Attacking");
            }
            var die = sm.AddAnyStateTransition(deathState); die.hasExitTime = false; die.hasFixedDuration = true; die.duration = 0.15f; die.canTransitionToSelf = false;
            die.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            sm.defaultState = idleState; EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>Controller that plays the given clips one after another, for checking a rig.</summary>
        public static string BuildDemoController(string controllerPath, string[] order, string prefabPath, string scenePath)
        {
            var all = AssetDatabase.FindAssets("t:Model", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()).Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(controllerPath));
            AssetDatabase.DeleteAsset(controllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var sm = ctrl.layers[0].stateMachine;
            var clipNames = order.Select(e => e.Contains("=") ? e.Substring(e.IndexOf('=') + 1) : e).ToArray();
            var states = AddStates(sm, order, all, prefabPath);
            for (int i = 0; i < states.Count; i++)
            {
                var t = states[i].AddTransition(states[(i + 1) % states.Count]);
                bool loop = all[clipNames[i]].isLooping;
                t.hasExitTime = true; t.duration = 0.25f; t.hasFixedDuration = true;
                t.exitTime = loop ? Mathf.Max(1f, Mathf.Round(2.5f / all[clipNames[i]].length)) : 0.9f;
                if (DeathHold > 0f && states[i].tag == Beastron.Units.ShieldGuard.LooseTag) t.exitTime = 1f + DeathHold / all[clipNames[i]].length;
                // an arrow is let go at once, from the fully drawn pose
                string next = clipNames[(i + 1) % states.Count];
                if (next == "BowRelease" || next == "BowOverdraw") { t.exitTime = 1f; t.duration = next == "BowRelease" ? 0.03f : 0.1f; }
                // aim, shot and lowering follow each other from the held pose
                if (next == "RifleFire" || next == "RifleLower") { t.exitTime = 1f; t.duration = 0.08f; }
            }
            sm.defaultState = states[0];

            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            var anim = prefab.GetComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
            PrefabUtility.UnloadPrefabContents(prefab);

            if (!string.IsNullOrEmpty(scenePath))
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                foreach (var m in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Beastron.Dev.RigTestMotion>(true))) m.enabled = false;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }
            return $"controller {controllerPath} states={states.Count} total={clipNames.Sum(n => all[n].length):F1}s";
        }
    }
}
