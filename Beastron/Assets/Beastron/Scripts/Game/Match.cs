using System.Collections;
using System.Collections.Generic;
using Beastron.Units;
using UnityEngine;

namespace Beastron.Game
{
    /// <summary>
    /// One game of the prototype: builds both sides' towers and cores, charges the summoning resource, keeps each side's hand of four cards, puts played cards on the
    /// field and decides who wins (design document 4-1 to 4-5). Team 0 is the player (robots), team 1 the opponent (beastfolk).
    /// </summary>
    public class Match : MonoBehaviour
    {
        [System.Serializable]
        public class Side
        {
            public CardData tower, core;
            public CardData[] deck;
            [System.NonSerialized] public float energy;
            [System.NonSerialized] public List<CardData> hand = new List<CardData>(), queue = new List<CardData>();
            [System.NonSerialized] public Entity left, right, heart;
            public int TowersLost => (left != null && left.Alive ? 0 : 1) + (right != null && right.Alive ? 0 : 1);
        }

        public Side[] sides = new Side[2];
        [Tooltip("What the Titan's wreck turns into: the head bot, then the cannon bot.")]
        public CardData[] scrapBots = new CardData[2];
        public float length = 180f, overtime = 120f, startEnergy = 5f, maxEnergy = 10f, chargeTime = 2.8f;
        [Tooltip("For tests: the computer plays the player's cards too.")]
        public bool autoPlay;

        public float TimeLeft { get; private set; }
        public bool Overtime { get; private set; }
        public bool Over { get; private set; }
        /// <summary>0 or 1; -1 while it is running or for a draw.</summary>
        public int Winner { get; private set; } = -1;
        public int Played { get; private set; }
        /// <summary>The models are drawn and the match runs; before that <see cref="Loading"/> goes from 0 to 1.</summary>
        public bool Ready { get; private set; }
        public float Loading { get; private set; }

        readonly UnitPool pool = new UnitPool();

        IEnumerator Start()
        {
            TimeLeft = length;
            var eye = Camera.main != null ? Camera.main.transform : null; Vector3 seen = eye != null ? eye.position + Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized * 9f : Vector3.zero; seen.y = 0f;
            var cards = new List<CardData>(); foreach (var s in sides) { cards.Add(s.tower); cards.Add(s.core); cards.AddRange(s.deck); }
            cards.AddRange(scrapBots);
            yield return pool.Warm(cards, seen, p => Loading = p);
            Begin(); Ready = true;
        }

        void Begin()
        {
            for (int t = 0; t < 2; t++)
            {
                var s = sides[t]; s.energy = startEnergy; float f = Arena.Forward(t);
                s.left = Spawn(s.tower, t, new Vector3(-Arena.LaneX, 0f, -f * Arena.TowerZ), 0f);
                s.right = Spawn(s.tower, t, new Vector3(Arena.LaneX, 0f, -f * Arena.TowerZ), 0f);
                s.heart = Spawn(s.core, t, new Vector3(0f, 0f, -f * Arena.CoreZ), 0f);
                s.heart.GetComponent<UnitBrain>().dormant = true;
                // shuffled; four in the hand, the rest wait their turn
                var cards = new List<CardData>(s.deck);
                for (int i = cards.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (cards[i], cards[j]) = (cards[j], cards[i]); }
                for (int i = 0; i < cards.Count; i++) (i < 4 ? s.hand : s.queue).Add(cards[i]);
            }
        }

        void Update()
        {
            if (!Ready || Over) return;
            float dt = Time.deltaTime; TimeLeft -= dt;
            float rate = (Overtime || TimeLeft <= 60f ? 2f : 1f) / chargeTime;
            foreach (var s in sides) s.energy = Mathf.Min(maxEnergy, s.energy + rate * dt);
            for (int t = 0; t < 2; t++)
            {
                var s = sides[t];
                if (!s.heart.Alive) { End(1 - t); return; }
                if (s.TowersLost > 0) s.heart.GetComponent<UnitBrain>().dormant = false;
            }
            int lead = sides[1].TowersLost - sides[0].TowersLost;      // > 0: team 0 has taken more towers
            if (Overtime && lead != 0) { End(lead > 0 ? 0 : 1); return; }
            if (TimeLeft > 0f) return;
            if (!Overtime) { if (lead != 0) End(lead > 0 ? 0 : 1); else { Overtime = true; TimeLeft = overtime; } return; }
            // still level: whoever holds the most damaged building loses
            float worst0 = Worst(0), worst1 = Worst(1);
            End(Mathf.Approximately(worst0, worst1) ? -1 : worst0 < worst1 ? 1 : 0);
        }

