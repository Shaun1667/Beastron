using UnityEngine;

namespace Beastron.Units
{
    /// <summary>A unit moved by scripts instead of animation clips (walkers, tanks): game code moves the root, these calls do the rest.</summary>
    public interface IMachine
    {
        Transform Body { get; }
        bool Dead { get; set; }
        /// <summary>A blow; push is its direction in the world, about 1 long.</summary>
        void Hit(Vector3 push);
        /// <summary>Call after teleporting the unit.</summary>
        void Plant();
    }
}
