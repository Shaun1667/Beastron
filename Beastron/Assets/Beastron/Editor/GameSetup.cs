using System.Collections.Generic;
using System.Linq;
using Beastron.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Beastron.EditorTools
{
    /// <summary>
    /// Builds what the prototype match needs from the rigged units: a game animator controller for every unit that plays clips, a <see cref="CardData"/> asset per
    /// card with the numbers of the design document (3-5 and 4-5), and the arena scene with both decks. Run again after changing the numbers here.
    /// </summary>
    public static class GameSetup
    {
        const string Art = "Assets/Beastron/Art/", Out = "Assets/Beastron/Game/";
        public const string ScenePath = Out + "Arena.unity";

        class Row
        {
            public string id, title, prefab; public CardType type = CardType.Unit; public int cost, count = 1; public float health, damage, interval, range = 0.8f, speed = 1f;
            public bool flying, big; public Targets targets = Targets.Ground; public Special special; public float splash, lifetime, deploy = 1f, aim = -1f;
            // clips: idle, move, attacks (hits = blows per round of them), death
            public string idle, move, death; public string[] attacks; public int hits = 1; public bool footIK, loop;
            // ranged: what flies and how fast (metres per second)
            public Shot shot; public float shotSpeed = 40f;
        }

        static readonly Row[] Rows =
        {
            // robots
            new Row { id = "HeavyBot", title = "헤비 봇", prefab = "Robot/Units/HeavyBot", cost = 5, health = 2400, damage = 150, interval = 1.5f, speed = 0.75f,
                idle = "ShieldIdle", move = "ShieldWalk", attacks = new[] { "JabPunch" }, death = "ShieldDeathBackward" },
            new Row { id = "DrillBot", title = "공성 드릴봇", prefab = "Robot/Units/DrillBot", cost = 5, health = 1500, damage = 260, interval = 1.4f, speed = 1.5f, targets = Targets.BuildingsOnly, special = Special.Burrow },
            new Row { id = "GatlingBot", title = "개틀링 봇", prefab = "Robot/Units/GatlingBot", cost = 4, health = 600, damage = 32, interval = 0.2f, range = 5.5f, targets = Targets.GroundAndAir, shot = Shot.Bullet, shotSpeed = 70f, loop = true,
                idle = "PistolIdle", move = "PistolWalk", attacks = new[] { "HandCannonFire" }, death = "TwoKneesDying" },
            new Row { id = "Drone", title = "드론 편대", prefab = "Robot/Units/Drone", cost = 2, count = 3, health = 90, damage = 45, interval = 1f, range = 2.5f, speed = 1.5f, flying = true, targets = Targets.GroundAndAir, aim = 2.2f, shot = Shot.Bullet, shotSpeed = 60f },
            new Row { id = "Turret", title = "레일건 포탑", prefab = "Robot/Units/Turret", type = CardType.Building, cost = 4, health = 950, damage = 240, interval = 2.2f, range = 7.5f, speed = 0f, targets = Targets.GroundAndAir, special = Special.Pierce, lifetime = 35f, shot = Shot.Beam },
            new Row { id = "Titan", title = "타이탄", prefab = "Robot/Units/Titan", cost = 8, health = 4200, damage = 420, interval = 1.9f, speed = 0.75f, big = true, special = Special.WreckBots, splash = 1f, deploy = 1.5f,
                idle = "OrcIdle", move = "MutantWalking", attacks = new[] { "StandingMeleeAttackHorizontal", "StandingMeleeAttackDownward" }, hits = 2, death = "MutantDying", footIK = true },
            new Row { id = "ScrapHead", title = "잔해 머리 봇", prefab = "Robot/Units/TitanScrap|TitanScrapHead", cost = 0, health = 500, damage = 120, interval = 1.3f, deploy = 0f },
            new Row { id = "ScrapCannon", title = "잔해 대포 봇", prefab = "Robot/Units/TitanScrap|TitanScrapCannon", cost = 0, health = 400, damage = 150, interval = 1.3f, range = 5f, targets = Targets.GroundAndAir, deploy = 0f, shot = Shot.Shell, shotSpeed = 26f },
            new Row { id = "RobotTower", title = "로봇 방어탑", prefab = "Robot/Buildings/RobotTower", type = CardType.Building, health = 2500, damage = 100, interval = 0.8f, range = 7.5f, speed = 0f, targets = Targets.GroundAndAir, deploy = 0f, shot = Shot.Bolt, shotSpeed = 34f },
            new Row { id = "RobotCore", title = "로봇 코어", prefab = "Robot/Buildings/RobotCore", type = CardType.Building, health = 4000, damage = 110, interval = 1f, range = 7f, speed = 0f, targets = Targets.GroundAndAir, deploy = 0f, shot = Shot.Bolt, shotSpeed = 34f },
            // beastfolk
            new Row { id = "Bear", title = "곰 전사", prefab = "Beast/Units/Bear", cost = 5, health = 2300, damage = 190, interval = 1.5f, special = Special.AwakenLowHealth,
                idle = "MutantBreathingIdle", move = "MutantWalking", attacks = new[] { "StandingMeleeAttackHorizontal", "StandingMeleeAttackDownward" }, hits = 2, death = "MutantDying" },
            new Row { id = "Boar", title = "멧돼지 돌격병", prefab = "Beast/Units/Boar", cost = 4, health = 1300, damage = 180, interval = 1.5f, speed = 2f, targets = Targets.BuildingsOnly, special = Special.ChargeFirstHit,
                idle = "OrcIdle", move = "WeightedRun", attacks = new[] { "StandingMeleeAttackHorizontal", "StandingMeleeAttackDownward" }, hits = 2, death = "MutantDying" },
            new Row { id = "Rabbit", title = "토끼 궁수", prefab = "Beast/Units/Rabbit", cost = 3, count = 2, health = 260, damage = 55, interval = 0.7f, range = 5f, targets = Targets.GroundAndAir, shot = Shot.Arrow, shotSpeed = 30f,
                idle = "BowIdle", move = "BowWalk", attacks = new[] { "BowDraw", "BowRelease" }, death = "BowDeathBackward" },
            new Row { id = "Wolf", title = "늑대 무리", prefab = "Beast/Units/Wolf", cost = 2, count = 3, health = 190, damage = 60, interval = 1f, speed = 1.5f, special = Special.AwakenOnKill,
                idle = "MutantBreathingIdle", move = "MutantRun", attacks = new[] { "StandingMeleeAttackHorizontal", "StandingMeleeAttackDownward" }, hits = 2, death = "MutantDying" },
            new Row { id = "EarthSlam", title = "대지 강타", type = CardType.Spell, cost = 3, damage = 280, splash = 3f, special = Special.Slam },
            new Row { id = "Dragon", title = "파이어 드래곤", prefab = "Beast/Units/Dragon", cost = 7, health = 1900, damage = 190, interval = 1.6f, range = 3.5f, flying = true, big = true, targets = Targets.GroundAndAir, splash = 1.5f, shot = Shot.Flame, loop = true,
                idle = "MutantBreathingIdle", move = "Fly=MutantBreathingIdle", attacks = new[] { "Breath=MutantBreathingIdle" }, death = "MutantDying" },
            new Row { id = "BeastTower", title = "수인 방어탑", prefab = "Beast/Buildings/BeastTower", type = CardType.Building, health = 2500, damage = 100, interval = 0.8f, range = 7.5f, speed = 0f, targets = Targets.GroundAndAir, deploy = 0f, shot = Shot.Arrow, shotSpeed = 34f },
            new Row { id = "BeastCore", title = "수인 코어", prefab = "Beast/Buildings/BeastCore", type = CardType.Building, health = 4000, damage = 110, interval = 1f, range = 7f, speed = 0f, targets = Targets.GroundAndAir, deploy = 0f, shot = Shot.Bolt, shotSpeed = 34f },
        };

        static readonly string[] RobotDeck = { "HeavyBot", "DrillBot", "GatlingBot", "Drone", "Turret", "Titan" }, BeastDeck = { "Bear", "Boar", "Rabbit", "Wolf", "EarthSlam", "Dragon" };

        public static string Build()
        {
            var log = new System.Text.StringBuilder(); var cards = new Dictionary<string, CardData>();
            foreach (var dir in new[] { "Cards", "Animations", "Materials" }) System.IO.Directory.CreateDirectory(Out + dir);
            AssetDatabase.Refresh();
            foreach (var r in Rows)
            {
                string path = Out + "Cards/" + r.id + ".asset"; var card = AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (card == null) { card = ScriptableObject.CreateInstance<CardData>(); AssetDatabase.CreateAsset(card, path); }
                card.title = r.title; card.type = r.type; card.cost = r.cost; card.count = r.count; card.health = r.health; card.damage = r.damage; card.interval = r.interval; card.range = r.range;
                card.speed = r.speed; card.flying = r.flying; card.big = r.big; card.targets = r.type == CardType.Spell ? Targets.Ground : r.targets; card.special = r.special; card.splash = r.splash;
                card.lifetime = r.lifetime; card.deployTime = r.deploy; card.prefab = null; card.controller = null; card.swings = new Swing[0];
                card.shot = r.shot; card.shotSpeed = r.shotSpeed; bool arrow = r.shot == Shot.Arrow;
                card.shotMesh = arrow ? AssetDatabase.LoadAssetAtPath<Mesh>(ArrowSetup.Folder + "/Arrow.asset") : null; card.shotMaterial = arrow ? AssetDatabase.LoadAssetAtPath<Material>(ArrowSetup.Folder + "/M_Arrow.mat") : null;
                if (r.prefab != null)
                {
                    string folder = r.prefab.Split('|')[0], name = r.prefab.Contains("|") ? r.prefab.Split('|')[1] : folder.Substring(folder.LastIndexOf('/') + 1);
                    string prefabPath = Art + folder + "/Prefabs/" + name + ".prefab"; card.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (card.prefab == null) { log.AppendLine("MISSING " + prefabPath); continue; }
                    // how wide it stands and where its middle is, from the model
                    var b = new Bounds(); bool any = false;
                    foreach (var smr in card.prefab.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var m = smr.sharedMesh; if (m == null) continue;
                        var world = smr.sharedMesh.bounds; var box = new Bounds(smr.transform.TransformPoint(world.center), Vector3.zero);
                        foreach (var corner in Corners(world)) box.Encapsulate(smr.transform.TransformPoint(corner));
                        if (!any) { b = box; any = true; } else b.Encapsulate(box);
                    }
                    float wide = Mathf.Min(b.extents.x, b.extents.z);
                    card.radius = Mathf.Clamp(wide * (r.type == CardType.Building ? 0.9f : 0.75f), 0.35f, 3.5f); card.aimHeight = r.aim > 0f ? r.aim : r.flying ? b.center.y + 1.5f : b.center.y;
                    if (r.idle != null)
                    {
                        AnimSetup.FootIK = r.footIK;
                        card.controller = AnimSetup.BuildGameController(Out + "Animations/" + r.id + "_Game.controller", r.idle, r.move, r.attacks, r.hits, r.interval, r.death, prefabPath, r.loop, out card.swings);
                        AnimSetup.FootIK = false;
                    }
                    log.AppendLine($"{r.id}: radius {card.radius:F2} aim {card.aimHeight:F2} size {b.size:F1}" + (card.controller != null ? " controller" : "") + string.Concat(card.swings.Select(w => $" {w.state} {w.windup:F2}")));
                }
                EditorUtility.SetDirty(card); cards[r.id] = card;
            }
            AssetDatabase.SaveAssets();
            log.AppendLine(Scene(cards));
            return log.ToString();
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++) yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        static Material Mat(string name, Color color)
        {
            string path = Out + "Materials/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", 0.1f); EditorUtility.SetDirty(m); return m;
        }

        static Material Hologram()
        {
            string path = Out + "Materials/Hologram.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(0.3f, 0.85f, 1f, 0.45f)); EditorUtility.SetDirty(m); return m;
        }

        static string Scene(Dictionary<string, CardData> cards)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject Box(string name, Vector3 at, Vector3 size, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.position = at; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m; return g;
            }
            float w = Arena.HalfWidth * 2f, l = Arena.HalfLength * 2f;
            Box("Surround", new Vector3(0f, -0.3f, 0f), new Vector3(w + 60f, 0.2f, l + 60f), Mat("Surround", new Color(0.13f, 0.14f, 0.16f)));
            Box("Field Robot", new Vector3(0f, -0.1f, -(Arena.HalfLength + Arena.River) / 2f), new Vector3(w, 0.2f, Arena.HalfLength - Arena.River), Mat("FieldRobot", new Color(0.33f, 0.36f, 0.4f)));
            Box("Field Beast", new Vector3(0f, -0.1f, (Arena.HalfLength + Arena.River) / 2f), new Vector3(w, 0.2f, Arena.HalfLength - Arena.River), Mat("FieldBeast", new Color(0.42f, 0.4f, 0.3f)));
            Box("River", new Vector3(0f, -0.22f, 0f), new Vector3(w, 0.2f, Arena.River * 2f), Mat("River", new Color(0.12f, 0.3f, 0.45f)));
            var bridge = Mat("Bridge", new Color(0.5f, 0.45f, 0.38f));
            foreach (float x in new[] { -Arena.LaneX, Arena.LaneX }) Box("Bridge", new Vector3(x, -0.1f, 0f), new Vector3(Arena.BridgeHalf * 2f, 0.2f, Arena.River * 2f + 0.4f), bridge);

            // the camera of the tablet's map looks at the whole field; the player's own eyes are on the field
            var cam = Camera.main; cam.name = "Tablet Camera"; cam.tag = "Untagged"; Object.DestroyImmediate(cam.GetComponent<AudioListener>()); cam.depth = -2f;
            cam.transform.position = new Vector3(0f, 58f, -50f); cam.transform.LookAt(new Vector3(0f, 0f, -4f)); cam.fieldOfView = 42f; cam.farClipPlane = 300f;
            var commander = new GameObject("Commander").AddComponent<Commander>(); commander.transform.position = new Vector3(0f, 0f, -20f);
            var eye = new GameObject("Eye") { tag = "MainCamera" }.AddComponent<Camera>(); eye.transform.SetParent(commander.transform, false); eye.transform.localPosition = Vector3.up * 1.65f;
            eye.fieldOfView = 62f; eye.nearClipPlane = 0.1f; eye.farClipPlane = 300f; eye.depth = 1f; eye.gameObject.AddComponent<AudioListener>(); commander.eye = eye;
            // the hologram's body: its own eyes are inside it and do not see it
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = "Hologram"; Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(commander.transform, false); body.transform.localPosition = Vector3.up * 0.9f; body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            var holo = body.GetComponent<Renderer>(); holo.sharedMaterial = Hologram(); holo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var match = new GameObject("Match").AddComponent<Match>();
            match.sides = new[]
            {
                new Match.Side { tower = cards["RobotTower"], core = cards["RobotCore"], deck = RobotDeck.Select(n => cards[n]).ToArray() },
                new Match.Side { tower = cards["BeastTower"], core = cards["BeastCore"], deck = BeastDeck.Select(n => cards[n]).ToArray() },
            };
            match.scrapBots = new[] { cards["ScrapHead"], cards["ScrapCannon"] };
            var hud = match.gameObject.AddComponent<Hud>(); hud.match = match; hud.team = 0; hud.map = cam; hud.commander = commander;
            for (int t = 0; t < 2; t++) { var o = match.gameObject.AddComponent<Opponent>(); o.match = match; o.team = t; }
            EditorSceneManager.SaveScene(scene, ScenePath);
            return "scene " + ScenePath;
        }
    }
}
