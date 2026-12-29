using UnityEngine;
using UnityEngine.InputSystem;

namespace Beastron.Game
{
    /// <summary>
    /// The player's tactical tablet. The player stands on the field as a hologram (<see cref="Commander"/>) and sees it with their own eyes; the tablet shows the
    /// field from above (the camera <see cref="map"/>) with the four cards and the resource. It is carried low at the edge of the screen; Tab lifts it, and then the
    /// mouse works on it: click a card (or press 1-4, which lifts it too), then click the map to place the card; right click or Esc lets the card go.
    /// Over everything on the field there is a health bar, on the map and in the player's own view.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public Match match;
        public int team;
        [Tooltip("Looks at the whole field from above; its picture is the tablet's map.")]
        public Camera map;
        public Commander commander;

        [Tooltip("How many times a second the map's picture is taken anew, with the tablet carried low and held up. The camera draws the whole field, so not every frame.")]
        public float mapRateLow = 5f, mapRateRaised = 20f;

        /// <summary>The tablet is held up.</summary>
        public bool raised;

        CardData chosen; Texture2D white; GUIStyle label, big, small; RenderTexture screen;
        readonly Rect[] slots = new Rect[4]; Rect frame, mapRect, bar; float lift, cardTop, cardHigh, mapNext; string note = ""; float noteUntil;

        static readonly Color Glow = new Color(0.35f, 0.9f, 1f);

        void Start()
        {
            if (map == null) return;
            screen = new RenderTexture(1024, 768, 24) { name = "Tablet" }; map.targetTexture = screen; map.aspect = 4f / 3f;
        }