        float Worst(int team)
        {
            float low = 1f; var s = sides[team];
            foreach (var e in new[] { s.left, s.right, s.heart }) if (e != null && e.Alive) low = Mathf.Min(low, e.health / e.maxHealth);
            return low;
        }

        void End(int winner) { Over = true; Winner = winner; }

        public bool TowerDown(int team, bool left) { var e = left ? sides[team].left : sides[team].right; return e == null || !e.Alive; }

        public bool CanPlay(int team, CardData card, Vector3 at)
        {
            if (!Ready || Over || card == null || !sides[team].hand.Contains(card) || sides[team].energy < card.cost) return false;
            if (card.type == CardType.Spell) return Arena.Inside(at);
            return Arena.CanDeploy(team, at, TowerDown(1 - team, true), TowerDown(1 - team, false));
        }

        /// <summary>Plays a card from the hand at a place on the ground; false if it may not be played there or cannot be paid.</summary>
        public bool Play(int team, CardData card, Vector3 at)
        {
            if (!CanPlay(team, card, at)) return false;
            var s = sides[team]; s.energy -= card.cost; at.y = 0f;
            int slot = s.hand.IndexOf(card); s.queue.Add(card); s.hand[slot] = s.queue[0]; s.queue.RemoveAt(0); Played++;
            if (card.type == CardType.Spell) { Cast(team, card, at); return true; }
            for (int i = 0; i < card.count; i++)
            {
                // several of a kind stand in a ring
                Vector3 off = card.count > 1 ? Quaternion.Euler(0f, 360f * i / card.count, 0f) * Vector3.forward * (card.radius * 1.6f) : Vector3.zero;
                Spawn(card, team, at + off, card.deployTime);
            }
            Effects.Ring(at, card.radius * 2f + 0.5f, team == 0 ? new Color(0.4f, 0.8f, 1f) : new Color(1f, 0.5f, 0.3f), 0.5f);
            return true;
        }

        /// <summary>Puts one unit or building of a card on the field without paying for it.</summary>
        public Entity Spawn(CardData card, int team, Vector3 at, float deployTime)
        {
            var go = pool.Take(card, at, Quaternion.Euler(0f, team == 0 ? 0f : 180f, 0f));
            return Adopt(go, card, team, deployTime);
        }

        /// <summary>Makes a model that already stands on the field a unit of this game.</summary>
        public Entity Adopt(GameObject go, CardData card, int team, float deployTime)
        {
            go.name = card.title + (team == 0 ? " (0)" : " (1)");
            var e = go.AddComponent<Entity>(); e.Init(card, team);
            var view = go.AddComponent<UnitView>(); view.Init(card);
            go.AddComponent<UnitBrain>().Init(e, view, this, deployTime);
            return e;
        }

        /// <summary>A spell's effect at a place on the ground.</summary>
        public void Cast(int team, CardData card, Vector3 at)
        {
            float radius = card.splash * Arena.Tile;
            Effects.Ring(at, radius, new Color(0.9f, 0.7f, 0.3f), 0.6f);
            foreach (var e in Entity.All.ToArray())
            {
                if (e.team == team || e.untargetable || card.targets == Targets.Ground && e.Flying) continue;
                if (Arena.Flat(e.transform.position, at) > radius + e.Radius) continue;
                e.Damage(card.damage * (e.building ? 0.35f : 1f), null);
                if (card.special == Special.Slam && e.Alive) { Vector3 away = e.transform.position - at; away.y = 0f; e.Knock((away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) * (1.5f * Arena.Tile)); }
            }
        }

        /// <summary>Called by a unit that has just been destroyed: its wreck is cleared away, or put together again.</summary>
        public void Fallen(Entity e)
        {
            if (e.card.special == Special.WreckBots && e.TryGetComponent<WreckRebuild>(out var wreck)) StartCoroutine(Rebuild(e, wreck));
            else if (pool.Keeps(e.card)) StartCoroutine(Rest(e.gameObject, e.card));
            else Destroy(e.gameObject, e.building ? 6f : 4f);
        }

        IEnumerator Rest(GameObject body, CardData card)
        {
            yield return new WaitForSeconds(4f);
            if (body != null) pool.Return(body, card);
        }

        IEnumerator Rebuild(Entity titan, WreckRebuild wreck)
        {
            float waited = 0f;
            while (!wreck.Done && waited < 12f) { waited += Time.deltaTime; yield return null; }
            for (int i = 0; i < wreck.pieces.Length && i < scrapBots.Length; i++)
            {
                var bot = wreck.pieces[i].made; if (bot == null || scrapBots[i] == null) continue;
                wreck.pieces[i].made = null;      // from here on it is a unit of its own
                if (!Over) Adopt(bot, scrapBots[i], titan.team, 0f); else Destroy(bot, 4f);
            }
            Destroy(titan.gameObject, 3f);
        }
    }
}
