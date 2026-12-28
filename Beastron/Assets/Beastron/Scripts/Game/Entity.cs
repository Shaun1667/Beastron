using System.Collections.Generic;
using UnityEngine;

namespace Beastron.Game
{
    /// <summary>Anything on the battlefield that has health: a unit, a card building, a tower or a core.</summary>
    public class Entity : MonoBehaviour
    {
        public static readonly List<Entity> All = new List<Entity>();

        public int team;
        public CardData card;
        public float health, maxHealth;
        public bool building;
        /// <summary>Not yet placed, under the ground, or a wreck: nobody aims at it.</summary>
        public bool untargetable;
        /// <summary>Others aim here.</summary>
        public Transform Aim { get; private set; }
        public bool Alive => health > 0f;
        public bool Flying => card.flying;
        public float Radius => card.radius;
        public float StunnedUntil { get; private set; }
        public Entity LastAttacker { get; private set; }

        public event System.Action<Entity> Died;

        Vector3 shove; float shoveTime;

        public void Init(CardData data, int side)
        {
            card = data; team = side; health = maxHealth = data.health; building = data.type == CardType.Building;
            Aim = new GameObject("Aim").transform; Aim.SetParent(transform, false); Aim.localPosition = Vector3.up * data.aimHeight;
            All.Add(this);
        }

        public void Damage(float amount, Entity from)
        {
            if (!Alive || amount <= 0f) return;
            health -= amount; if (from != null) LastAttacker = from;
            if (health <= 0f) { health = 0f; All.Remove(this); untargetable = true; Died?.Invoke(this); }
        }

        public void Stun(float seconds) { StunnedUntil = Mathf.Max(StunnedUntil, Time.time + seconds); }

        /// <summary>Thrown this far along the ground; big units and buildings stay where they are.</summary>
        public void Knock(Vector3 by) { if (building || card.big) return; by.y = 0f; shove = by / 0.25f; shoveTime = 0.25f; Stun(0.35f); }

        void Update()
        {
            if (shoveTime <= 0f) return;
            float dt = Mathf.Min(Time.deltaTime, shoveTime); shoveTime -= dt;
            Vector3 p = transform.position + shove * dt;
            p.x = Mathf.Clamp(p.x, -Arena.HalfWidth + 0.5f, Arena.HalfWidth - 0.5f); p.z = Mathf.Clamp(p.z, -Arena.HalfLength + 0.5f, Arena.HalfLength - 0.5f);
            transform.position = p;
        }

        void OnDestroy() { All.Remove(this); }

        /// <summary>Metres between the two, edge to edge, along the ground.</summary>
        public float Gap(Entity other) => Arena.Flat(transform.position, other.transform.position) - Radius - other.Radius;
    }
}
