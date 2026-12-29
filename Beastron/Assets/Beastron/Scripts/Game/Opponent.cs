using UnityEngine;

namespace Beastron.Game
{
    /// <summary>A simple computer player for the prototype: now and then it plays a card it can pay for, units behind its own towers on the lane that is under
    /// attack (or a random one), buildings in front of its core, spells on a group of enemies.</summary>
    public class Opponent : MonoBehaviour
    {
        public Match match;
        public int team = 1;
        [Tooltip("Seconds between two looks at the hand.")]
        public Vector2 think = new Vector2(1.2f, 2.8f);
        [Tooltip("It keeps this much in reserve unless the resource is nearly full.")]
        public float reserve = 2f;

        float wait = 2f;

        void Update()
        {
            if (match == null || !match.Ready || match.Over || team == 0 && !match.autoPlay) return;
            wait -= Time.deltaTime; if (wait > 0f) return;
            wait = Random.Range(think.x, think.y);
            var side = match.sides[team]; float f = Arena.Forward(team);
            var card = side.hand[Random.Range(0, side.hand.Count)];
            if (side.energy < card.cost || side.energy < card.cost + reserve && side.energy < match.maxEnergy - 0.5f) return;

            // the lane where enemies have come closest to our end
            float lane = Random.value < 0.5f ? -1f : 1f, deepest = float.MaxValue; Entity threat = null;
            foreach (var e in Entity.All)
            {
                if (e.team == team || e.building || e.untargetable) continue;
                float ahead = e.transform.position.z * f;
                if (ahead < deepest) { deepest = ahead; threat = e; }
            }
            if (threat != null && deepest < 0f) lane = Mathf.Sign(threat.transform.position.x == 0f ? lane : threat.transform.position.x);

            Vector3 at;
            if (card.type == CardType.Spell)
            {
                // the enemy with the most company around it
                Entity middle = null; int most = 1;
                foreach (var e in Entity.All)
                {
                    if (e.team == team || e.building || e.Flying || e.untargetable) continue;
                    int near = 0; foreach (var o in Entity.All) if (o.team != team && !o.building && !o.Flying && Arena.Flat(o.transform.position, e.transform.position) < card.splash * Arena.Tile) near++;
                    if (near > most) { most = near; middle = e; }
                }
                if (middle == null) return;
                at = middle.transform.position;
            }
            else if (card.type == CardType.Building) at = new Vector3(lane * Arena.LaneX * 0.45f, 0f, -f * (Arena.TowerZ - 2f * Arena.Tile));
            else at = new Vector3(lane * Arena.LaneX + Random.Range(-2f, 2f), 0f, -f * Random.Range(Arena.River + 2f * Arena.Tile, Arena.TowerZ + Arena.Tile));
            match.Play(team, card, at);
        }
    }
}
