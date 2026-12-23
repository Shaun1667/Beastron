using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Railgun turret on top of <see cref="LegWalker"/> (which keeps the feet planted while the base sways): unfolds after being placed, looks around, turns and tilts the head to a
    /// target on the ground or in the air, charges, and fires both rails at once in one straight line. Recoil runs from the barrels through the head into the legs.
    /// </summary>
    [DefaultExecutionOrder(-11)]
    public class RailTurret : MonoBehaviour
    {
        [Tooltip("Set by game code; null = looks around.")]
        public Transform target;
        [Tooltip("Set by game code: folded up with the barrels drawn in. Clear it to unfold.")]
        public bool folded;
        [Tooltip("Degrees per second.")]
        public float yawSpeed = 130f, pitchSpeed = 60f;
        [Tooltip("Highest and lowest angle of the barrels in degrees.")]
        public float maxPitch = 19f, minPitch = -14f;
        [Tooltip("How far the neck rises at the highest angle, so that the back of the head clears the ring below.")]
        public float neckRise = 0.035f;
        [Tooltip("Seconds between shots, and how long the charge before a shot takes.")]
        public float interval = 1.7f, chargeTime = 0.7f;
        [Tooltip("How far the barrels slide back when firing, and when folded.")]
        public float recoil = 0.3f, foldedRecoil = 1f;
        public float unfoldTime = 2f;
        [Tooltip("How far the base sinks when folded, and how far the feet stand further out then.")]
        public float foldedDrop = 0.21f, foldedSplay = 0.14f;

        /// <summary>A shot: the point between the muzzles and the direction, in the world (damage along the line, beam, flash).</summary>
        public event System.Action<Vector3, Vector3> Fired;

        /// <summary>0..1 while charging, for glow and sound.</summary>
        public float Charge { get; private set; }
        /// <summary>1 = folded up, 0 = ready.</summary>
        public float Fold => fold;
        public float Yaw => yaw;
        public float Pitch => pitch;
        /// <summary>How far the barrels are drawn in now, in metres.</summary>
        public float Slide => slide + foldedRecoil * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fold / 0.6f));
        /// <summary>Between the two muzzles, in the world.</summary>
        public Vector3 Muzzle => (barrels[0].TransformPoint(muzzles[0]) + barrels[1].TransformPoint(muzzles[1])) * 0.5f;
        public Vector3 Direction => head.TransformDirection(headForward);
        public int Shots { get; private set; }

        [SerializeField, HideInInspector] LegWalker walker;
        [SerializeField, HideInInspector] Transform yawBone, head;
        [SerializeField, HideInInspector] Transform[] barrels;
        [SerializeField, HideInInspector] Vector3[] barrelRest, muzzles;                        // barrel in the head; muzzle in the barrel
        [SerializeField, HideInInspector] Vector3 pivot, headPlace, rise, back, headForward;    // head joint in the root and in the neck; up in the neck; way the barrels slide, in the head
        [SerializeField, HideInInspector] float barrelHeight;                                   // barrel line above the head joint
        [SerializeField, HideInInspector] Quaternion bodyRest, yawRest, headRest;               // in the root

        float yaw, pitch, fold, slide, slideVelocity, kick, kickVelocity, wait, clock; bool wasFolded;

        /// <summary>Call in the bind pose; muzzle points are in the world.</summary>
        public void CaptureRest(LegWalker legs, Transform turn, Transform headBone, Transform[] barrelBones, Vector3[] muzzlePoints)
        {
            walker = legs; yawBone = turn; head = headBone; barrels = barrelBones;
            var inv = Quaternion.Inverse(transform.rotation);
            bodyRest = inv * walker.Body.rotation; yawRest = inv * yawBone.rotation; headRest = inv * head.rotation;
            headPlace = head.localPosition; rise = yawBone.InverseTransformVector(transform.up);
            pivot = transform.InverseTransformPoint(head.position); back = head.InverseTransformVector(-transform.forward); headForward = head.InverseTransformDirection(transform.forward);
            barrelRest = System.Array.ConvertAll(barrels, b => b.localPosition); muzzles = new Vector3[barrels.Length];
            for (int i = 0; i < barrels.Length; i++) muzzles[i] = barrels[i].InverseTransformPoint(muzzlePoints[i]);
            barrelHeight = transform.InverseTransformPoint(muzzlePoints[0]).y - pivot.y;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (walker == null || dt <= 0f) return;
            bool dead = walker.dead; clock += dt;
            if (folded && !wasFolded) { fold = 1f; yaw = pitch = slide = slideVelocity = kick = kickVelocity = 0f; }
            wasFolded = folded;
            if (!folded) fold = Mathf.MoveTowards(fold, 0f, dt / unfoldTime);

            // where to look
            bool ready = fold <= 0f && !dead, shooting = ready && target != null;
            float wantYaw = 0f, wantPitch = 0f, slow = 1f;
            if (dead) { wantYaw = yaw; wantPitch = minPitch; slow = 0.6f; }
            else if (shooting) Aim(target.position, out wantYaw, out wantPitch);
            else if (ready) { wantYaw = Mathf.Sin(clock * 0.7f) * 38f; wantPitch = Mathf.Sin(clock * 1.1f) * 3f; slow = 0.35f; }
            float step = Mathf.DeltaAngle(yaw, wantYaw);
            yaw = Mathf.Repeat(yaw + Mathf.Clamp(step * (1f - Mathf.Exp(-9f * dt)), -yawSpeed * slow * dt, yawSpeed * slow * dt) + 180f, 360f) - 180f;
            pitch += Mathf.Clamp((wantPitch - pitch) * (1f - Mathf.Exp(-9f * dt)), -pitchSpeed * slow * dt, pitchSpeed * slow * dt);
            bool aimed = shooting && Mathf.Abs(Mathf.DeltaAngle(yaw, wantYaw)) < 1f && Mathf.Abs(wantPitch - pitch) < 1f;

            // charge and fire
            wait = Mathf.Max(0f, wait - dt);
            bool fire = false;
            if (!shooting) Charge = Mathf.MoveTowards(Charge, 0f, dt * 3f);
            else if (Charge > 0f || aimed && wait <= 0f)
            {
                Charge = Mathf.Min(1f, Charge + dt / chargeTime);
                fire = Charge >= 1f && aimed;
            }

            // the barrels jump back and are pushed out again; the kick swings out
            slide = Mathf.SmoothDamp(slide, 0f, ref slideVelocity, 0.16f, Mathf.Infinity, dt);
            kick += kickVelocity * dt; kickVelocity += (-190f * kick - 17f * kickVelocity) * dt;
            float shake = Charge > 0f ? Mathf.Sin(clock * 95f) * 0.12f * Charge * Charge : 0f;

            Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up); float up = dead ? pitch : Mathf.Clamp(pitch + kick + shake, minPitch, maxPitch);
            yawBone.localRotation = Quaternion.Inverse(bodyRest) * turn * yawRest;
            head.localRotation = Quaternion.Inverse(yawRest) * Quaternion.AngleAxis(-up, Vector3.right) * headRest;
            head.localPosition = headPlace + rise * Rise(up);
            for (int i = 0; i < barrels.Length; i++) barrels[i].localPosition = barrelRest[i] + back * Slide;

            // the base takes the recoil on its legs, and rises from the ground while unfolding
            Vector3 ahead = turn * Vector3.forward, right = turn * Vector3.right;
            float sunk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((fold - 0.35f) / 0.65f));
            walker.bodyOffset = Vector3.down * (foldedDrop * sunk) - ahead * (kick * 0.02f); walker.bodyTilt = right * (-kick * 0.8f);
            foreach (var l in walker.Legs)
            {
                l.free = sunk > 0f;
                if (!l.free) continue;
                Vector3 outward = l.ankle - l.hip; outward.y = 0f;
                l.at = transform.TransformPoint(l.ankle + outward.normalized * (foldedSplay * sunk)); l.turn = transform.rotation; l.swing = 1f;
            }
            if (!fire) return;
            Fired?.Invoke(Muzzle, Direction);       // before the recoil, which starts with the next frame and must not spoil the aim
            Charge = 0f; wait = interval - chargeTime; slideVelocity = 0f; slide = recoil; kickVelocity += 42f; Shots++;
        }

        float Rise(float angle) => neckRise * Mathf.Clamp01(angle / maxPitch);

        // angles that put the line of the barrels through a point; the barrels lie above the joint, so the head tilts a little lower than the line of sight
        void Aim(Vector3 world, out float y, out float p)
        {
            Vector3 d = transform.InverseTransformPoint(world) - pivot - Vector3.up * Rise(pitch); float flat = new Vector2(d.x, d.z).magnitude, far = Mathf.Max(d.magnitude, barrelHeight + 0.1f);
            y = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            p = Mathf.Clamp((Mathf.Atan2(d.y, flat) - Mathf.Asin(barrelHeight / far)) * Mathf.Rad2Deg, minPitch, maxPitch);
        }
    }
}
