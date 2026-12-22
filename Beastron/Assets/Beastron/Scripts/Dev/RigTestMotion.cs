using UnityEngine;

namespace Beastron.Dev
{
    /// <summary>Test-only motion for checking a rig and its cloth without animation clips: turns the body, swings the legs and arms.</summary>
    public class RigTestMotion : MonoBehaviour
    {
        public float turnDegrees = 50f;
        public float legSwingDegrees = 30f;
        public float armDropDegrees = 65f;
        public float speed = 1.2f;

        Animator animator;
        Quaternion rootStart;
        Transform[] bones;
        Quaternion[] rest;

        static readonly HumanBodyBones[] Used =
        {
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.Spine
        };

        void Start()
        {
            animator = GetComponent<Animator>();
            rootStart = transform.rotation;
            bones = new Transform[Used.Length];
            rest = new Quaternion[Used.Length];
            for (int i = 0; i < Used.Length; i++)
            {
                bones[i] = animator.GetBoneTransform(Used[i]);
                rest[i] = bones[i].rotation;
            }
        }

        void LateUpdate()
        {
            float t = Time.time * speed;
            Quaternion root = rootStart * Quaternion.Euler(0f, Mathf.Sin(t * 0.5f) * turnDegrees, 0f);
            transform.rotation = root;
            Quaternion delta = root * Quaternion.Inverse(rootStart);
            Vector3 right = root * Vector3.right, forward = root * Vector3.forward;
            float s = Mathf.Sin(t * 2f) * legSwingDegrees;
            Set(0, delta, Quaternion.AngleAxis(s, right));
            Set(1, delta, Quaternion.AngleAxis(-s, right));
            Set(2, delta, Quaternion.AngleAxis(s + Mathf.Max(0f, -s), right));
            Set(3, delta, Quaternion.AngleAxis(-s + Mathf.Max(0f, s), right));
            Set(4, delta, Quaternion.AngleAxis(-s * 0.6f, right) * Quaternion.AngleAxis(armDropDegrees, forward));
            Set(5, delta, Quaternion.AngleAxis(s * 0.6f, right) * Quaternion.AngleAxis(-armDropDegrees, forward));
            Set(6, delta, Quaternion.AngleAxis(Mathf.Sin(t) * 8f, right));
        }

        // Parents are written before children, so each bone can be set in world space.
        void Set(int i, Quaternion delta, Quaternion pose)
        {
            if (bones[i] != null) bones[i].rotation = pose * delta * rest[i];
        }
    }
}
