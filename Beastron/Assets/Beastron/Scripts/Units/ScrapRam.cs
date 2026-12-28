using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// The attack of the scrap bot that carries the Titan's head: while <see cref="attacking"/> it rears back on its legs and rams the head into what stands in front
    /// of it, over and over. Otherwise the head looks at <see cref="target"/>, or slowly from side to side; when the bot is dead it hangs.
    /// Runs before <see cref="LegWalker"/>, which moves the body by what is set here.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class ScrapRam : MonoBehaviour
    {
        [Tooltip("Set by game code: rams what is straight ahead.")]
        public bool attacking;
        [Tooltip("Set by game code; the head turns towards it. null = looks around.")]
        public Transform target;
        [Tooltip("Seconds to rear back, to strike, to stay there, to come back, and to wait before the next blow.")]
        public float windUp = 0.42f, strikeTime = 0.09f, holdTime = 0.14f, recoverTime = 0.38f, pause = 0.3f;
        [Tooltip("How far the body goes back and then forward, and how far the head comes out of the shell, in metres.")]
        public float rear = 0.08f, lunge = 0.2f, thrust = 0.09f;
        [Tooltip("Degrees the body tips back and then forward.")]
        public float rearTilt = 10f, lungeTilt = 13f;
        [Tooltip("Degrees per second the head turns, and how far to either side.")]
        public float lookSpeed = 120f, lookLimit = 32f;

        /// <summary>The blow lands: the tip of the head, in the world.</summary>
        public event System.Action<Vector3> Struck;

        public int Strikes { get; private set; }
        /// <summary>The foremost point of the head, in the world.</summary>
        public Vector3 Tip => head.TransformPoint(tip);

        [SerializeField, HideInInspector] LegWalker walker; [SerializeField, HideInInspector] Transform head;
        [SerializeField, HideInInspector] Quaternion rest; [SerializeField, HideInInspector] Vector3 place, up, ahead, right, tip;      // in the parent of the head; the tip in the head
        float time = -1f, look, nod;

        /// <summary>Call in the bind pose; the tip is in the world.</summary>
        public void CaptureRest(LegWalker legs, Transform headBone, Vector3 tipAt)
        {
            walker = legs; head = headBone; Transform p = head.parent;
            rest = head.localRotation; place = head.localPosition; tip = head.InverseTransformPoint(tipAt);
            up = p.InverseTransformDirection(transform.up); ahead = p.InverseTransformDirection(transform.forward); right = p.InverseTransformDirection(transform.right);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (head == null || dt <= 0f) return;
            bool dead = walker != null && walker.dead;
            float total = windUp + strikeTime + holdTime + recoverTime + pause;
            if (dead) time = -1f;
            else if (time < 0f) { if (attacking) time = 0f; }
            else
            {
                float before = time; time += dt;
                if (before < windUp + strikeTime && time >= windUp + strikeTime) { Strikes++; Struck?.Invoke(Tip); }
                if (time >= total) time = attacking ? time - total : -1f;      // a blow that was begun is finished
            }

            float back = 0f, out_ = 0f;
            if (time >= 0f)
            {
                float t = time;
                if (t < windUp) back = Mathf.SmoothStep(0f, 1f, t / windUp);
                else if ((t -= windUp) < strikeTime) { out_ = t / strikeTime; back = 1f - out_; }
                else if ((t -= strikeTime) < holdTime) out_ = 1f;
                else if ((t -= holdTime) < recoverTime) out_ = 1f - Mathf.SmoothStep(0f, 1f, t / recoverTime);
            }
            if (walker != null)
            {
                walker.bodyOffset = new Vector3(0f, 0.02f * back - 0.03f * out_, -rear * back + lunge * out_);
                walker.bodyTilt = new Vector3(-rearTilt * back + lungeTilt * out_, 0f, 0f);
            }

            float want = dead ? look : Mathf.Sin(Time.time * 0.7f) * 18f;
            if (!dead && target != null && time < 0f)
            {
                Vector3 d = head.parent.InverseTransformPoint(target.position) - place;
                want = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, ahead)) * Mathf.Rad2Deg, -lookLimit, lookLimit);
            }
            if (time >= 0f) want = 0f;      // straight ahead for the blow
            look = Mathf.MoveTowards(look, want, lookSpeed * (dead ? 0f : target != null || time >= 0f ? 1f : 0.2f) * dt);
            nod = Mathf.MoveTowards(nod, dead ? 16f : -6f * back + 5f * out_, 120f * dt);
            head.localRotation = Quaternion.AngleAxis(look, up) * Quaternion.AngleAxis(nod, right) * rest;
            head.localPosition = place + ahead * (-0.25f * thrust * back + thrust * out_);
        }
    }
}
