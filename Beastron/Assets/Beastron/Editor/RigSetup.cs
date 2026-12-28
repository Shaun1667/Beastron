using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>
    /// Turns a rigged unit FBX (exported by SourceArt/Blender/scripts/rig/rig_humanoid.py) into a prefab:
    /// Humanoid avatar, shared material, and a Cloth component on every part that carries the "Cloth" vertex colour
    /// (red = how far the vertex may move; 0 = pinned).
    /// </summary>
    public static class RigSetup
    {
        public const float MaxClothDistance = 0.6f;
        /// <summary>Collider radii are tuned for the Bear (scale 1); slimmer units pass a smaller scale.</summary>
        public static float ColliderScale = 1f;
        /// <summary>The wings are the arms (wyvern, bat): skin wings without feathers on a lighter body.</summary>
        public static bool ArmWings;
        /// <summary>A dragon on four legs: its arms are forelegs, clips for a person do not fit (see QuadBody).</summary>
        public static bool Quadruped;
        /// <summary>Same for the torso alone, for slim units; 0 = use ColliderScale.</summary>
        public static float TorsoScale = 0f;
        /// <summary>Stiffer, more damped cloth with a finer solver step, for narrow panels that crumple in fast clips.</summary>
        public static bool CalmCloth = false;
        /// <summary>Long animal feet under a high ankle: keeps the soles (and a fallen body and its tail) on the ground for units whose weapon has no bone of its own.</summary>
        public static bool LongFeet = false;
        /// <summary>Above 0: broad feet; the ankles are kept at least this share of their bind-pose distance apart (WideStance).</summary>
        public static float WideStance = 0f;
        /// <summary>Feet that are tall blocks under a high ankle: the body is lifted until the ankles are as high as in the bind pose, instead of turning the feet out of the ground (needs LongFeet).</summary>
        public static bool TallFeet = false;
        /// <summary>Test switch: a walking bomb gets ArmClear.</summary>
        public static bool ClearArms = true;
        /// <summary>For a shield on the arm of a unit with a thick torso: centre (unit space) and radius (w) of a ball for the torso, which shield and forearms stay out of (the shield also out of pelvis, head and legs, sized after it); the shield also follows the arm more. w = 0: not used.</summary>
        public static Vector4 Torso = Vector4.zero;

        /// <summary>For a fan-shaped tail (bones Tail1, Tail2) worn under a robe: half its width at the tip. Bars across the tail then hold the cloth off it, and it swings less.</summary>
        public static float CoveredTail = 0f;

        /// <summary>Creates M_&lt;unit&gt; in &lt;unitFolder&gt;/Materials from a template material and the unit's three textures, copying the template textures' import settings.</summary>
        public static string SetupMaterial(string unit, string unitFolder, string templateMatPath)
        {
            var template = AssetDatabase.LoadAssetAtPath<Material>(templateMatPath);
            string matPath = $"{unitFolder}/Materials/M_{unit}.mat";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(matPath));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(template); AssetDatabase.CreateAsset(mat, matPath); }
            var slots = new[] { ("_BaseMap", "color"), ("_BumpMap", "normal"), ("_MetallicGlossMap", "mask"), ("_OcclusionMap", "mask") };
            foreach (var (prop, kind) in slots)
            {
                string texPath = $"{unitFolder}/Textures/T_{unit}_{kind}.png";
                var src = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(template.GetTexture(prop)));
                var dst = (TextureImporter)AssetImporter.GetAtPath(texPath);
                if (dst == null) return "missing texture " + texPath;
                var set = new TextureImporterSettings(); src.ReadTextureSettings(set); dst.SetTextureSettings(set);
                dst.maxTextureSize = src.maxTextureSize; dst.textureCompression = src.textureCompression;
                dst.SetPlatformTextureSettings(src.GetPlatformTextureSettings("Standalone"));
                dst.SaveAndReimport();
                mat.SetTexture(prop, AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            }
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mat.GetTexture("_BaseMap"));
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
            return "material " + matPath;
        }

        /// <summary>Sets how far each particle of a cloth may move: the red vertex colour of the mesh times <see cref="MaxClothDistance"/>. The unit must be in its bind pose.</summary>
        public static string FitCloth(Cloth cloth, SkinnedMeshRenderer smr)
        {
            var mesh = smr.sharedMesh; var colors = mesh.colors;
            var byPos = new Dictionary<Vector3Int, float>();
            var verts = mesh.vertices;
            // Cloth.vertices are expressed in the root bone's space; the instance is still in its bind pose here.
            var root = smr.rootBone != null ? smr.rootBone : smr.transform;
            var toCloth = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            for (int i = 0; i < verts.Length; i++)
            {
                var k = Key(toCloth.MultiplyPoint3x4(verts[i]));
                if (!byPos.TryGetValue(k, out float f) || colors[i].r < f) byPos[k] = colors[i].r;
            }
            var cv = cloth.vertices;
            var co = new ClothSkinningCoefficient[cv.Length];
            int pinned = 0, missed = 0;
            for (int i = 0; i < cv.Length; i++)
            {
                if (!byPos.TryGetValue(Key(cv[i]), out float f))
                {
                    // rounding put the two copies in different cells: take the closest mesh vertex
                    missed++;
                    float best = float.MaxValue;
                    for (int j = 0; j < verts.Length; j++)
                    {
                        float d = (toCloth.MultiplyPoint3x4(verts[j]) - cv[i]).sqrMagnitude;
                        if (d < best) { best = d; f = colors[j].r; }
                    }
                }
                co[i].maxDistance = f * MaxClothDistance;
                co[i].collisionSphereDistance = float.MaxValue;
                if (f <= 0f) pinned++;
            }
            cloth.coefficients = co;
            return $"cloth {smr.name}: {cv.Length} particles, {pinned} pinned, {missed} matched by distance, mesh verts {verts.Length}";
        }

        public static string Setup(string fbxPath, string prefabPath, string scenePath)
        {
            var log = new System.Text.StringBuilder();
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.importBlendShapes = false;
            imp.isReadable = true; // Cloth setup reads vertex colours
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
            imp.SaveAndReimport();
            MapMissingBones(imp, fbxPath, log);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Avatar>().FirstOrDefault();
            log.AppendLine($"avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman}");

            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
            var animator = go.GetComponent<Animator>();
            var colliders = BuildColliders(animator, log);

            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = smr.sharedMesh;
                var colors = mesh.colors;
                smr.updateWhenOffscreen = true;
                if (colors.Length == 0) continue;
                var cloth = smr.gameObject.AddComponent<Cloth>();
                string fitted = FitCloth(cloth, smr);
                cloth.capsuleColliders = colliders;
                cloth.stretchingStiffness = 0.9f;
                cloth.bendingStiffness = 0.6f;
                cloth.damping = 0.25f;
                if (CalmCloth) { cloth.stretchingStiffness = 1f; cloth.bendingStiffness = 0.95f; cloth.damping = 0.4f; cloth.clothSolverFrequency = 240f; }
                cloth.friction = 0.3f;
                cloth.worldVelocityScale = 0.5f;
                cloth.worldAccelerationScale = 0.5f;
                cloth.useGravity = true;
                log.AppendLine(fitted);
            }

            // robots have no cloth: drop the colliders that only cloth uses
            if (go.GetComponentInChildren<Cloth>() == null)
                foreach (var c in colliders) Object.DestroyImmediate(c.gameObject);

            // extra bone chains (tails): a bone named <Prefix>1 that is not part of the humanoid skeleton gets a SpringChain
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (!t.name.EndsWith("1") || t.parent == null || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                string prefix = t.name.Substring(0, t.name.Length - 1);
                if (t.childCount == 0 || t.GetChild(0).name != prefix + "2") continue;
                if (char.IsDigit(prefix[prefix.Length - 1])) continue;   // the 11th bone of a long chain, not the start of one
                if (prefix == "Flail") continue;     // see below
                if (prefix == "Hose")   // fixed at both ends: from the tanks to the weapon arm
                {
                    t.gameObject.AddComponent<Beastron.Units.HoseBetween>().CaptureRest(animator.GetBoneTransform(HumanBodyBones.RightLowerArm));
                    log.AppendLine($"hose {t.name} from {t.parent.name}");
                    continue;
                }
                var chain = t.gameObject.AddComponent<Beastron.Units.SpringChain>();
                if (prefix.StartsWith("Ear")) { chain.stiffness = 500f; chain.damping = 14f; chain.gravity = 0f; chain.maxAngle = 12f; } // stand by themselves, only twitch
                if (prefix == "Tail" && CoveredTail > 0f) { chain.stiffness = 400f; chain.damping = 14f; chain.gravity = 0f; chain.maxAngle = 6f; }
                if (prefix == "Trunk") { chain.stiffness = 160f; chain.damping = 6f; chain.gravity = 0f; chain.falloff = 0.8f; chain.maxAngle = 14f; chain.ground = go.transform; chain.radius = 0.08f; } // heavy, hangs close in front of the chest
                log.AppendLine($"spring chain {t.name} under {t.parent.name}");
            }

            // a staff with its own bone under the hand is held upright outside attacks
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Staff" || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                t.gameObject.AddComponent<Beastron.Units.UprightWeapon>().CaptureRest(animator);
                log.AppendLine($"upright weapon {t.name} under {t.parent.name}");
            }

            // a ring with its own bone hovers and turns
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Halo" || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                t.gameObject.AddComponent<Beastron.Units.FloatingHalo>().CaptureRest(animator);
                log.AppendLine($"floating halo {t.name} under {t.parent.name}");
            }

            var weapons = new System.Collections.Generic.List<Transform>();     // left out when the body is fitted to the ground
            // a tower shield with its own bone under the hand stays in front of the unit
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Shield" || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                var guard = t.gameObject.AddComponent<Beastron.Units.ShieldGuard>(); guard.CaptureRest(animator);
                if (Torso.w > 0f)
                {
                    Vector3 middle = animator.GetBoneTransform(HumanBodyBones.UpperChest).InverseTransformPoint(go.transform.TransformPoint(Torso));
                    var balls = new System.Collections.Generic.List<Beastron.Units.ShieldGuard.Ball>();
                    void Ball(HumanBodyBones bone, Vector3 at, float r) { var b = animator.GetBoneTransform(bone); balls.Add(new Beastron.Units.ShieldGuard.Ball { bone = b, center = b.InverseTransformPoint(at), radius = r * Torso.w }); }
                    Vector3 P(HumanBodyBones bone) => animator.GetBoneTransform(bone).position;
                    Ball(HumanBodyBones.UpperChest, go.transform.TransformPoint(Torso), 1f);
                    Ball(HumanBodyBones.Hips, P(HumanBodyBones.Hips), 0.85f);
                    Ball(HumanBodyBones.Head, P(HumanBodyBones.Head) + (go.transform.up + go.transform.forward) * 0.1f, 0.56f);
                    foreach (var (up, low, foot) in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot) })
                    {
                        Ball(up, Vector3.Lerp(P(up), P(low), 0.5f), 0.4f); Ball(low, P(low), 0.38f); Ball(low, Vector3.Lerp(P(low), P(foot), 0.5f), 0.32f);
                    }
                    guard.body = balls.ToArray(); guard.steadyFreedom = 40f; guard.actionFreedom = 60f;
                    var clear = animator.gameObject.AddComponent<Beastron.Units.ArmClear>();
                    clear.armRadius = 0.11f; clear.legRadius = 0.16f; clear.chestCenter = middle; clear.chestRadius = Torso.w - 0.15f;   // it adds the arm's own 0.25
                }
                weapons.Add(t);
                log.AppendLine($"shield guard {t.name} under {t.parent.name}");
            }

            // a bow with its own bone under the hand is kept out of the ground
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Bow" || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                var bow = t.gameObject.AddComponent<Beastron.Units.HeldBow>(); bow.CaptureRest(animator); ArrowSetup.Add(bow);
                log.AppendLine($"held bow {t.name} under {t.parent.name}");
            }

            // a long gun with its own bone under the right hand is carried by both hands
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Railgun" || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                t.gameObject.AddComponent<Beastron.Units.HeldRifle>().CaptureRest(animator);
                weapons.Add(t);
                log.AppendLine($"held rifle {t.name} under {t.parent.name}");
            }
            // a two-handed hammer with its own bone under the right hand
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Hammer" || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                t.gameObject.AddComponent<Beastron.Units.HeldHammer>().CaptureRest(animator);
                weapons.Add(t);
                log.AppendLine($"held hammer {t.name} under {t.parent.name}");
            }
            // the chain of a flail hangs from its handle, the ball on the last link
            var flail = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Flail1" && t.GetComponent<SkinnedMeshRenderer>() == null);
            if (flail != null)
            {
                flail.gameObject.AddComponent<Beastron.Units.FlailSwing>().CaptureRest(animator);
                weapons.Add(flail);
                // a long tail would hold the fallen body up: it is left out there and lies on the ground by itself
                foreach (var tail in go.GetComponentsInChildren<Beastron.Units.SpringChain>()) { tail.ground = go.transform; weapons.Add(tail.transform); }
                log.AppendLine($"flail {flail.name} under {flail.parent.name}");
            }
            // wings: a dragon flies
            var wing = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "LeftWing" && t.GetComponent<SkinnedMeshRenderer>() == null);
            if (wing != null)
            {
                var flight = animator.gameObject.AddComponent<Beastron.Units.DragonFlight>(); flight.CaptureRest(animator);
                if (ArmWings) { flight.armWings = true; flight.height = 1.3f; flight.beat = 1.15f; flight.fastBeat = 1.5f; flight.lean = 40f; flight.fastLean = 62f; }
                if (Quadruped) { flight.quadruped = true; flight.height = 1.7f; flight.bob = 0.16f; flight.beat = 0.9f; flight.fastBeat = 1.2f; flight.lean = 5f; flight.fastLean = 14f; flight.stroke = 38f; animator.gameObject.AddComponent<Beastron.Units.QuadBody>().CaptureRest(animator); }
                // a small one (bat) beats faster, bobs less and strikes shorter
                if (ArmWings && animator.GetBoneTransform(HumanBodyBones.Hips).position.y - go.transform.position.y < 0.7f) { flight.height = 1.0f; flight.bob *= 0.5f; flight.beat = 2.3f; flight.fastBeat = 3f; flight.strikeTime = 1.0f; flight.strikeReach = 0.5f; flight.strikeDrop = 0.3f; }
                else if (!flight.HasJaw) { flight.feathered = true; flight.height = 1.2f; flight.bob = 0.09f; flight.beat = 1.6f; flight.fastBeat = 2.1f; flight.lean = 16f; flight.fastLean = 42f; }     // a winged warrior: smaller, quicker, more upright
                // a warrior falls on the thick shoulders of the wings; a dragon's thin ones are left out
                foreach (var root in new[] { wing, wing.parent.Find("RightWing") }) weapons.Add(!flight.feathered ? root : root.GetChild(0));
                foreach (var tail in go.GetComponentsInChildren<Beastron.Units.SpringChain>()) { tail.ground = go.transform; // stiff enough not to swing in time with the wing beats
                    tail.radius = ArmWings ? 0.12f : 0.24f; tail.stiffness = 420f; tail.falloff = 0.92f; tail.damping = 12f; tail.maxAngle = 9f;
                    // a tail of nine bones: what each bone lags behind adds up along the chain, so it is stiffer, drags less and settles (see SpringChain.settle)
                    if (ArmWings || Quadruped) { tail.stiffness = 900f; tail.falloff = 0.95f; tail.damping = 4f; tail.settle = 45f; tail.maxAngle = 6f; } }
                // the thick root of the tail is part of the body that has to lie on the ground; only its thin end is left out
                // on four legs it lies on its belly: the whole tail finds the ground by itself (it would hold the hips up otherwise)
                var thin = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == (Quadruped ? "Tail1" : "Tail4")); if (thin != null) weapons.Add(thin);
                log.AppendLine($"wings under {wing.parent.name}");
            }
            // an armoured shoulder is there to ram with
            if (go.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.name.EndsWith("RamShield"))) { animator.gameObject.AddComponent<Beastron.Units.ShoulderCharge>(); log.AppendLine("shoulder charge"); }
            // rocket pods have bones of their own on the shoulders
            var pods = go.GetComponentsInChildren<Transform>().Where(t => (t.name == "PodLeft" || t.name == "PodRight") && t.GetComponent<SkinnedMeshRenderer>() == null).ToArray();
            if (pods.Length > 0)
            {
                animator.gameObject.AddComponent<Beastron.Units.PodLauncher>().CaptureRest(animator, pods);
                log.AppendLine($"rocket pods {string.Join(", ", pods.Select(t => t.name))} under {pods[0].parent.name}");
            }
            // a cannon on the shoulder works like a single pod, slower and with a barrel that slides back
            var cannon = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Cannon" && t.GetComponent<SkinnedMeshRenderer>() == null);
            if (cannon != null)
            {
                var c = animator.gameObject.AddComponent<Beastron.Units.PodLauncher>();
                c.CaptureRest(animator, new[] { cannon });
                c.elevation = -4f; c.limits = new Vector2(-30f, 35f); c.sideLimit = 30f; c.tolerance = 3f; c.raiseTime = 0.5f; c.interval = 1.3f; c.settle = 0.7f; c.kickBack = 0.03f; c.kickUp = 4f;
                log.AppendLine($"cannon under {cannon.parent.name}");
            }
            var fingers = go.GetComponentsInChildren<Transform>().Where(t => (t.name.StartsWith("LeftFinger") || t.name.StartsWith("RightFinger")) && t.GetComponent<SkinnedMeshRenderer>() == null).ToArray();
            if (fingers.Length > 0)
            {
                animator.gameObject.AddComponent<Beastron.Units.FistGrip>().CaptureRest(animator, fingers);
                var clear = animator.gameObject.AddComponent<Beastron.Units.ArmClear>();
                var chestBone = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                clear.legSpread = 4f; clear.chestRadius = 0.62f; clear.chestCenter = chestBone.InverseTransformPoint(chestBone.position + go.transform.up * 0.22f);
                log.AppendLine($"fingers {string.Join(", ", fingers.Select(t => t.name + " under " + t.parent.name))}");
            }
            // fingers of a claw have bones of their own on the hands
            var claws = go.GetComponentsInChildren<Transform>().Where(t => (t.name.StartsWith("ClawLeft") || t.name.StartsWith("ClawRight")) && t.GetComponent<SkinnedMeshRenderer>() == null).ToArray();
            if (claws.Length > 0)
            {
                animator.gameObject.AddComponent<Beastron.Units.ClawDischarge>().CaptureRest(animator, claws);
                log.AppendLine($"claw fingers {string.Join(", ", claws.Select(t => t.name))} under {claws[0].parent.name}");
            }
            // a radar dish has a bone of its own on the shoulder
            var dish = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Dish" && t.GetComponent<SkinnedMeshRenderer>() == null);
            if (dish != null)
            {
                animator.gameObject.AddComponent<Beastron.Units.DishScan>().CaptureRest(animator, dish);
                log.AppendLine($"radar dish {dish.name} under {dish.parent.name}");
            }
            if (WideStance > 0f) { animator.gameObject.AddComponent<Beastron.Units.WideStance>().CaptureRest(animator, WideStance); log.AppendLine("wide stance"); }
            if (LongFeet) foreach (var staff in go.GetComponentsInChildren<Beastron.Units.UprightWeapon>()) weapons.Add(staff.transform);
            if (LongFeet && !ArmWings) foreach (var tail in go.GetComponentsInChildren<Beastron.Units.SpringChain>().Where(c => c.name == "Tail1")) { tail.ground = go.transform; tail.radius = 0.09f; weapons.Add(tail.transform); }
            // so far only for units with a shield, a rifle, a weapon arm, rocket pods, claws or a dish; the others get it when their weapons are left out in the same way
            if (LongFeet || weapons.Count > 0 || pods.Length > 0 || cannon != null || claws.Length > 0 || dish != null || go.GetComponentInChildren<Beastron.Units.HoseBetween>() != null) animator.gameObject.AddComponent<Beastron.Units.GroundFit>().CaptureRest(animator, weapons);
            if (cannon != null && go.TryGetComponent<Beastron.Units.GroundFit>(out var fit)) fit.allowed = 0f;   // a big, heavy unit: its soles stay on top
            if (TallFeet && go.TryGetComponent<Beastron.Units.GroundFit>(out var soles))
            {
                Transform ankle = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                soles.ankleHeight = go.transform.InverseTransformPoint(ankle.position).y;
                log.AppendLine($"tall feet: ankle {soles.ankleHeight:F2} over the sole");
            }

            if (go.GetComponentInChildren<Beastron.Units.HoseBetween>() != null) animator.gameObject.AddComponent<Beastron.Units.ArmAim>();   // weapon worn as the right forearm
            // the barrels of a rotary gun have a bone of their own
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name != "Barrels" || t.GetComponent<SkinnedMeshRenderer>() != null) continue;
                t.gameObject.AddComponent<Beastron.Units.SpinBarrel>().CaptureRest(animator);
                log.AppendLine($"spinning {t.name} under {t.parent.name}");
            }
            // a walking bomb: the fuse on its head stands by itself and only whips about
            foreach (var fuse in go.GetComponentsInChildren<Beastron.Units.SpringChain>().Where(c => c.name == "Fuse1"))
            {
                fuse.stiffness = 260f; fuse.damping = 5f; fuse.gravity = 0f; fuse.maxAngle = 28f;
                animator.gameObject.AddComponent<Beastron.Units.SelfDestruct>().CaptureRest(animator);
                if (animator.GetComponent<Beastron.Units.GroundFit>() == null) animator.gameObject.AddComponent<Beastron.Units.GroundFit>().CaptureRest(animator, weapons);     // short legs: the clips put the hips too low
                if (ClearArms)      // arms as thin as sticks on a ball of a body: clips made for a person put them through it
                {
                    var chest = animator.GetBoneTransform(HumanBodyBones.UpperChest); var shell = go.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.EndsWith("_Body")).bounds;
                    var clear = animator.gameObject.AddComponent<Beastron.Units.ArmClear>();
                    clear.armRadius = 0.05f; clear.legRadius = 0.1f; clear.chestCenter = chest.InverseTransformPoint(shell.center); clear.chestRadius = Mathf.Max(0.01f, shell.extents.x + 0.06f - 0.25f);   // it adds 0.25
                }
                log.AppendLine("self-destruct, body " + animator.GetBoneTransform(HumanBodyBones.UpperChest).name);
            }
            // a skirt of hard plates in two halves with a bone each
            {
                var all = go.GetComponentsInChildren<Transform>(); var left = all.FirstOrDefault(t => t.name == "SkirtLeft"); var right = all.FirstOrDefault(t => t.name == "SkirtRight");
                if (left != null && right != null) { animator.gameObject.AddComponent<Beastron.Units.PlateSkirt>().CaptureRest(animator, left, right); log.AppendLine("plate skirt"); }
            }
            go.AddComponent<Beastron.Dev.RigTestMotion>().enabled = false;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(prefabPath));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            log.AppendLine($"prefab {prefabPath} renderers={prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length}");

            if (!string.IsNullOrEmpty(scenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                inst.GetComponent<Beastron.Dev.RigTestMotion>().enabled = true;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(floor, scene);
                floor.transform.localScale = Vector3.one * 2f;
                foreach (var cam in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()))
                {
                    cam.transform.position = new Vector3(2.6f, 1.9f, -4.2f);
                    cam.transform.LookAt(new Vector3(0f, 1.2f, 0f));
                }
                EditorSceneManager.SaveScene(scene, scenePath);
                EditorSceneManager.CloseScene(scene, true);
                log.AppendLine($"scene {scenePath}");
            }
            return log.ToString();
        }

        // Unity's automatic mapping sometimes skips an optional bone (a robot's short neck); our bones carry Unity's own names, so add it by name.
        static void MapMissingBones(ModelImporter imp, string fbxPath, System.Text.StringBuilder log)
        {
            var d = imp.humanDescription;
            if (d.human.Length == 0 || d.skeleton.Length == 0) { log.AppendLine("no stored bone mapping to complete"); return; }
            var human = d.human.ToList();
            // our skeletons use Unity's own names: a match with any other bone is a wrong guess (a hose taken for the neck)
            int wrong = human.RemoveAll(h => h.boneName != h.humanName && d.skeleton.Any(b => b.name == "Hips"));
            if (wrong > 0) log.AppendLine($"removed {wrong} wrong bone matches");
            foreach (var bone in HumanTrait.BoneName)
            {
                if (human.Any(h => h.humanName == bone || h.boneName == bone) || !d.skeleton.Any(b => b.name == bone)) continue;
                human.Add(new HumanBone { humanName = bone, boneName = bone, limit = new HumanLimit { useDefaultValues = true } });
                log.AppendLine("mapped bone " + bone);
            }
            if (wrong == 0 && human.Count == d.human.Length) return;
            d.human = human.ToArray(); imp.humanDescription = d; imp.SaveAndReimport();
        }

        static Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));

        // Capsules the cloth collides with: legs and torso.
        static CapsuleCollider[] BuildColliders(Animator a, System.Text.StringBuilder log)
        {
            var list = new List<CapsuleCollider>();
            void Add(HumanBodyBones from, HumanBodyBones to, float radius)
            {
                var f = a.GetBoneTransform(from); var t = a.GetBoneTransform(to);
                if (f == null || t == null) { log.AppendLine($"no bone for collider {from}->{to}"); return; }
                var g = new GameObject("ClothCollider_" + from);
                g.transform.SetParent(f, false);
                Vector3 d = t.position - f.position;
                g.transform.position = f.position + d * 0.5f;
                g.transform.rotation = Quaternion.LookRotation(d.normalized);
                var c = g.AddComponent<CapsuleCollider>();
                radius *= from == HumanBodyBones.Hips || from == HumanBodyBones.Chest ? (TorsoScale > 0f ? TorsoScale : ColliderScale) : ColliderScale; c.direction = 2; c.radius = radius; c.height = d.magnitude + radius * 2f; c.isTrigger = true;
                list.Add(c);
            }
            Add(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.19f);
            Add(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.19f);
            Add(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.17f);
            Add(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.17f);
            Add(HumanBodyBones.Hips, HumanBodyBones.Chest, 0.30f);
            Add(HumanBodyBones.Chest, HumanBodyBones.Neck, 0.30f);
            if (CoveredTail > 0f)
            {
                Transform t1 = a.GetComponentsInChildren<Transform>().First(t => t.name == "Tail1"), t2 = t1.Find("Tail2");
                for (int k = 0; k <= 2; k++)      // at the start, the middle and the tip of the second bone
                {
                    var g = new GameObject("ClothCollider_Tail" + k); g.transform.SetParent(t2, false);
                    g.transform.position = t2.position + (t2.position - t1.position) * (k * 0.5f); g.transform.rotation = a.transform.rotation;
                    var c = g.AddComponent<CapsuleCollider>(); c.direction = 0; c.radius = 0.05f; c.height = 2f * CoveredTail * (0.7f + 0.15f * k); c.isTrigger = true; list.Add(c);
                }
            }
            return list.ToArray();
        }
    }
}
