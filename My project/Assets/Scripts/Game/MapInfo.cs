using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// Placed in a built map scene: spawn points, pedestal, item spawns. Filled in by MapBuilder.
    public class MapInfo : MonoBehaviour
    {
        public string mapId;
        public string displayName;
        public Vector2 size = new Vector2(60, 34);
        public Vector2 pedestal;
        public List<Vector2> itemSpawns = new();
        [Tooltip("Team spawn zones, index = team order (t1 first). Each is a center; players spawn in a 5x3 area around it.")]
        public List<Vector2> teamSpawns = new();

        public Vector2 SpawnFor(int teamIndex, int memberIndex)
        {
            var c = teamSpawns[teamIndex % teamSpawns.Count];
            return c + new Vector2((memberIndex % 5) - 2, (memberIndex / 5) - 0.5f);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(pedestal, 0.6f);
            Gizmos.color = Color.cyan; foreach (var p in itemSpawns) Gizmos.DrawWireCube(p, Vector3.one * 0.8f);
            Gizmos.color = Color.green; foreach (var p in teamSpawns) Gizmos.DrawWireCube(p, new Vector3(5, 3, 0));
        }
    }
}
