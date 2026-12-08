using UnityEngine;

namespace Heist
{
    /// Floor zones from the design doc. Each is a trigger collider on a tilemap or box; affects any PlayerController inside.
    public class Zone : MonoBehaviour
    {
        public enum Kind { Ice, Conveyor, SnowDrift, Ramp }
        public Kind kind;
        [Tooltip("Conveyor: push direction and speed in u/s. Ramp: ignored.")] public Vector2 push = new Vector2(2.5f, 0);
        [Tooltip("Ramp: elevation level the ramp leads to when entered from below. Players on a ramp are touchable from both levels.")] public int rampTo = 1;

        void OnTriggerStay2D(Collider2D other)
        {
            var pc = other.GetComponentInParent<PlayerController>();
            if (pc == null) return;
            switch (kind)
            {
                case Kind.Ice: pc.GetComponent<PlayerStatus>().Add(StatusKind.on_ice, 0.15f); break;
                case Kind.Conveyor: pc.AddPush(push); break;
                case Kind.SnowDrift: pc.SetSpeedMultiplier(0.7f); break;
            }
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (kind != Kind.Ramp) return;
            var pc = other.GetComponentInParent<PlayerController>();
            if (pc == null) return;
            // leaving the ramp: which side did we exit on? Compare the player's position with the ramp's center along the ramp's up axis.
            var up = (Vector2)transform.up;
            float side = Vector2.Dot((Vector2)pc.transform.position - (Vector2)transform.position, up);
            ElevationLayers.Set(pc, side > 0 ? rampTo : 0);
        }
    }

    /// Players on different elevation levels never collide. Each level is a physics layer; ramps swap the layer.
    public static class ElevationLayers
    {
        public const string Ground = "PlayersGround", High = "PlayersHigh";

        public static void Set(PlayerController pc, int level)
        {
            pc.Elevation = level;
            int layer = LayerMask.NameToLayer(level == 1 ? High : Ground);
            if (layer < 0) return; // layers not set up yet
            foreach (var t in pc.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            // high ground draws above ground-level players
            foreach (var sr in pc.GetComponentsInChildren<SpriteRenderer>(true)) sr.sortingOrder = level == 1 ? 20 : 10;
        }
    }
}
