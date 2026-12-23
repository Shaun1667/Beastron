using Beastron.Units;
using UnityEngine;

namespace Beastron.Dev
{
    /// <summary>Rig test for machines without clips: stands, walks, turns, repairs or attacks a block, digs, is hit and dies, over and over. A turret stays where it is, shoots at the block and at one in the air, and unfolds again at the end.</summary>
    [DefaultExecutionOrder(-20)]
    public class MachineDemo : MonoBehaviour
    {
        static readonly (string name, float time)[] Script = { ("Idle", 3f), ("Walk", 3.5f), ("Turn", 2f), ("Stop", 0.8f), ("Repair", 6f), ("Attack", 5f), ("AttackAir", 5f), ("Rest", 1.5f), ("Dig", 3.2f), ("Emerge", 2.4f), ("Hit", 1.5f), ("Die", 3f), ("Unfold", 2.6f) };
        public float speed = 1f, turnSpeed = 60f;
        [Tooltip("Shown while repairing or attacking.")]
        public GameObject block;
        [Tooltip("Shown while a turret shoots at the sky.")]
        public GameObject airBlock;

        /// <summary>What it is doing now, for the capture log.</summary>
        public string State => Script[index].name;
        int index; float time, moving; Vector3 startPosition; Quaternion startRotation;

        void Start() { startPosition = transform.position; startRotation = transform.rotation; Enter(); }

        bool Can(string state) => GetComponent<RailTurret>() != null ? state != "Walk" && state != "Turn" && state != "Stop" && state != "Repair" && state != "Dig" && state != "Emerge"
            : state == "AttackAir" || state == "Unfold" ? false : state == "Repair" ? GetComponent<RepairArms>() != null : state == "Attack" ? GetComponent<LegStab>() != null || GetComponent<DrillRam>() != null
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
            if (stab != null) stab.attacking = State == "Attack";
            if (block != null) { block.SetActive(State == "Repair" || State == "Attack"); block.transform.SetPositionAndRotation(transform.position, transform.rotation); }
        }

        void Update()
        {
            time += Time.deltaTime;
            if (time > Script[index].time) { time = 0f; do index = (index + 1) % Script.Length; while (!Can(State)); Enter(); }
            if (State == "Unfold" && time > 0.4f) GetComponent<RailTurret>().folded = false;
            moving = Mathf.MoveTowards(moving, State == "Walk" || State == "Turn" || State == "Dig" && time > 1.9f ? 1f : 0f, Time.deltaTime * 2.5f);
            if (State == "Turn") transform.Rotate(0f, turnSpeed * Time.deltaTime, 0f);
            transform.position += transform.forward * (speed * moving * Time.deltaTime);
        }
    }
}
