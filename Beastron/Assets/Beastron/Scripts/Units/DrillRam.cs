using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// The siege drill on top of <see cref="TrackDrive"/>: while <see cref="ramming"/> it bores into a building in heavy thrusts; while <see cref="buried"/> it is under the ground,
    /// diving nose first and coming up nose first. Move the root as usual while it is down there. Also turns the cupola and shakes the exhausts.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class DrillRam : MonoBehaviour
    {
        [Tooltip("Set by game code while the drill touches a building.")]
        public bool ramming;
        [Tooltip("Set by game code: dives under the ground, or comes up again when switched off.")]
        public bool buried;
        [Tooltip("Turns of the drill in degrees per second: standing, driving, working.")]
        public float idleSpin = 25f, driveSpin = 220f, workSpin = 1100f;
        [Tooltip("Seconds between two thrusts and how far the drill pushes forward.")]
        public float thrustTime = 0.9f, thrust = 0.14f;
        [Tooltip("Seconds to dive or come up, how deep it goes, and how steep.")]
        public float digTime = 1.9f, depth = 3.2f, steepness = 40f;

        /// <summary>Called at every thrust with the place of the drill's point in the world (damage, sparks, rubble).</summary>
        public event System.Action<Vector3> Struck;

        [SerializeField, HideInInspector] TrackDrive drive;
        [SerializeField, HideInInspector] Transform boom, drill, cupola; [SerializeField, HideInInspector] Transform[] exhausts;
        [SerializeField, HideInInspector] Vector3 boomRest, axis, tip, ahead, up, right; [SerializeField, HideInInspector] Vector3[] exhaustRest;
        [SerializeField, HideInInspector] Quaternion boomTurn, drillTurn, cupolaTurn; [SerializeField, HideInInspector] float digPivot;

        float spin, angle, beat, work, dug, look; bool diving;

        /// <summary>0 = on the ground, 1 = out of sight below it.</summary>
        public float Dug => dug;
        /// <summary>The drill's point in the world.</summary>
        public Vector3 Tip => drill.TransformPoint(tip);
        /// <summary>Degrees per second right now, for sound.</summary>
        public float Spin => spin;

        /// <summary>Call in the bind pose; point = the drill's foremost vertex in the world.</summary>
        public void CaptureRest(TrackDrive tracks, Transform boomBone, Transform drillBone, Transform cupolaBone, Transform[] exhaustBones, Vector3 point)
        {
            drive = tracks; boom = boomBone; drill = drillBone; cupola = cupolaBone; exhausts = exhaustBones;
            boomRest = boom.localPosition; boomTurn = boom.localRotation; drillTurn = drill.localRotation; cupolaTurn = cupola.localRotation;
            ahead = boom.parent.InverseTransformVector(transform.forward); up = boom.parent.InverseTransformVector(transform.up); right = boom.parent.InverseTransformVector(transform.right);     // in the hull
            axis = drill.parent.InverseTransformDirection(transform.forward); tip = drill.InverseTransformPoint(point);
            exhaustRest = new Vector3[exhausts.Length]; for (int i = 0; i < exhausts.Length; i++) exhaustRest[i] = exhausts[i].localPosition;
            digPivot = 0.75f;
        }

        /// <summary>Puts it on (0) or under (1) the ground at once.</summary>
        public void SetDug(float value) { dug = value; buried = value > 0.5f; }

        void Update()
        {
            float dt = Time.deltaTime;
            if (drive == null || dt <= 0f) return;
            bool dead = drive.dead, on = ramming && !dead && dug <= 0f;
            float target = buried ? 1f : 0f;
            if (!dead) { if (!Mathf.Approximately(dug, target)) diving = target > dug; dug = Mathf.MoveTowards(dug, target, dt / digTime); }
            bool digging = dug > 0f && dug < 1f;

            float want = dead ? 0f : on || dug > 0f ? workSpin : Mathf.Lerp(idleSpin, driveSpin, Mathf.Abs(drive.Speed));
            spin = Mathf.Lerp(spin, want, 1f - Mathf.Exp(-(want > spin ? 5f : dead ? 1.6f : 2f) * dt));
            angle = Mathf.Repeat(angle - spin * dt, 360f);          // the helix is right-handed: this way it bites forward

            // thrusts: quick push, grinding, slow pull back
            work = Mathf.MoveTowards(work, on ? 1f : 0f, dt / 0.35f);
            float before = beat; beat = on ? beat + dt / thrustTime : 0f;
            float k = Mathf.Repeat(beat, 1f), push = k < 0.18f ? Mathf.SmoothStep(-0.5f, 1f, k / 0.18f) : k < 0.6f ? 1f : Mathf.SmoothStep(1f, -0.5f, (k - 0.6f) / 0.4f);
            if (on && Mathf.Floor(before - 0.18f) < Mathf.Floor(beat - 0.18f)) Struck?.Invoke(Tip);
            float t = Time.time, grind = work * Mathf.Clamp01(push) + (digging ? 0.7f : 0f);
            Vector3 shake = new Vector3(Mathf.PerlinNoise(t * 21f, 0.1f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 23f) - 0.5f, 0f) * (0.022f * grind);
            drive.hullOffset = new Vector3(0f, 0f, 0.05f * push * work) + shake;
            drive.hullTilt = new Vector3(-1.4f * push * work, 0f, 0f) + new Vector3(shake.y, 0f, shake.x) * 25f;
            drive.slip = digging ? 1.6f : 0.35f * Mathf.Clamp01(push) * work;

            // dive and rise about the front of the tracks: the nose goes in first and comes out first
            float d = diving ? dug : 1f - dug, lean = Mathf.SmoothStep(0f, 1f, d / 0.4f) * (1f - Mathf.SmoothStep(0f, 1f, (d - 0.72f) / 0.28f));
            float down = diving ? Mathf.SmoothStep(0f, 1f, (dug - 0.18f) / 0.82f) : Mathf.SmoothStep(0f, 1f, dug);
            drive.machinePivot = new Vector3(0f, 0f, diving ? digPivot : -digPivot);
            drive.machineTilt = new Vector3(digging ? (diving ? steepness : -steepness) * lean : 0f, 0f, 0f);
            drive.machineOffset = new Vector3(0f, -depth * down, 0f);

            // the parts on the hull
            boom.localRotation = Quaternion.AngleAxis(8f * drive.Slump, right) * boomTurn; boom.localPosition = boomRest + ahead * (thrust * push * work);
            drill.localRotation = Quaternion.AngleAxis(angle, axis) * drillTurn;
            if (!dead) look = Mathf.Lerp(look, on || dug > 0f ? 0f : 38f * Mathf.Clamp(1.7f * Mathf.Sin(t * 0.6f) * Mathf.Sin(t * 0.23f + 0.8f), -1f, 1f), 1f - Mathf.Exp(-3f * dt));
            cupola.localRotation = Quaternion.AngleAxis(9f * drive.Slump, ahead) * Quaternion.AngleAxis(look + 25f * drive.Slump, up) * cupolaTurn;
            for (int i = 0; i < exhausts.Length; i++)
                exhausts[i].localPosition = exhaustRest[i] + up * (Mathf.Sin(t * (44f + 6f * i)) * 0.003f * (1f - drive.Slump) * (1f + spin / workSpin));
        }
    }
}
