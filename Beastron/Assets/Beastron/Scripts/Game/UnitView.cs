using Beastron.Units;
using UnityEngine;

namespace Beastron.Game
{
    /// <summary>Shows what a unit does with whatever moves its model: an Animator with the game controller (Speed, Attacking, Dead),
    /// or the scripts of a machine or building (their targets, folded, dead).</summary>
    public class UnitView : MonoBehaviour
    {
        Animator animator; IMachine machine;
        RailTurret rail; TowerGun gun; ReactorCore reactor; WatchTower watch; SpiritAltar altar; DroneFlight drone; ScrapCannon cannon; ScrapRam ram; WalkerGuns guns;
        DrillRam drill; DragonFlight dragon;

        static readonly int Speed = Animator.StringToHash("Speed"), Attacking = Animator.StringToHash("Attacking"), Dead = Animator.StringToHash("Dead");

        public void Init(CardData card)
        {
            // the rig tests' drivers are not part of a unit in play
            foreach (var d in GetComponents<Beastron.Dev.MachineDemo>()) Destroy(d);
            foreach (var d in GetComponents<Beastron.Dev.RigTestMotion>()) Destroy(d);
            if (TryGetComponent(out animator) && card.controller != null) { animator.runtimeAnimatorController = card.controller; animator.applyRootMotion = false; } else animator = null;
            machine = GetComponent<IMachine>();
            TryGetComponent(out rail); TryGetComponent(out gun); TryGetComponent(out reactor); TryGetComponent(out watch); TryGetComponent(out altar); TryGetComponent(out drone);
            TryGetComponent(out cannon); TryGetComponent(out ram); TryGetComponent(out guns); TryGetComponent(out drill); TryGetComponent(out dragon);
        }

        /// <summary>Metres per second along the ground.</summary>
        public void Move(float speed) { if (animator != null) animator.SetFloat(Speed, speed); }

        /// <summary>Whom it fights now; null = nobody.</summary>
        public void Fight(Entity target)
        {
            Transform at = target != null ? target.Aim : null;
            if (animator != null) animator.SetBool(Attacking, target != null);
            if (rail != null) rail.target = at; if (gun != null) gun.target = at; if (reactor != null) reactor.target = at; if (watch != null) watch.target = at;
            if (altar != null) altar.target = at; if (drone != null) drone.target = at; if (cannon != null) cannon.target = at; if (guns != null) guns.target = at;
            if (ram != null) { ram.target = at; ram.attacking = target != null; }
            if (drill != null) drill.ramming = target != null;
            if (dragon != null) dragon.target = at;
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
            if (animator != null) animator.SetBool(Dead, true);
            if (machine != null) machine.Dead = true;
        }

        /// <summary>Stands again (a scrap bot that has just been put together).</summary>
        public void Plant() { machine?.Plant(); }
    }
}
