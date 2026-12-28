using UnityEngine;

namespace Beastron.Game
{
    public enum CardType { Unit, Building, Spell }
    public enum Targets { Ground, GroundAndAir, BuildingsOnly, None }
    /// <summary>What a card does beyond walking up and hitting.</summary>
    public enum Special
    {
        None,
        /// <summary>Wolf: a kill makes it stronger and faster.</summary>
        AwakenOnKill,
        /// <summary>Bear: hits faster below half health.</summary>
        AwakenLowHealth,
        /// <summary>Boar: the first hit after a run is doubled.</summary>
        ChargeFirstHit,
        /// <summary>Drill: travels under the ground and comes up at a building.</summary>
        Burrow,
        /// <summary>Titan: two small bots rebuild from its wreck.</summary>
        WreckBots,
        /// <summary>Railgun: hits everything on the line.</summary>
        Pierce,
        /// <summary>Earth slam: damage and knockback on the ground.</summary>
        Slam,
    }

    /// <summary>What flies from a ranged attacker to its target.</summary>
    public enum Shot { None, Bullet, Arrow, Shell, Bolt, Beam, Flame }

    /// <summary>One blow of an animator unit: the state that shows it, and the seconds from its start to the moment it lands.</summary>
    [System.Serializable]
    public struct Swing { public string state; public float windup; }

    /// <summary>One card of the design document (3-5): distances in tiles, times in seconds; health and damage for one of <see cref="count"/>.</summary>
    [CreateAssetMenu(menuName = "Beastron/Card")]
    public class CardData : ScriptableObject
    {
        public string title;
        public CardType type;
        public int cost = 3, count = 1;
        public GameObject prefab;
        [Tooltip("Animator units: the controller with Speed, Attacking and Dead.")]
        public RuntimeAnimatorController controller;
        public float health = 500f, damage = 100f, interval = 1f;
        [Tooltip("In tiles from edge to edge; melee is 0.8.")]
        public float range = 0.8f;
        [Tooltip("Tiles per second: slow 0.75, medium 1, fast 1.5, very fast 2.")]
        public float speed = 1f;
        public bool flying, big;
        public Targets targets = Targets.Ground;
        public Special special;
        [Tooltip("Tiles around the point that is hit; 0 = one target.")]
        public float splash;
        [Tooltip("Buildings: seconds until it has worn down; 0 = stays.")]
        public float lifetime;
        public float deployTime = 1f;
        [Tooltip("Metres: how wide it stands, and how high above the ground others aim at it.")]
        public float radius = 0.6f, aimHeight = 1.2f;
        [Tooltip("Ranged: what flies, and how fast in metres per second. Damage is dealt when it arrives.")]
        public Shot shot; public float shotSpeed = 40f;
        [Tooltip("Shown as the shot; none = a plain shape.")]
        public Mesh shotMesh; public Material shotMaterial;
        [Tooltip("Animator units: the blows, one after another. None = the attack state loops and a hit lands every interval.")]
        public Swing[] swings = new Swing[0];
    }
}
