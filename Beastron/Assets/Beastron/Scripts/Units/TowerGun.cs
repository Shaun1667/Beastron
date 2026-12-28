using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Defence tower: a fixed mast with a gun turret on top. The turret turns on the mast, its head nods on the neck, the barrels slide back with every shot.
    /// Without a target it looks from side to side. Folded (just placed) the head hangs with the barrels drawn in; destroyed, the turret tips over on its ring and the mast sags.
    /// All poses are worked out in the space of the root (forward = +z).
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class TowerGun : MonoBehaviour, IMachine
    {
        [Tooltip("Set by game code; null = looks around.")]
        public Transform target;
        [Tooltip("Set by game code: head down, barrels drawn in. Clear it to power up.")]
        public bool folded;
        [Tooltip("Degrees per second.")]
        public float yawSpeed = 160f, pitchSpeed = 80f;
        [Tooltip("Highest and lowest angle of the barrels in degrees.")]
        public float maxPitch = 35f, minPitch = -45f;
        [Tooltip("Up to these angles the head turns on the spot; beyond them it rises on its ball joint by so much per degree, so that its long underside clears the ring below.")]
        public float freeUp = 22f, freeDown = -24f, risePerDegree = 0.0085f;
        [Tooltip("Angle of the hanging head while folded; destroyed it drops a little further.")]
        public float foldedPitch = -26f;
        [Tooltip("Seconds between shots, and how long the charge before a shot takes.")]
        public float interval = 1.2f, chargeTime = 0.35f;
        [Tooltip("How far the barrels slide back when firing.")]
        public float recoil = 0.16f;
        public float unfoldTime = 1.4f;
        [Tooltip("How far the mast sinks and leans (degrees) when destroyed.")]
        public float deadDrop = 0.18f, deadLean = 3.5f;

        /// <summary>A shot: the muzzle and the point aimed at, in the world.</summary>
        public event System.Action<Vector3, Vector3> Fired;

        /// <summary>0..1 while charging, for glow and sound.</summary>
        public float Charge { get; private set; }
        /// <summary>1 = folded, 0 = ready.</summary>
        public float Fold => fold;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public float Slide => slide;
        public int Shots { get; private set; }
        public Vector3 Muzzle => barrel.TransformPoint(muzzle);
        public Vector3 Direction => head.TransformDirection(headForward);
        public Transform Body => body;
        public bool Dead { get => dead; set { if (value && !dead) broken = 0f; dead = value; } }

        [SerializeField, HideInInspector] Transform body, turret, head, barrel;
        [SerializeField, HideInInspector] Quaternion bodyTurn, turretTurn, headTurn;          // in the root
        [SerializeField, HideInInspector] Vector3 bodyPlace, neck;                             // in the root
        [SerializeField, HideInInspector] Vector3 headPlace, lift;                             // head joint and the way up, in the turret
        [SerializeField, HideInInspector] Vector3 barrelPlace, muzzle, headForward;            // in the head, the barrel, the head
        [SerializeField, HideInInspector] float boreHeight;                                    // of the line of fire above the neck joint

        float yaw, pitch, slide, kick, fold, clock, wait, broken; bool dead;
        Vector2 shake, shakeVelocity, lastPush = new Vector2(0.4f, 1f);

        /// <summary>Call in the bind pose; the muzzle is in the world.</summary>
        public void CaptureRest(Transform bodyBone, Transform turretBone, Transform headBone, Transform barrelBone, Vector3 muzzlePoint)
        {
            body = bodyBone; turret = turretBone; head = headBone; barrel = barrelBone;
            var inv = Quaternion.Inverse(transform.rotation);
            bodyTurn = inv * body.rotation; turretTurn = inv * turret.rotation; headTurn = inv * head.rotation;
            bodyPlace = transform.InverseTransformPoint(body.position); neck = transform.InverseTransformPoint(head.position);
            headPlace = head.localPosition; lift = turret.InverseTransformVector(transform.up);
            barrelPlace = head.InverseTransformPoint(barrel.position); muzzle = barrel.InverseTransformPoint(muzzlePoint); headForward = head.InverseTransformDirection(transform.forward);
            boreHeight = transform.InverseTransformPoint(muzzlePoint).y - neck.y;
        }

        public void Hit(Vector3 push)
        {
            Vector3 p = transform.InverseTransformDirection(push); lastPush = new Vector2(p.x, p.z);
            shakeVelocity += lastPush * 30f;
        }

        public void Plant()
        {
            dead = false; broken = 0f; fold = folded ? 1f : 0f; yaw = slide = kick = wait = Charge = 0f; pitch = folded ? foldedPitch : 0f; shake = shakeVelocity = Vector2.zero;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (body == null || dt <= 0f) return;
            clock += dt;
            fold = Mathf.MoveTowards(fold, folded ? 1f : 0f, dt / Mathf.Max(0.01f, unfoldTime));
            shakeVelocity += (-260f * shake - 11f * shakeVelocity) * dt; shake += shakeVelocity * dt;
            kick += -kick * (1f - Mathf.Exp(-9f * dt));
            slide = Mathf.MoveTowards(slide, dead || fold > 0f ? recoil * (dead ? 1f : fold) : 0f, dt * (dead || fold > 0f ? 0.6f : 0.45f));
            if (dead) { broken += dt; Charge = 0f; } else Aim(dt);
            Write();
        }

        void Aim(float dt)
        {
            bool ready = fold <= 0f, shooting = ready && target != null;
            float wantYaw, wantPitch;
            if (shooting)
            {
                Vector3 d = transform.InverseTransformPoint(target.position) - neck - Vector3.up * Rise(pitch); float far = Mathf.Max(0.01f, d.magnitude);
                wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                // the barrels sit above the joint: aim so that their line, not the joint's, meets the target
                wantPitch = Mathf.Clamp((Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) - Mathf.Asin(Mathf.Clamp(boreHeight / far, -1f, 1f))) * Mathf.Rad2Deg, minPitch, maxPitch);
            }
            else if (ready) { wantYaw = Mathf.Clamp(Mathf.Sin(clock * 0.7f) * 1.5f, -1f, 1f) * 55f; wantPitch = -6f; }
            else { wantYaw = 0f; wantPitch = Mathf.Lerp(-6f, foldedPitch, Mathf.SmoothStep(0f, 1f, fold)); }
            float turn = yawSpeed * (shooting ? 1f : 0.25f) * dt, nod = pitchSpeed * (shooting ? 1f : 0.5f) * dt;
            yaw = Mathf.Repeat(yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, wantYaw) * (1f - Mathf.Exp(-10f * dt)), -turn, turn) + 180f, 360f) - 180f;
            pitch += Mathf.Clamp((wantPitch - pitch) * (1f - Mathf.Exp(-10f * dt)), -nod, nod);

            wait = Mathf.Max(0f, wait - dt);
            if (!shooting) { Charge = Mathf.MoveTowards(Charge, 0f, dt * 3f); return; }
            if (Charge <= 0f && (wait > 0f || Mathf.Abs(Mathf.DeltaAngle(yaw, wantYaw)) > 0.5f || Mathf.Abs(wantPitch - pitch) > 0.5f)) return;
            Charge = Mathf.Min(1f, Charge + dt / chargeTime);
            if (Charge < 1f) return;
            Shots++; Charge = 0f; wait = interval - chargeTime; slide = recoil; kick = 3.5f;
            Fired?.Invoke(Muzzle, target.position);
            float rad = yaw * Mathf.Deg2Rad; shakeVelocity -= new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 14f;
        }

        // how far the head stands up from its seat at an angle, in the root's units
        float Rise(float angle) => Mathf.Max(0f, Mathf.Max(angle - freeUp, freeDown - angle)) * risePerDegree;

        void Write()
        {
            // destroyed: the mast sags, the turret tips over on its ring towards the last blow, the head drops
            float c = dead ? 1f - Mathf.Pow(1f - Mathf.Clamp01(broken / 0.5f), 2f) : 0f, sag = dead ? Mathf.SmoothStep(0f, 1f, broken / 1.3f) : 0f;
            Vector3 fall = new Vector3(lastPush.x, 0f, lastPush.y); fall = fall.sqrMagnitude < 0.01f ? Vector3.forward : fall.normalized;
            Vector3 across = Vector3.Cross(Vector3.up, fall);
            Quaternion mast = Quaternion.AngleAxis(deadLean * sag, across) * Quaternion.AngleAxis(shake.magnitude * 0.25f, new Vector3(shake.y, 0f, -shake.x).normalized);
            if (shake.sqrMagnitude < 1e-8f) mast = Quaternion.AngleAxis(deadLean * sag, across);
            Vector3 bodyAt = bodyPlace + Vector3.down * (deadDrop * sag);
            body.SetPositionAndRotation(transform.TransformPoint(bodyAt), transform.rotation * mast * bodyTurn);

            Quaternion loose = shake.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.AngleAxis(shake.magnitude, new Vector3(shake.y, 0f, -shake.x).normalized);
            Quaternion ring = mast * Quaternion.AngleAxis(9f * c, across) * loose * Quaternion.AngleAxis(yaw, Vector3.up);
            turret.rotation = transform.rotation * ring * turretTurn;
            float nod = Mathf.Lerp(pitch, foldedPitch - 6f, c) + kick;
            head.localPosition = headPlace + lift * Rise(nod);
            head.rotation = transform.rotation * ring * Quaternion.AngleAxis(-nod, Vector3.right) * headTurn;
            barrel.position = head.TransformPoint(barrelPlace) - Direction * (slide * transform.lossyScale.z);
        }
    }
}
