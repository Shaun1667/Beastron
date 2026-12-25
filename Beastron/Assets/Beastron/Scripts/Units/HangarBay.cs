using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Drone hangar: a bunker on four feet with a ramp at the door, a radar on a mast and a drone waiting inside.
    /// <see cref="Launch"/> spins the drone up and flies it out of the door; where it leaves, <see cref="Launched"/> is raised (game code puts the real drone there)
    /// and after a while the next one comes up from the floor. The radar turns all the time.
    /// Just placed, the ramp is drawn up over the door and the feet are in; destroyed, the bunker sinks and leans, the radar topples and the drone drops.
    /// All poses are worked out in the space of the root (forward = +z, the door looks that way).
    /// </summary>
    [DefaultExecutionOrder(-12)]
    public class HangarBay : MonoBehaviour, IMachine
    {
        [Tooltip("Set by game code: ramp up, feet in. Clear it to open the hangar.")]
        public bool folded;
        [Tooltip("Launches again whenever a drone is ready (for tests; game code calls Launch).")]
        public bool autoLaunch;
        [Tooltip("Seconds a launch takes, and until the next drone stands ready.")]
        public float launchTime = 1.1f, reloadTime = 1.3f;
        [Tooltip("Where the drone is let go, from the root (forward = +z).")]
        public Vector3 exit = new Vector3(0f, 1.7f, 3.3f);
        [Tooltip("Degrees per second of the radar and of the rotors at full power.")]
        public float radarSpeed = 70f, rotorSpeed = 1500f;
        [Tooltip("Folded: how far the ramp is drawn up (degrees) and the feet are pulled in.")]
        public float rampUp = 84f, feetIn = 0.5f;
        public float buildTime = 1.4f;
        [Tooltip("Destroyed: how far the bunker sinks and leans (degrees) and the radar topples.")]
        public float deadDrop = 0.14f, deadLean = 4f, deadRadar = 55f;

        /// <summary>A drone has left: where it is and how it is turned, in the world.</summary>
        public event System.Action<Vector3, Quaternion> Launched;

        /// <summary>A drone stands inside and can be launched.</summary>
        public bool Ready => stage == 0 && fold <= 0f && !dead;
        /// <summary>1 = closed, 0 = open.</summary>
        public float Fold => fold;
        public int Launches { get; private set; }
        /// <summary>0..1 rotor power of the drone inside, for sound.</summary>
        public float Power => power;
        /// <summary>The drone inside, for the capture log.</summary>
        public Transform Drone => drone;
        public Transform Body => body;
        public bool Dead { get => dead; set { if (value && !dead) broken = 0f; dead = value; } }

        [SerializeField, HideInInspector] Transform body, ramp, radar, drone;
        [SerializeField, HideInInspector] Transform[] feet, blades;
        [SerializeField, HideInInspector] Quaternion bodyTurn, rampTurn, radarTurn, droneTurn;   // in the root
        [SerializeField, HideInInspector] Quaternion[] footTurn, bladeTurn;
        [SerializeField, HideInInspector] Vector3 rampPlace, radarPlace, dronePlace;             // in the root
        [SerializeField, HideInInspector] Vector3[] footPlace;
        [SerializeField, HideInInspector] Vector3 radarSize, droneSize;

        int stage;   // 0 ready, 1 launching, 2 empty, waiting for the next
        float fold = 0f, clock, time, power, spin, sweep, broken; bool dead;
        Vector2 shake, shakeVelocity, lastPush = new Vector2(0.4f, 1f);

        /// <summary>Call in the bind pose.</summary>
        public void CaptureRest(Transform bodyBone, Transform rampBone, Transform radarBone, Transform droneBone, Transform[] footBones, Transform[] bladeBones)
        {
            body = bodyBone; ramp = rampBone; radar = radarBone; drone = droneBone; feet = footBones; blades = bladeBones;
            var inv = Quaternion.Inverse(transform.rotation);
            bodyTurn = inv * body.rotation; rampTurn = inv * ramp.rotation; radarTurn = inv * radar.rotation; droneTurn = inv * drone.rotation;
            rampPlace = transform.InverseTransformPoint(ramp.position); radarPlace = transform.InverseTransformPoint(radar.position); dronePlace = transform.InverseTransformPoint(drone.position);
            radarSize = radar.localScale; droneSize = drone.localScale;
            footTurn = System.Array.ConvertAll(feet, f => inv * f.rotation); footPlace = System.Array.ConvertAll(feet, f => transform.InverseTransformPoint(f.position));
            bladeTurn = System.Array.ConvertAll(blades, b => Quaternion.Inverse(drone.rotation) * b.rotation);   // in the drone
        }

        /// <summary>Sends the drone inside out of the door. False if none is ready.</summary>
        public bool Launch()
        {
            if (!Ready) return false;
            stage = 1; time = 0f; return true;
        }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push); lastPush = new Vector2(p.x, p.z);
            shakeVelocity += lastPush * 30f;
        }

        public void Plant()
        {
            dead = false; broken = 0f; fold = folded ? 1f : 0f; stage = folded ? 2 : 0; time = 0f; power = 0f; shake = shakeVelocity = Vector2.zero;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (body == null || dt <= 0f) return;
            clock += dt;
            fold = Mathf.MoveTowards(fold, folded ? 1f : 0f, dt / Mathf.Max(0.01f, buildTime));
            shakeVelocity += (-260f * shake - 11f * shakeVelocity) * dt; shake += shakeVelocity * dt;
            if (dead) broken += dt;
            else
            {
                sweep += radarSpeed * (1f - fold) * dt;
                if (autoLaunch) Launch();
                if (stage == 1)
                {
                    time += dt;
                    if (time >= launchTime)
                    {
                        Pose(1f, out Vector3 at, out Quaternion turn);
                        Launches++; stage = 2; time = 0f;
                        Launched?.Invoke(transform.TransformPoint(at), transform.rotation * turn);
                    }
                }
                else if (stage == 2 && fold <= 0f) { time += dt; if (time >= reloadTime) { stage = 0; time = 0f; } }
            }
            float wantPower = dead || fold > 0f ? 0f : stage == 1 ? 1f : stage == 0 ? 0.18f : 0f;
            power = Mathf.MoveTowards(power, wantPower, dt * (wantPower > power ? 3.5f : 1.5f));
            spin = Mathf.Repeat(spin + rotorSpeed * power * dt, 360f);
            Write();
        }

        // the drone on its way out: u = 0 at rest, 1 where it is let go; in the root
        void Pose(float u, out Vector3 at, out Quaternion turn)
        {
            float rise = Mathf.SmoothStep(0f, 1f, u / 0.3f), go = Mathf.Clamp01((u - 0.2f) / 0.8f); go *= go;
            float door = dronePlace.y + 0.14f;
            float z = Mathf.Lerp(dronePlace.z, exit.z, go), climb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Lerp(dronePlace.z, exit.z, 0.45f), exit.z, z));
            at = new Vector3(Mathf.Lerp(dronePlace.x, exit.x, go), Mathf.Lerp(Mathf.Lerp(dronePlace.y, door, rise), exit.y, climb), z);
            turn = Quaternion.AngleAxis(13f * Mathf.Sin(Mathf.Clamp01((u - 0.2f) / 0.8f) * Mathf.PI), Vector3.right);   // nose down while it speeds up
        }

        static Quaternion Wobble(Vector2 s, float gain) => s.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.AngleAxis(s.magnitude * gain, new Vector3(s.y, 0f, -s.x).normalized);

        void Write()
        {
            float open = Mathf.SmoothStep(0f, 1f, 1f - fold);
            float c = dead ? 1f - Mathf.Pow(1f - Mathf.Clamp01(broken / 0.6f), 2f) : 0f, sag = dead ? Mathf.SmoothStep(0f, 1f, broken / 1.2f) : 0f;
            Vector3 fall = new Vector3(lastPush.x, 0f, lastPush.y); fall = fall.sqrMagnitude < 0.01f ? Vector3.forward : fall.normalized;
            Vector3 across = Vector3.Cross(Vector3.up, fall);

            // the feet stay on the ground; the bunker sinks and leans on them
            Quaternion hull = Quaternion.AngleAxis(deadLean * sag, across) * Wobble(shake, 0.12f);
            Vector3 sink = Vector3.down * (deadDrop * sag);
            Vector3 At(Vector3 place) => transform.TransformPoint(hull * place + sink);
            body.SetPositionAndRotation(At(Vector3.zero), transform.rotation * hull * bodyTurn);

            for (int i = 0; i < feet.Length; i++)
            {
                Vector3 inward = -new Vector3(footPlace[i].x, 0f, footPlace[i].z).normalized;
                feet[i].SetPositionAndRotation(transform.TransformPoint(footPlace[i] + inward * (feetIn * (1f - open))), transform.rotation * Wobble(shake, 0.04f) * footTurn[i]);
            }

            ramp.SetPositionAndRotation(At(rampPlace), transform.rotation * hull * Quaternion.AngleAxis(-rampUp * (1f - open) + 2.5f * c, Vector3.right) * rampTurn);

            radar.SetPositionAndRotation(At(radarPlace + Vector3.down * (0.3f * (1f - open))),
                transform.rotation * hull * Quaternion.AngleAxis(deadRadar * c, across) * Quaternion.AngleAxis(sweep, Vector3.up) * Wobble(shake, 0.6f) * radarTurn);
            radar.localScale = radarSize * Mathf.Max(0.001f, open);

            // the drone: waiting with idling rotors, on its way out, gone, or coming up from the floor
            Vector3 at = dronePlace; Quaternion turn = Quaternion.identity; float size = 1f;
            if (stage == 1) Pose(Mathf.Clamp01(time / Mathf.Max(0.01f, launchTime)), out at, out turn);
            else if (stage == 2)
            {
                float up = fold > 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reloadTime - 0.5f, reloadTime, time));
                at = dronePlace + Vector3.down * (0.28f * (1f - up)); size = up;
            }
            else at = dronePlace + Vector3.up * (Mathf.Sin(clock * 2.3f) * 0.012f * power / 0.18f);
            if (dead) { at += Vector3.down * (0.2f * c); turn = Quaternion.AngleAxis(9f * c, Vector3.forward) * turn; }
            bool outside = stage == 1;      // on its way out it no longer shakes with the bunker
            Quaternion frame = outside ? turn : hull * turn;
            drone.SetPositionAndRotation(outside ? transform.TransformPoint(at) : At(at), transform.rotation * frame * droneTurn);
            drone.localScale = droneSize * Mathf.Max(0.001f, size);
            for (int i = 0; i < blades.Length; i++)
                blades[i].rotation = drone.rotation * Quaternion.Inverse(droneTurn) * Quaternion.AngleAxis(spin * (i % 2 == 0 ? 1f : -1f), Vector3.up) * droneTurn * bladeTurn[i];
        }
    }
}
