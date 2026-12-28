using UnityEngine;
using UnityEngine.InputSystem;

namespace Beastron.Game
{
    /// <summary>The prototype's screen and controls: the player's four cards and resource along the bottom (click a card or press 1-4, then click the field to play
    /// it; right click lets it go), the clock at the top, and a health bar over everything on the field.</summary>
    public class Hud : MonoBehaviour
    {
        public Match match;
        public int team;

        CardData chosen; Texture2D white; GUIStyle label, big;
        readonly Rect[] slots = new Rect[4];

        void Update()
        {
            if (match == null || match.Over || match.autoPlay) return;
            var keys = Keyboard.current; var mouse = Mouse.current; var hand = match.sides[team].hand;
            if (keys != null)
            {
                if (keys.digit1Key.wasPressedThisFrame) chosen = hand[0]; if (keys.digit2Key.wasPressedThisFrame) chosen = hand[1];
                if (keys.digit3Key.wasPressedThisFrame) chosen = hand[2]; if (keys.digit4Key.wasPressedThisFrame) chosen = hand[3];
                if (keys.escapeKey.wasPressedThisFrame) chosen = null;
            }
            if (mouse == null) return;
            if (mouse.rightButton.wasPressedThisFrame) chosen = null;
            if (!mouse.leftButton.wasPressedThisFrame) return;
            Vector2 at = mouse.position.ReadValue(), gui = new Vector2(at.x, Screen.height - at.y);
            for (int i = 0; i < 4 && i < hand.Count; i++) if (slots[i].Contains(gui)) { chosen = hand[i]; return; }
            if (chosen != null && Ground(at, out var p) && match.Play(team, chosen, p)) chosen = null;
        }

        static bool Ground(Vector2 screen, out Vector3 point)
        {
            var ray = Camera.main.ScreenPointToRay(screen); point = default;
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return false;
            float t = -ray.origin.y / ray.direction.y; if (t <= 0f) return false;
            point = ray.origin + ray.direction * t; return true;
        }

        void Box(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

        void OnGUI()
        {
            if (match == null) return;
            if (white == null)
            {
                white = Texture2D.whiteTexture;
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = true };
                big = new GUIStyle(label) { fontSize = 34 };
            }
            var cam = Camera.main;
            foreach (var e in Entity.All)
            {
                if (e.untargetable && !e.building || e.Aim == null) continue;
                Vector3 s = cam.WorldToScreenPoint(e.Aim.position + Vector3.up * (e.card.aimHeight * 0.6f + 0.4f)); if (s.z <= 0f) continue;
                float w = e.building ? 70f : e.card.big ? 56f : 36f; var r = new Rect(s.x - w / 2f, Screen.height - s.y, w, 6f);
                Box(r, new Color(0f, 0f, 0f, 0.6f)); r.width *= e.health / e.maxHealth; Box(r, e.team == team ? new Color(0.3f, 0.7f, 1f) : new Color(1f, 0.35f, 0.3f));
            }

            int secs = Mathf.Max(0, Mathf.CeilToInt(match.TimeLeft));
            GUI.Label(new Rect(Screen.width / 2f - 150f, 8f, 300f, 30f), (match.Overtime ? "연장 " : "") + $"{secs / 60}:{secs % 60:00}   탑 {match.sides[1 - team].TowersLost} : {match.sides[team].TowersLost}", label);
            if (match.Over) GUI.Label(new Rect(0f, Screen.height / 2f - 40f, Screen.width, 80f), match.Winner < 0 ? "무승부" : match.Winner == team ? "승리" : "패배", big);

            var side = match.sides[team]; float cw = 130f, ch = 78f, gap = 10f, left = Screen.width / 2f - (cw * 4f + gap * 3f) / 2f, top = Screen.height - ch - 44f;
            for (int i = 0; i < 4 && i < side.hand.Count; i++)
            {
                var c = side.hand[i]; var r = slots[i] = new Rect(left + i * (cw + gap), top, cw, ch); bool can = side.energy >= c.cost;
                Box(r, c == chosen ? new Color(0.95f, 0.8f, 0.25f, 0.95f) : can ? new Color(0.16f, 0.2f, 0.28f, 0.92f) : new Color(0.12f, 0.12f, 0.14f, 0.75f));
                GUI.color = can ? Color.white : new Color(1f, 1f, 1f, 0.5f); if (c == chosen) GUI.color = Color.black;
                GUI.Label(r, $"[{i + 1}] {c.title}\n{c.cost}", label); GUI.color = Color.white;
            }
            if (side.queue.Count > 0) GUI.Label(new Rect(left - 150f, top, 140f, ch), "다음\n" + side.queue[0].title, label);
            var bar = new Rect(left, Screen.height - 34f, cw * 4f + gap * 3f, 22f);
            Box(bar, new Color(0f, 0f, 0f, 0.6f)); var fill = bar; fill.width *= side.energy / match.maxEnergy; Box(fill, new Color(0.75f, 0.3f, 0.95f));
            GUI.Label(bar, $"{Mathf.FloorToInt(side.energy)} / {match.maxEnergy:0}", label);
            if (chosen != null && !match.Over) GUI.Label(new Rect(0f, top - 34f, Screen.width, 28f), chosen.title + ": 놓을 곳을 클릭 (우클릭 취소)", label);
        }
    }
}
