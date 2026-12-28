using Beastron.Units;
using UnityEngine;

namespace Beastron.Dev
{
    /// <summary>Rig test for machines without clips: stands, walks, turns, repairs or attacks a block, digs, is hit and dies, over and over. A turret stays where it is, shoots at the block and at one in the air, and unfolds again at the end. A drone does both and takes off at the end, together with its wingmen.</summary>
    [DefaultExecutionOrder(-20)]
    public class MachineDemo : MonoBehaviour
    {
        static readonly (string name, float time)[] Script = { ("Idle", 3f), ("Walk", 3.5f), ("Turn", 2f), ("Stop", 0.8f), ("Repair", 6f), ("Attack", 5f), ("AttackAir", 5f), ("Rest", 1.5f), ("Dig", 3.2f), ("Emerge", 2.4f), ("Hit", 1.5f), ("Die", 3f), ("Unfold", 2.6f) };
        public float speed = 1f, turnSpeed = 60f;
        [Tooltip("Shown while repairing or attacking.")]
        public GameObject block;
        [Tooltip("Shown while a turret shoots at the sky.")]
        public GameObject airBlock;
        [Tooltip("More drones that do the same, and their places beside this one.")]
        public DroneFlight[] wingmen = new DroneFlight[0]; public Vector3[] places = new Vector3[0];

        /// <summary>What it is doing now, for the capture log.</summary>
        public string State => Script[index].name;
        int index; float time, moving; Vector3 startPosition; Quaternion startRotation;

        void Start() { startPosition = transform.position; startRotation = transform.rotation; Enter(); }

        bool Can(string state) => GetComponent<DroneFlight>() != null ? state != "Repair" && state != "Dig" && state != "Emerge" : GetComponent<RailTurret>() != null || GetComponent<TotemPole>() != null || GetComponent<TowerGun>() != null || GetComponent<WatchTower>() != null || GetComponent<ReactorCore>() != null || GetComponent<SpiritAltar>() != null || GetComponent<HangarBay>() != null ? state != "Walk" && state != "Turn" && state != "Stop" && state != "Repair" && state != "Dig" && state != "Emerge"
            : state == "AttackAir" ? GetComponent<WalkerGuns>() != null || GetComponent<ScrapCannon>() != null : state == "Unfold" ? false : state == "Repair" ? GetComponent<RepairArms>() != null : state == "Attack" ? GetComponent<WalkerGuns>() != null || GetComponent<LegStab>() != null || GetComponent<DrillRam>() != null || GetComponent<ScrapCannon>() != null || GetComponent<ScrapRam>() != null
            : state != "Dig" && state != "Emerge" || GetComponent<DrillRam>() != null;

        void Enter()
        {
            var legs = GetComponent<IMachine>(); var arms = GetComponent<RepairArms>();
            var stab = GetComponent<LegStab>();
            legs.Dead = State == "Die";
            if (State == "Idle") { transform.SetPositionAndRotation(startPosition, startRotation); legs.Plant(); }
            if (State == "Hit") legs.Hit(-transform.forward + transform.right * 0.4f);
            if (arms != null) arms.repairing = State == "Repair" && block != null;
            var ram = GetComponent<DrillRam>();
            if (ram != null) { ram.ramming = State == "Attack"; ram.buried = State == "Dig"; }
            var turret = GetComponent<RailTurret>();
            if (turret != null)
            {
                turret.folded = false; turret.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
                if (State == "Unfold") { legs.Plant(); turret.folded = true; }
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<TotemPole>(out var totem))
            {
                totem.folded = false; totem.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
                if (State == "Unfold") { totem.folded = true; totem.Plant(); }
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<TowerGun>(out var tower))
            {
                tower.folded = false; tower.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
                if (State == "Unfold") { tower.folded = true; tower.Plant(); }
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<WatchTower>(out var watch))
            {
                watch.folded = false; watch.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
                if (State == "Unfold") { watch.folded = true; watch.Plant(); }
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<ReactorCore>(out var core))
            {
                core.folded = false; core.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
                if (State == "Unfold") { core.folded = true; core.Plant(); }
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<SpiritAltar>(out var altar))
            {
                altar.folded = false; altar.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
                if (State == "Unfold") { altar.folded = true; altar.Plant(); }
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<HangarBay>(out var hangar))
            {
                hangar.folded = false; hangar.autoLaunch = State == "Attack" || State == "AttackAir";
                if (State == "Unfold") { hangar.folded = true; hangar.Plant(); }
            }
            if (TryGetComponent<WalkerGuns>(out var guns))
            {
                guns.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null; guns.missiles = State == "AttackAir";
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<DroneFlight>(out var drone))
            {
                Fly(drone, -1);
                for (int i = 0; i < wingmen.Length; i++) Fly(wingmen[i], i);
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<ScrapCannon>(out var cannon))
            {
                cannon.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
                if (airBlock != null) { airBlock.SetActive(State == "AttackAir"); airBlock.transform.SetPositionAndRotation(transform.position, transform.rotation); }
            }
            if (TryGetComponent<ScrapRam>(out var scrapRam)) { scrapRam.attacking = State == "Attack"; scrapRam.target = State == "Attack" && block != null ? block.transform.GetChild(0) : null; }
            if (stab != null) stab.attacking = State == "Attack";
            if (block != null) { block.SetActive(State == "Repair" || State == "Attack"); block.transform.SetPositionAndRotation(transform.position, transform.rotation); }
        }

        void Fly(DroneFlight d, int wing)
        {
            if (wing >= 0) { Follow(); d.Dead = State == "Die"; if (State == "Hit") d.Hit(-transform.forward + transform.right * 0.4f); }
            d.landed = State == "Unfold"; if (State == "Idle" && wing >= 0 || State == "Unfold") d.Plant();
            d.target = State == "Attack" && block != null ? block.transform.GetChild(0) : State == "AttackAir" && airBlock != null ? airBlock.transform.GetChild(0) : null;
        }

        void Follow() { for (int i = 0; i < wingmen.Length; i++) wingmen[i].transform.SetPositionAndRotation(transform.TransformPoint(places[i]), transform.rotation); }

        void Update()
        {
            time += Time.deltaTime;
            if (time > Script[index].time) { time = 0f; do index = (index + 1) % Script.Length; while (!Can(State)); Enter(); }
            if (State == "Unfold" && time > 0.4f) { if (TryGetComponent<TotemPole>(out var totem)) totem.folded = false; if (TryGetComponent<TowerGun>(out var tower)) tower.folded = false; if (TryGetComponent<WatchTower>(out var watch)) watch.folded = false; if (TryGetComponent<ReactorCore>(out var core)) core.folded = false; if (TryGetComponent<SpiritAltar>(out var altar)) altar.folded = false; if (TryGetComponent<HangarBay>(out var hangar)) hangar.folded = false; if (TryGetComponent<RailTurret>(out var turret)) turret.folded = false; if (TryGetComponent<DroneFlight>(out var drone)) drone.landed = false; foreach (var w in wingmen) w.landed = false; }
            moving = Mathf.MoveTowards(moving, State == "Walk" || State == "Turn" || State == "Dig" && time > 1.9f ? 1f : 0f, Time.deltaTime * 2.5f);
            if (State == "Turn") transform.Rotate(0f, turnSpeed * Time.deltaTime, 0f);
            transform.position += transform.forward * (speed * moving * Time.deltaTime);
            Follow();
        }
    }
}
