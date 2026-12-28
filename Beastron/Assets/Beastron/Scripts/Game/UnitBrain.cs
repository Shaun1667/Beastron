using UnityEngine;

namespace Beastron.Game
{
    /// <summary>
    /// Decides what a unit or building does, by the rules of the design document (4-5): it waits out its deploy time, looks for the nearest enemy it may attack within
    /// sight, walks there (over a bridge if it has to), and strikes every <see cref="CardData.interval"/> seconds once in range; with nobody in sight it heads for the
    /// nearest enemy building. The blows come from <see cref="UnitView"/>, at the moment the model lands one or lets a shot go; a shot deals its damage when it arrives.
    /// </summary>
    public class UnitBrain : MonoBehaviour
    {
        /// <summary>A core sleeps until one of its towers falls or it is hit.</summary>
        public bool dormant;
        public bool Awakened { get; private set; }
        public Entity Target => target;
        /// <summary>Blows dealt, and how many of them had to be dealt without the model (it showed none in time).</summary>
        public int Strikes { get; private set; }
        public int Late { get; private set; }

        Entity me, target, shown; CardData card; UnitView view; Match match;
        float deploy, since, look, run, emerge; bool fighting, under;

        public void Init(Entity entity, UnitView unitView, Match owner, float deployTime)
        {
            me = entity; card = entity.card; view = unitView; match = owner; deploy = deployTime;
            me.untargetable = deploy > 0f; view.Fold(deploy > 0f);
            if (card.special == Special.Burrow) { under = true; view.Bury(true, true); }
            me.Died += e => { view.Die(); match.Fallen(me); };
            view.Hit += OnHit;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (me == null || !me.Alive || match == null || match.Over) { if (me != null && me.Alive && match != null && match.Over) { view.Move(0f); view.Fight(null); } return; }
            if (deploy > 0f) { deploy -= dt; if (deploy <= 0f) { view.Fold(false); me.untargetable = under; } return; }
            if (me.building && card.lifetime > 0f) { me.Damage(me.maxHealth / card.lifetime * dt, null); if (!me.Alive) return; }
            if (dormant) { if (me.health < me.maxHealth) dormant = false; else return; }
            if (card.special == Special.AwakenLowHealth && !Awakened && me.health <= me.maxHealth * 0.5f) Awaken();
            if (Time.time < me.StunnedUntil) { view.Move(0f); Stop(); target = null; return; }

            look -= dt;
            if (target == null || !target.Alive || target.untargetable || look <= 0f && !fighting) { target = Find(); look = 0.25f; }
            float reach = Mathf.Max(card.range, Arena.Melee * (card.big ? 1.5f : 1f)) * Arena.Tile;
            if (card.targets == Targets.None) target = null;

            if (target != null && me.Gap(target) <= reach && emerge <= 0f && !Surfacing())
            {
                Face(target.transform.position, dt, 540f); view.Move(0f);
                if (!fighting) { fighting = true; since = 0f; }
                if (shown != target) { shown = target; view.Fight(target); }
                since += dt;
                if (since > Interval * 1.5f + 0.5f) { Late++; Strike(me.Aim.position, 1f); }      // the rules do not wait for a model that cannot show its blow
                return;
            }
            Stop();
            if (me.building || card.speed <= 0f) return;
            if (emerge > 0f) { emerge -= dt; view.Move(0f); if (emerge <= 0f) me.untargetable = false; return; }

            Vector3 goal = target != null ? target.transform.position : transform.position + Vector3.forward * Arena.Forward(me.team);
            Vector3 next = Arena.NextPoint(transform.position, goal, card.flying), step = next - transform.position; step.y = 0f;
            float speed = card.speed * Arena.Tile * (Awakened && card.special == Special.AwakenOnKill ? 1.15f : 1f);
            Vector3 move = step.magnitude > 0.05f ? step.normalized * speed : Vector3.zero;
            if (!under) move += Apart() * 1.5f;
            if (move.sqrMagnitude > 0.01f)
            {
                Face(transform.position + move, dt, 360f);
                Vector3 p = transform.position + move * dt; p.y = 0f;
                p.x = Mathf.Clamp(p.x, -Arena.HalfWidth + 0.5f, Arena.HalfWidth - 0.5f); p.z = Mathf.Clamp(p.z, -Arena.HalfLength + 0.5f, Arena.HalfLength - 0.5f);
                transform.position = p; run += speed * dt;
            }
            view.Move(move.magnitude);
        }

        float Interval => card.special == Special.AwakenLowHealth && Awakened ? 1.1f : card.interval;

