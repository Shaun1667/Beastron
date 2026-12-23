using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// Works the rocket pods on a unit's shoulders: in animator states with the tag <see cref="FireTag"/>, or while <see cref="firing"/> is set, the pods
    /// tilt on their hinges, and turn a little sideways, until they point ahead at the given elevation, whatever the body does, and kick back in turn
    /// with every rocket. While the body holds them too far off, no rocket leaves.
    /// Otherwise they rest on the body. Sits next to the Animator; the pods are bones of their own.
    /// </summary>
    public class PodLauncher : MonoBehaviour
    {
        /// <summary>Tag of animator states that launch rockets.</summary>
        public const string FireTag = "PodFire";

        [Tooltip("Set by game code to keep the pods aimed and launching whatever the animation.")]
        public bool firing;
        [Tooltip("Degrees above the horizon while launching.")]
        public float elevation = 18f;
        [Tooltip("Furthest the pods turn on their hinges, down and up, in degrees.")]
        public Vector2 limits = new Vector2(-15f, 50f);
        [Tooltip("Furthest the pods turn to either side, in degrees.")]
        public float sideLimit = 20f;
        [Tooltip("No rocket leaves while the pods point further than this from the aim, in degrees.")]
        public float tolerance = 8f;
        [Tooltip("Seconds to raise or lower the pods.")]
        public float raiseTime = 0.3f;
        [Tooltip("Seconds between two rockets.")]
        public float interval = 0.18f;
        [Tooltip("Way a pod is pushed back by a rocket, in metres, and degrees its front is thrown up.")]
        public float kickBack = 0.06f, kickUp = 3f;

        [SerializeField, HideInInspector] Animator animator;
        [SerializeField, HideInInspector] Transform[] pods;
        [SerializeField, HideInInspector] Vector3[] restPosition;
        [SerializeField, HideInInspector] Quaternion[] restRotation;
        [SerializeField, HideInInspector] Vector3[] ahead, hinge;      // launch direction and hinge axis, in the pod's parent
        float[] kick;
        float raised, wait;
        int next;
        bool onTarget;

        /// <summary>True when the pods are up and rockets leave them.</summary>
        public bool Launching { get; private set; }
        /// <summary>Raised with the pod's bone when it launches a rocket, for effects and projectiles.</summary>
        public event System.Action<Transform> Launched;

        /// <summary>Call in the bind pose: the pods point ahead.</summary>
        public void CaptureRest(Animator owner, Transform[] podBones)
        {
            animator = owner; pods = podBones;
            int n = pods.Length;
            restPosition = new Vector3[n]; restRotation = new Quaternion[n]; ahead = new Vector3[n]; hinge = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                restPosition[i] = pods[i].localPosition; restRotation[i] = pods[i].localRotation;
                ahead[i] = pods[i].parent.InverseTransformDirection(owner.transform.forward);
                hinge[i] = pods[i].parent.InverseTransformDirection(-owner.transform.right);      // a positive turn lifts the front
            }
        }

        void LateUpdate()
        {
            if (animator == null || pods == null) return;
            if (kick == null) kick = new float[pods.Length];
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            bool on = firing || state.IsTag(FireTag);
            raised = Mathf.MoveTowards(raised, on ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, raiseTime));
            Launching = on && raised >= 1f && onTarget;
            wait = Launching ? wait - Time.deltaTime : 0f;
            if (Launching && wait <= 0f)
            {
                wait = interval; kick[next] = 1f;
                Launched?.Invoke(pods[next]);
                next = (next + 1) % pods.Length;
            }

            Vector3 target = Quaternion.AngleAxis(-elevation, transform.right) * transform.forward;
            onTarget = true;
            for (int i = 0; i < pods.Length; i++)
            {
                kick[i] = Mathf.MoveTowards(kick[i], 0f, Time.deltaTime / (interval * 1.5f));
                Transform parent = pods[i].parent;
                Vector3 aim = parent.InverseTransformDirection(target), up = Vector3.Cross(hinge[i], ahead[i]);
                float side = Mathf.Clamp(Vector3.SignedAngle(ahead[i], Vector3.ProjectOnPlane(aim, up), up), -sideLimit, sideLimit);
                float turn = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Vector3.Dot(aim, up), -1f, 1f)) * Mathf.Rad2Deg, limits.x, limits.y);
                if (Vector3.Angle(Quaternion.AngleAxis(side, up) * Quaternion.AngleAxis(turn, hinge[i]) * ahead[i], aim) > tolerance) onTarget = false;
                float w = Mathf.SmoothStep(0f, 1f, raised);
                Quaternion q = Quaternion.AngleAxis(side * w, up) * Quaternion.AngleAxis(turn * w + kickUp * kick[i], hinge[i]);
                pods[i].localRotation = q * restRotation[i];
                pods[i].localPosition = restPosition[i] - parent.InverseTransformVector(parent.TransformDirection(q * ahead[i]) * (kickBack * kick[i] * transform.lossyScale.x));
            }
        }
    }
}
