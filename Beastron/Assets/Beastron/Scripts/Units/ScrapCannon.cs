using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// The gun of the scrap bot that carries the Titan's shoulder cannon: it turns and tilts on its mount towards <see cref="target"/>, fires single shots and is
    /// thrown back by each one, the bot rocking with it. Without a target it looks slowly from side to side; when the bot is dead it hangs.
    /// Legs and body are moved by <see cref="LegWalker"/>, which runs first.
    /// </summary>
    [DefaultExecutionOrder(-9)]
    public class ScrapCannon : MonoBehaviour
    {
        [Tooltip("Set by game code; null = looks around.")]
        public Transform target;
        [Tooltip("Degrees per second the cannon turns, and how far to either side.")]
        public float yawSpeed = 150f, yawLimit = 75f;
        [Tooltip("Degrees per second the cannon tilts, and how far down and up.")]
        public float pitchSpeed = 100f; public Vector2 pitchLimits = new Vector2(-25f, 50f);
        [Tooltip("Seconds between two shots, and how far off the aim may be, in degrees.")]
        public float interval = 1.3f, tolerance = 3f;
        [Tooltip("Way the barrel slides back at a shot, in metres, and seconds until it is out again.")]
        public float recoil = 0.07f, recoilTime = 0.55f;
        [Tooltip("How far the bot is pushed back by a shot, in metres, and how many degrees it rocks.")]
        public float push = 0.035f, rock = 5f;

        /// <summary>A shot: the muzzle and the direction, in the world.</summary>
        public event System.Action<Vector3, Vector3> Fired;

        public int Shots { get; private set; }
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Vector3 Muzzle => barrel.TransformPoint(muzzle);
        public Vector3 Direction => cannon.TransformDirection(inAhead);
        /// <summary>Degrees between the cannon and the target.</summary>
        public float Off => target != null ? Vector3.Angle(Direction, target.position - Muzzle) : 0f;

        [SerializeField, HideInInspector] LegWalker walker; [SerializeField, HideInInspector] Transform cannon, barrel;
        [SerializeField, HideInInspector] Quaternion rest; [SerializeField, HideInInspector] Vector3 place, up, ahead, right;      // in the parent of the cannon
        [SerializeField, HideInInspector] Vector3 inAhead, barrelPlace, muzzle;                                                      // in the cannon; the muzzle in the barrel
        float yaw, pitch, wait, kick;

        /// <summary>Call in the bind pose; the muzzle is in the world.</summary>
        public void CaptureRest(LegWalker legs, Transform cannonBone, Transform barrelBone, Vector3 muzzleAt)
        {
            walker = legs; cannon = cannonBone; barrel = barrelBone; Transform p = cannon.parent;
            rest = cannon.localRotation; place = cannon.localPosition;
            up = p.InverseTransformDirection(transform.up); ahead = p.InverseTransformDirection(transform.forward); right = p.InverseTransformDirection(transform.right);
            inAhead = cannon.InverseTransformDirection(transform.forward); barrelPlace = barrel.localPosition; muzzle = barrel.InverseTransformPoint(muzzleAt);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (cannon == null || dt <= 0f) return;
            bool dead = walker != null && walker.dead, aiming = target != null && !dead;
            float wantYaw = dead ? yaw : Mathf.Sin(Time.time * 0.6f) * 22f, wantPitch = dead ? pitchLimits.x * 0.7f : 0f;
            if (aiming)
            {
                // from the pivot; the muzzle sits on the same line
                Vector3 d = cannon.parent.InverseTransformPoint(target.position) - place; float along = Vector3.Dot(d, ahead), side = Vector3.Dot(d, right);
                wantYaw = Mathf.Clamp(Mathf.Atan2(side, along) * Mathf.Rad2Deg, -yawLimit, yawLimit);
                wantPitch = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(d, up), new Vector2(along, side).magnitude) * Mathf.Rad2Deg, pitchLimits.x, pitchLimits.y);
            }
            float slow = aiming ? 1f : dead ? 0.5f : 0.15f;
            yaw = Mathf.MoveTowards(yaw, wantYaw, Mathf.Min(yawSpeed * slow * dt, Mathf.Abs(wantYaw - yaw) * (1f - Mathf.Exp(-12f * dt)) + 0.02f));
            pitch = Mathf.MoveTowards(pitch, wantPitch, Mathf.Min(pitchSpeed * slow * dt, Mathf.Abs(wantPitch - pitch) * (1f - Mathf.Exp(-12f * dt)) + 0.02f));

            kick = Mathf.MoveTowards(kick, 0f, dt / Mathf.Max(0.01f, recoilTime)); float back = kick * kick;      // thrown back at once, out again slowly
            cannon.localRotation = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(-pitch - rock * 0.6f * back, right) * rest;
            barrel.localPosition = barrelPlace - inAhead * (recoil * back);
            if (walker != null && !dead)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                walker.bodyOffset = turn * Vector3.back * (push * back); walker.bodyTilt = turn * Vector3.left * (rock * back);
            }

            bool onTarget = aiming && Off < tolerance;
            wait = onTarget ? wait - dt : Mathf.Max(wait, interval * 0.35f);      // a moment to settle on a new target
            if (onTarget && wait <= 0f)
            {
                wait = interval; Shots++;
                Fired?.Invoke(Muzzle, Direction);
                kick = 1f;
            }
        }
    }
}