        // the drill comes up in front of its building and needs a moment for that
        bool Surfacing()
        {
            if (!under) return false;
            under = false; view.Bury(false); emerge = 2.4f; view.Move(0f);
            return true;
        }

        void Stop() { if (fighting) { fighting = false; shown = null; view.Fight(null); } }

        void Awaken()
        {
            Awakened = true; me.Stun(0.5f); Effects.Ring(transform.position, 1.5f, new Color(1f, 0.55f, 0.1f));
            view.SetRate(card.interval / Interval);
        }

        // the model lands a blow or lets a shot go
        void OnHit(Vector3 from, float share)
        {
            if (!fighting || !me.Alive || target == null || !target.Alive || match.Over || Time.time < me.StunnedUntil) return;
            Strike(from, share);
        }

        void Face(Vector3 at, float dt, float degrees)
        {
            if (me.building) return;
            Vector3 d = at - transform.position; d.y = 0f; if (d.sqrMagnitude < 0.0004f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degrees * dt);
        }

        bool May(Entity e)
        {
            if (e == me || e.team == me.team || !e.Alive || e.untargetable) return false;
            switch (card.targets)
            {
                case Targets.Ground: return !e.Flying;
                case Targets.GroundAndAir: return true;
                case Targets.BuildingsOnly: return e.building;
                default: return false;
            }
        }

        Entity Find()
        {
            Entity near = null, anyBuilding = null; float best = float.MaxValue, bestBuilding = float.MaxValue;
            float sight = me.building ? card.range * Arena.Tile : Arena.Sight;
            foreach (var e in Entity.All)
            {
                if (!May(e)) continue;
                float gap = me.Gap(e);
                if (gap <= sight && gap < best) { best = gap; near = e; }
                if (e.building && gap < bestBuilding) { bestBuilding = gap; anyBuilding = e; }
            }
            return near != null ? near : me.building ? null : anyBuilding;
        }

        // keeps units of one side from standing in each other
        Vector3 Apart()
        {
            Vector3 push = Vector3.zero;
            foreach (var e in Entity.All)
            {
                if (e == me || e.Flying != me.Flying || e.untargetable && !e.building) continue;
                Vector3 d = transform.position - e.transform.position; d.y = 0f; float room = me.Radius + e.Radius, far = d.magnitude;
                if (far < room && far > 0.001f) push += d / far * (room - far) / room;
            }
            return push;
        }

        void Strike(Vector3 from, float share)
        {
            if (target == null || !target.Alive) return;
            since = 0f; Strikes++;
            float damage = card.damage * share;
            if (card.special == Special.AwakenOnKill && Awakened) damage *= 1.3f;
            if (card.special == Special.ChargeFirstHit && run >= 3f * Arena.Tile) { damage *= 2f; Effects.Ring(target.transform.position, 1.2f, Color.white, 0.25f); }
            run = 0f;
            Vector3 to = target.Aim.position;
            Color color = me.team == 0 ? new Color(1f, 0.35f, 0.25f) : new Color(1f, 0.85f, 0.35f);
            if (card.special == Special.Pierce)
            {
                Vector3 along = to - transform.position; along.y = 0f; along.Normalize(); float length = card.range * Arena.Tile + me.Radius;
                Effects.Tracer(from, from + (to - from).normalized * length, color, 0.22f, 0.18f);
                foreach (var e in Entity.All.ToArray())
                {
                    if (!May(e)) continue;
                    Vector3 d = e.transform.position - transform.position; d.y = 0f; float t = Vector3.Dot(d, along);
                    if (t > 0f && t <= length + e.Radius && (d - along * t).magnitude <= e.Radius + 0.4f) Hit(e, damage);
                }
                return;
            }
            if (card.shot == Shot.None || card.shot == Shot.Beam || card.shot == Shot.Flame) { Land(target, target.transform.position, damage, color); return; }
            Projectile.Launch(card, from, target, color, (e, at) => Land(e, at, damage, color));
        }

        // a blow or a shot arrives: at one target, or at everything around the point
        void Land(Entity e, Vector3 at, float damage, Color color)
        {
            if (card.splash > 0f)
            {
                at.y = 0f; if (card.shot != Shot.Flame) Effects.Ring(at, card.splash * Arena.Tile, color, 0.3f);
                foreach (var o in Entity.All.ToArray()) if (May(o) && Arena.Flat(o.transform.position, at) <= card.splash * Arena.Tile + o.Radius) Hit(o, damage);
            }
            else if (e != null && e.Alive) Hit(e, damage);
        }

        void Hit(Entity e, float damage)
        {
            e.Damage(damage, me);
            if (!e.Alive && card.special == Special.AwakenOnKill && !Awakened) Awaken();
        }
    }
}
