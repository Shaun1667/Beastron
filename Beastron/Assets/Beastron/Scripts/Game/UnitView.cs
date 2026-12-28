using Beastron.Units;
using UnityEngine;

namespace Beastron.Game
{
    /// <summary>
    /// Shows what a unit does with whatever moves its model: an Animator with the game controller (Speed, Attacking, Dead), or the scripts of a machine or building
    /// (their targets, folded, dead). It also keeps the time of the blows: <see cref="Hit"/> is raised at the moment the model lands one or lets a shot go, whether a
    /// machine's own script says so, a swing of the animator reaches its point, or (for models that only loop an attack) the card's interval has passed.
    /// </summary>
    public class UnitView : MonoBehaviour
    {
        /// <summary>A blow lands or a shot leaves: from where, and which part of the card's damage it carries.</summary>
        public event System.Action<Vector3, float> Hit;

        CardData card; Entity foe, me; Transform muzzle;
        Animator animator; IMachine machine;
        RailTurret rail; TowerGun gun; ReactorCore reactor; WatchTower watch; SpiritAltar altar; DroneFlight drone; ScrapCannon cannon; ScrapRam ram; WalkerGuns guns;
        DrillRam drill; DragonFlight dragon;
        bool paced, swung; int swing; int[] states; float clock, next, rate = 1f;

        static readonly int Speed = Animator.StringToHash("Speed"), Attacking = Animator.StringToHash("Attacking"), Dead = Animator.StringToHash("Dead");

        public void Init(CardData data)
        {
            card = data;
            // the rig tests' drivers are not part of a unit in play
            foreach (var d in GetComponents<Beastron.Dev.MachineDemo>()) Destroy(d);
            foreach (var d in GetComponents<Beastron.Dev.RigTestMotion>()) Destroy(d);
            if (TryGetComponent(out animator) && card.controller != null) { animator.runtimeAnimatorController = card.controller; animator.applyRootMotion = false; } else animator = null;
            machine = GetComponent<IMachine>();
            TryGetComponent(out rail); TryGetComponent(out gun); TryGetComponent(out reactor); TryGetComponent(out watch); TryGetComponent(out altar); TryGetComponent(out drone);
            TryGetComponent(out cannon); TryGetComponent(out ram); TryGetComponent(out guns); TryGetComponent(out drill); TryGetComponent(out dragon);

            // machines show their shots and blows themselves, at the card's pace
            float every = card.interval;
            if (rail != null) { rail.interval = every; rail.Fired += (from, to) => Raise(from, 1f); paced = true; }
            if (gun != null) { gun.interval = every; gun.Fired += (from, to) => Raise(from, 1f); paced = true; }
            if (reactor != null) { reactor.interval = every; reactor.Fired += (from, to) => Raise(from, 1f); paced = true; }
            if (watch != null) { watch.interval = every; watch.Fired += (from, to) => Raise(from, 1f); paced = true; }
            if (altar != null) { altar.interval = every; altar.Fired += (from, to) => Raise(from, 1f); paced = true; }
            if (cannon != null) { cannon.interval = every; cannon.Fired += (from, to) => Raise(from, 1f); paced = true; }
            if (drone != null)
            {
                // a burst of three for one interval
                drone.burst = 3; drone.shotInterval = Mathf.Min(0.1f, every / 6f); drone.burstPause = every - 2f * drone.shotInterval;
                drone.Fired += (from, to, which) => Raise(from, 1f / 3f); paced = true;
            }
            if (ram != null) { ram.pause = Mathf.Max(0.02f, every - ram.windUp - ram.strikeTime - ram.holdTime - ram.recoverTime); ram.Struck += at => Raise(at, 1f); paced = true; }
            if (drill != null) { drill.thrustTime = every; drill.Struck += at => Raise(at, 1f); paced = true; }

            states = new int[card.swings.Length];
            for (int i = 0; i < states.Length; i++) states[i] = Animator.StringToHash(card.swings[i].state);
            var bow = GetComponentInChildren<HeldBow>(); var barrel = GetComponentInChildren<SpinBarrel>();
            muzzle = bow != null ? bow.transform : barrel != null ? barrel.transform : null;
            if (dragon != null && card.shot == Shot.Flame) gameObject.AddComponent<FlameStream>().Init(dragon, () => foe != null && foe.Alive ? foe.Aim : null);
        }

        void Raise(Vector3 from, float share) { if (foe != null) Hit?.Invoke(from, share); }

        Vector3 Muzzle
        {
            get
            {
                if (dragon != null) return dragon.Mouth;
                if (muzzle != null) return muzzle.position;
                if (me == null) me = GetComponent<Entity>();
                return me != null && me.Aim != null ? me.Aim.position : transform.position;
            }
        }

        /// <summary>Metres per second along the ground.</summary>
        public void Move(float speed) { if (animator != null) animator.SetFloat(Speed, speed); }

        /// <summary>1 = blows at the card's interval; more = faster.</summary>
        public void SetRate(float value) { rate = Mathf.Max(0.1f, value); if (animator != null) animator.speed = foe != null ? rate : 1f; }

        /// <summary>Whom it fights now; null = nobody.</summary>
        public void Fight(Entity target)
        {
            Transform at = target != null ? target.Aim : null;
            if (target != null && foe == null)
            {
                // the first blow comes after half the interval
                swung = false; clock = 0f;
                next = card.swings.Length > 0 ? Mathf.Max(0f, card.interval * 0.5f - card.swings[swing].windup) : card.interval * 0.5f;
            }
            foe = target;
            if (animator != null) { animator.SetBool(Attacking, target != null); animator.speed = target != null ? rate : 1f; }
            if (rail != null) rail.target = at; if (gun != null) gun.target = at; if (reactor != null) reactor.target = at; if (watch != null) watch.target = at;
            if (altar != null) altar.target = at; if (drone != null) drone.target = at; if (cannon != null) cannon.target = at; if (guns != null) guns.target = at;
            if (ram != null) { ram.target = at; ram.attacking = target != null; }
            if (drill != null) drill.ramming = target != null;
            if (dragon != null) dragon.target = at;
        }

        void Update()
        {
            if (paced || foe == null) return;
            clock += Time.deltaTime * rate;
            if (card.swings.Length == 0)
            {
                if (clock >= next) { next += card.interval; Raise(Muzzle, 1f); }
                return;
            }
            // a swing is begun so that it lands on time
            if (!swung && clock >= next) { swung = true; if (animator != null) animator.CrossFadeInFixedTime(states[swing], 0.1f, 0, 0f); }
            if (swung && clock >= next + card.swings[swing].windup)
            {
                Raise(Muzzle, 1f);
                next += card.interval; swung = false; swing = (swing + 1) % states.Length;
            }
        }

        /// <summary>Folded up while it is being placed.</summary>
        public void Fold(bool folded)
        {
            if (rail != null) rail.folded = folded; if (gun != null) gun.folded = folded; if (reactor != null) reactor.folded = folded;
            if (watch != null) watch.folded = folded; if (altar != null) altar.folded = folded;
        }

        /// <summary>Under the ground (the drill).</summary>
        public void Bury(bool under, bool atOnce = false) { if (drill == null) return; if (atOnce) drill.SetDug(under ? 1f : 0f); else drill.buried = under; }
        public float Dug => drill != null ? drill.Dug : 0f;

        public void Die()
        {
            Fight(null);
            if (animator != null) { animator.speed = 1f; animator.SetBool(Dead, true); }
            if (machine != null) machine.Dead = true;
        }

        /// <summary>Stands again (a scrap bot that has just been put together).</summary>
        public void Plant() { machine?.Plant(); }
    }
}
