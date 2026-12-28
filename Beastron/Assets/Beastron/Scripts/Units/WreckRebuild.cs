using System.Linq;
using UnityEngine;

namespace Beastron.Units
{
    /// <summary>
    /// The Titan's card: "two small bots reassemble from the wreck". Once the unit has lain dead (animator states tagged <see cref="ShieldGuard.LooseTag"/>) for
    /// <see cref="delay"/> seconds, each <see cref="Piece"/> of it (a shoulder with its arm) draws in and disappears while a small bot grows in its place on the
    /// ground, lying collapsed, and then stands up. Game code that spawns real units itself clears <see cref="spawn"/> and listens to <see cref="Rebuilt"/>.
    /// Leaving the death state puts everything back (pooled units, the test scene's loop).
    /// </summary>
    [DefaultExecutionOrder(40)]     // after the scripts that pose the arms
    public class WreckRebuild : MonoBehaviour
    {
        [System.Serializable]
        public class Piece
        {
            [Tooltip("What turns into the bot: this bone and everything below it shrinks away.")]
            public Transform source;
            [Tooltip("Further parts that go into the same bot (the head, the cannon).")]
            public Transform[] extras;
            public GameObject bot;
            [System.NonSerialized] public GameObject made;
            [System.NonSerialized] public Vector3 at, from;
        }

        public Piece[] pieces;
        [Tooltip("Seconds the unit lies dead before the first bot forms, and between one bot and the next.")]
        public float delay = 3.6f, stagger = 0.5f;
        [Tooltip("Seconds a bot takes to form, and how long it then lies still before it stands up.")]
        public float buildTime = 1.1f, rest = 0.25f;
        [Tooltip("How far from the middle of the wreck a bot forms at least, in metres: clear of the trunk it lies beside.")]
        public float clear = 1.5f;
        [Tooltip("Room a bot needs: how far it reaches sideways from its middle, and how tall it stands, in metres.")]
        public float botRadius = 0.5f, botHeight = 1.4f;
        [Tooltip("Clear it when game code spawns the bots itself.")]
        public bool spawn = true;

        /// <summary>A bot is complete and about to stand up: which piece, where on the ground, facing; the bot itself if this script made it.</summary>
        public event System.Action<int, Vector3, Quaternion, GameObject> Rebuilt;

        /// <summary>All bots stand; the wreck may be removed.</summary>
        public bool Done { get; private set; }
        /// <summary>0..1 for each piece: how far its bot has formed.</summary>
        public float Progress(int i) => Mathf.Clamp01((dead - delay - stagger * i) / Mathf.Max(0.01f, buildTime));

        Animator animator; float dead; bool[] told; Renderer[] parts;

        void Awake()
        {
            animator = GetComponent<Animator>(); told = new bool[pieces.Length];
            bool Leaves(Transform bone) => bone != null && pieces.Any(p => bone.IsChildOf(p.source) || p.extras.Any(e => bone.IsChildOf(e)));
            parts = GetComponentsInChildren<Renderer>().Where(r => !(r is SkinnedMeshRenderer s && s.bones.Length > 0 && s.bones.All(Leaves))).ToArray();
        }

        void LateUpdate()
        {
            if (animator == null) return;
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsTag(ShieldGuard.LooseTag)) { if (dead > 0f) Clear(); return; }
            dead += Time.deltaTime; bool all = true;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i]; float k = Progress(i);
                if (k <= 0f) { all = false; continue; }
                if (p.made == null && !told[i] && k < 1f)
                {
                    // on the ground beside the wreck: out from the trunk past the piece, far enough to stand clear of it; facing the way the unit faced
                    Vector3 trunk = p.source.parent.position, out_ = p.source.position - trunk; out_.y = 0f;
                    if (out_.sqrMagnitude < 0.0001f) out_ = i % 2 == 0 ? -transform.right : transform.right;
                    p.at = trunk + out_.normalized * Mathf.Max(out_.magnitude, clear);
                    for (int n = 0; n < 30 && Blocked(p.at); n++) p.at += out_.normalized * 0.1f;      // and of whatever else of the wreck lies there
                    p.at.y = transform.position.y;
                    p.from = p.source.position;
                    if (spawn && p.bot != null)
                    {
                        p.made = Instantiate(p.bot, p.from, transform.rotation); p.made.transform.localScale = Vector3.one * 0.02f;
                        var demo = p.made.GetComponent("MachineDemo"); if (demo != null) Destroy(demo);      // the test driver is not part of a spawned unit
                        if (p.made.TryGetComponent<LegWalker>(out var legs)) legs.dead = true;
                    }
                }
                float s = Mathf.SmoothStep(0f, 1f, k);
                // the piece draws in after the animator has posed it, every frame
                p.source.localScale = Vector3.one * Mathf.Max(0.001f, 1f - s);
                foreach (var e in p.extras) e.localScale = Vector3.one * Mathf.Max(0.001f, 1f - s);
                if (p.made != null)
                {
                    // the bot comes out of the piece it is made of and settles on its spot
                    p.made.transform.localScale = Vector3.one * Mathf.Lerp(0.02f, 1f, s);
                    p.made.transform.position = Vector3.Lerp(p.from, p.at, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.6f)));
                }
                if (k < 1f) { all = false; continue; }
                if (!told[i])
                {
                    told[i] = true;
                    Rebuilt?.Invoke(i, p.at, transform.rotation, p.made);
                }
                bool up = dead >= delay + stagger * i + buildTime + rest;
                if (p.made != null && p.made.TryGetComponent<LegWalker>(out var walker)) walker.dead = !up;
                all &= up;
            }
            Done = all;
        }

        // is this spot under a part of the wreck that stays (not one that turns into a bot)?
        bool Blocked(Vector3 at)
        {
            foreach (var r in parts)
            {
                var b = r.bounds;
                if (b.min.y - transform.position.y > botHeight) continue;
                if (at.x > b.min.x - botRadius && at.x < b.max.x + botRadius && at.z > b.min.z - botRadius && at.z < b.max.z + botRadius) return true;
            }
            return false;
        }

        void Clear()
        {
            dead = 0f; Done = false;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i]; told[i] = false;
                p.source.localScale = Vector3.one; foreach (var e in p.extras) e.localScale = Vector3.one;
                if (p.made != null) Destroy(p.made);
                p.made = null;
            }
        }

        void OnDisable() { if (told != null) Clear(); }
    }
}
