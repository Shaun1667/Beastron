using UnityEngine;

namespace Beastron.Game
{
    /// <summary>The battlefield of the design document (4-5): 18 x 32 tiles of 2 m, a river across the middle with a bridge on each lane.
    /// Team 0 has the -z half and looks along +z, team 1 the other way.</summary>
    public static class Arena
    {
        public const float Tile = 2f;
        public const float HalfWidth = 9f * Tile, HalfLength = 16f * Tile, River = 1f * Tile, LaneX = 5.5f * Tile, BridgeHalf = 1f * Tile;
        public const float TowerZ = 7.5f * Tile, CoreZ = 13f * Tile, Sight = 5.5f * Tile, Melee = 0.8f;

        /// <summary>+1 for team 0, -1 for team 1: the way it attacks.</summary>
        public static float Forward(int team) => team == 0 ? 1f : -1f;

        public static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }

        /// <summary>Where to walk next on the way to the goal: straight there, or over the nearest bridge first.</summary>
        public static Vector3 NextPoint(Vector3 from, Vector3 goal, bool flying)
        {
            goal.y = 0f;
            bool sameSide = Mathf.Abs(from.z) > River ? Mathf.Sign(from.z) == Mathf.Sign(goal.z) && Mathf.Abs(goal.z) >= River : false;
            if (flying || sameSide) return goal;
            float bridge = (Mathf.Abs(from.z) > River ? from.x : goal.x) >= 0f ? LaneX : -LaneX;
            if (Mathf.Abs(from.z) <= River + 0.3f)      // on the bridge already: across, then on
            {
                if (Mathf.Abs(goal.z) < River) return goal;
                return new Vector3(bridge, 0f, Mathf.Sign(goal.z) * (River + 0.5f));
            }
            bool lined = Mathf.Abs(from.x - bridge) < BridgeHalf * 0.5f;
            return new Vector3(bridge, 0f, lined ? -Mathf.Sign(from.z) * (River + 0.5f) : Mathf.Sign(from.z) * (River + 0.25f));
        }

        public static bool Inside(Vector3 p) => Mathf.Abs(p.x) <= HalfWidth - 0.5f && Mathf.Abs(p.z) <= HalfLength - 0.5f;

        /// <summary>May this team put a card here? Its own half, plus four tiles beyond the river on a lane whose enemy tower has fallen.</summary>
        public static bool CanDeploy(int team, Vector3 p, bool leftTowerDown, bool rightTowerDown)
        {
            if (!Inside(p)) return false;
            float ahead = p.z * Forward(team);
            if (ahead < -River) return true;
            bool open = p.x < 0f ? leftTowerDown : rightTowerDown;
            return open && ahead > River && ahead <= River + 4f * Tile;
        }
    }
}