        void OnDestroy()
        {
            if (map != null) map.targetTexture = null;
            if (screen != null) screen.Release();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        void Update()
        {
            // the map camera is on only for the frames in which it takes a picture; lifting the tablet takes one at once
            if (map != null)
            {
                float now = Time.unscaledTime, wait = 1f / Mathf.Max(0.5f, raised ? mapRateRaised : mapRateLow); mapNext = Mathf.Min(mapNext, now + wait);
                map.enabled = now >= mapNext; if (map.enabled) mapNext = now + wait;
            }
            if (match == null) return;
            lift = Mathf.MoveTowards(lift, raised ? 1f : 0f, Time.unscaledDeltaTime / 0.18f);
            bool mine = match.Ready && !match.autoPlay && !match.Over, free = mine && !raised && Application.isFocused;
            // with the tablet down the mouse looks around; with it up the mouse points at it
            Cursor.lockState = free ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !free;
            if (commander != null) commander.look = free;

            var keys = Keyboard.current; var mouse = Mouse.current;
            if (keys != null && keys.tabKey.wasPressedThisFrame) { raised = !raised; if (!raised) chosen = null; }
            if (!mine) return;
            var hand = match.sides[team].hand;
            if (keys != null)
            {
                Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
                for (int i = 0; i < 4 && i < hand.Count; i++) if (keys[digits[i]].wasPressedThisFrame) { chosen = hand[i]; raised = true; }
                if (keys.escapeKey.wasPressedThisFrame) { if (chosen != null) chosen = null; else raised = false; }
            }
            if (mouse == null || !raised) return;
            if (mouse.rightButton.wasPressedThisFrame) chosen = null;
            if (!mouse.leftButton.wasPressedThisFrame) return;
            Layout();
            Vector2 at = mouse.position.ReadValue(), gui = new Vector2(at.x, Screen.height - at.y);
            for (int i = 0; i < 4 && i < hand.Count; i++) if (slots[i].Contains(gui)) { chosen = hand[i]; return; }
            if (chosen == null || !OnMap(gui, out var p)) return;
            if (match.Play(team, chosen, p)) chosen = null;
            else { note = match.sides[team].energy < chosen.cost ? "자원이 부족합니다" : "거기엔 놓을 수 없습니다"; noteUntil = Time.unscaledTime + 1.5f; }
        }

        /// <summary>The place on the ground under a point of the tablet's map.</summary>
        public bool OnMap(Vector2 gui, out Vector3 point)
        {
            point = default; if (map == null || !mapRect.Contains(gui)) return false;
            var ray = map.ViewportPointToRay(new Vector3((gui.x - mapRect.x) / mapRect.width, 1f - (gui.y - mapRect.y) / mapRect.height, 0f));
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return false;
            float t = -ray.origin.y / ray.direction.y; if (t <= 0f) return false;
            point = ray.origin + ray.direction * t; return true;
        }

        /// <summary>Where a place on the field is on the tablet's map.</summary>
        public Vector2 ToMap(Vector3 world)
        {
            Vector3 v = map.WorldToViewportPoint(world);
            return new Vector2(mapRect.x + v.x * mapRect.width, mapRect.y + (1f - v.y) * mapRect.height);
        }

        // small at the lower right while carried, large in the middle while held up
        void Layout()
        {
            float w = Screen.width, h = Screen.height, k = Mathf.SmoothStep(0f, 1f, lift);
            float lowWide = Mathf.Max(260f, w * 0.23f), highTall = h * 0.66f, highWide = highTall * 4f / 3f;
            if (highWide > w * 0.92f) { highWide = w * 0.92f; highTall = highWide * 0.75f; }
            var low = new Rect(w - lowWide - 30f, h - lowWide * 0.75f - 62f, lowWide, lowWide * 0.75f); var high = new Rect((w - highWide) / 2f, h * 0.045f, highWide, highTall);
            mapRect = new Rect(Mathf.Lerp(low.x, high.x, k), Mathf.Lerp(low.y, high.y, k), Mathf.Lerp(low.width, high.width, k), Mathf.Lerp(low.height, high.height, k));
            cardHigh = h * 0.105f * k; cardTop = mapRect.yMax + 10f; float gap = 10f, cw = (mapRect.width - gap * 3f) / 4f;
            for (int i = 0; i < 4; i++) slots[i] = lift > 0.6f ? new Rect(mapRect.x + i * (cw + gap), cardTop, cw, cardHigh) : new Rect();
            bar = new Rect(mapRect.x, cardTop + (cardHigh > 1f ? cardHigh + 8f : 0f), mapRect.width, 22f);
            frame = Rect.MinMaxRect(mapRect.x - 14f, mapRect.y - 14f, mapRect.xMax + 14f, bar.yMax + 14f);
        }

        void Box(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

        void Edge(Rect r, Color c, float t)
        {
            Box(new Rect(r.x, r.y, r.width, t), c); Box(new Rect(r.x, r.yMax - t, r.width, t), c); Box(new Rect(r.x, r.y, t, r.height), c); Box(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void Health(Entity e, Vector2 at, float wide, float high)
        {
            var r = new Rect(at.x - wide / 2f, at.y, wide, high);
            Box(r, new Color(0f, 0f, 0f, 0.6f)); r.width *= e.health / e.maxHealth; Box(r, e.team == team ? new Color(0.3f, 0.7f, 1f) : new Color(1f, 0.35f, 0.3f));
        }

        void OnGUI()
        {
            if (match == null) return;
            if (white == null)
            {
                white = Texture2D.whiteTexture;
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = true };
                big = new GUIStyle(label) { fontSize = 34 }; small = new GUIStyle(label) { fontSize = 12, fontStyle = FontStyle.Normal };
            }
            if (!match.Ready)
            {
                // the models are drawn once behind this
                float w = Screen.width, h = Screen.height; Box(new Rect(0f, 0f, w, h), new Color(0.03f, 0.05f, 0.08f, 1f));
                GUI.Label(new Rect(0f, h / 2f - 70f, w, 50f), "경기 준비 중", big);
                var line = new Rect(w / 2f - 180f, h / 2f, 360f, 8f); Box(line, new Color(1f, 1f, 1f, 0.12f)); line.width *= match.Loading; Box(line, Glow);
                return;
            }
            Layout();

            // what the player sees with their own eyes
            var eye = commander != null ? commander.eye : null;
            if (eye != null) foreach (var e in Entity.All)
            {
                if (e.untargetable && !e.building || e.Aim == null) continue;
                Vector3 s = eye.WorldToScreenPoint(e.Aim.position + Vector3.up * (e.card.aimHeight * 0.6f + 0.4f)); if (s.z <= 0.5f || s.z > 70f) continue;
                float near = Mathf.Clamp(14f / s.z, 0.35f, 2.2f);
                Health(e, new Vector2(s.x, Screen.height - s.y), (e.building ? 70f : e.card.big ? 56f : 36f) * near, Mathf.Max(3f, 6f * near));
            }
            int secs = Mathf.Max(0, Mathf.CeilToInt(match.TimeLeft));
            GUI.Label(new Rect(Screen.width / 2f - 150f, 4f, 300f, 26f), (match.Overtime ? "연장 " : "") + $"{secs / 60}:{secs % 60:00}   탑 {match.sides[1 - team].TowersLost} : {match.sides[team].TowersLost}", label);
            small.alignment = TextAnchor.LowerLeft;
            GUI.Label(new Rect(14f, Screen.height - 30f, 520f, 22f), raised ? "Tab 태블릿 내리기 · 1-4 카드 · 지도 클릭으로 배치 · 우클릭 취소" : "W A S D 이동 · Shift 달리기 · 마우스 시점 · Tab 태블릿 · 1-4 카드", small);
            small.alignment = TextAnchor.MiddleCenter;

            // the tablet
            Box(frame, new Color(0.04f, 0.06f, 0.09f, 0.94f)); Edge(frame, new Color(Glow.r, Glow.g, Glow.b, 0.8f), 2f);
            if (screen != null) GUI.DrawTexture(mapRect, screen, ScaleMode.StretchToFill, false); else Box(mapRect, Color.black);
            Edge(mapRect, new Color(Glow.r, Glow.g, Glow.b, 0.35f), 1f);
            GUI.BeginClip(mapRect); var held = mapRect; mapRect = new Rect(0f, 0f, held.width, held.height);
            float scale = held.width / 960f;
            if (map != null)
            {
                foreach (var e in Entity.All)
                {
                    if (e.untargetable && !e.building || e.Aim == null) continue;
                    Health(e, ToMap(e.Aim.position + Vector3.up * (e.card.aimHeight * 0.6f + 0.4f)), (e.building ? 70f : e.card.big ? 56f : 36f) * scale, Mathf.Max(2f, 6f * scale));
                }
                if (commander != null)
                {
                    // where the player stands and looks
                    Vector2 me = ToMap(commander.transform.position), ahead = ToMap(commander.transform.position + commander.transform.forward * 3f); float d = Mathf.Max(5f, 9f * scale);
                    Box(new Rect(me.x - d / 2f, me.y - d / 2f, d, d), Glow); Box(new Rect(ahead.x - d / 4f, ahead.y - d / 4f, d / 2f, d / 2f), Glow);
                }
            }
            mapRect = held; GUI.EndClip();

            var side = match.sides[team];
            if (lift > 0.6f)
            {
                for (int i = 0; i < 4 && i < side.hand.Count; i++)
                {
                    var c = side.hand[i]; var r = slots[i]; bool can = side.energy >= c.cost;
                    Box(r, c == chosen ? new Color(0.95f, 0.8f, 0.25f, 0.95f) : can ? new Color(0.16f, 0.2f, 0.28f, 0.92f) : new Color(0.12f, 0.12f, 0.14f, 0.75f));
                    GUI.color = can ? Color.white : new Color(1f, 1f, 1f, 0.5f); if (c == chosen) GUI.color = Color.black;
                    GUI.Label(r, $"[{i + 1}] {c.title}\n{c.cost}", label); GUI.color = Color.white;
                }
                if (side.queue.Count > 0) GUI.Label(new Rect(frame.x - 150f, cardTop, 140f, cardHigh), "다음\n" + side.queue[0].title, label);
                string say = Time.unscaledTime < noteUntil ? note : chosen != null && !match.Over ? chosen.title + ": 지도에서 놓을 곳을 클릭" : "";
                if (say != "") { var r = new Rect(mapRect.x, mapRect.yMax - 34f, mapRect.width, 28f); Box(r, new Color(0f, 0f, 0f, 0.55f)); GUI.Label(r, say, label); }
            }
            Box(bar, new Color(0f, 0f, 0f, 0.6f)); var fill = bar; fill.width *= side.energy / match.maxEnergy; Box(fill, new Color(0.75f, 0.3f, 0.95f));
            GUI.Label(bar, $"{Mathf.FloorToInt(side.energy)} / {match.maxEnergy:0}", label);

            if (match.Over) GUI.Label(new Rect(0f, Screen.height / 2f - 40f, Screen.width, 80f), match.Winner < 0 ? "무승부" : match.Winner == team ? "승리" : "패배", big);
        }
    }
}
