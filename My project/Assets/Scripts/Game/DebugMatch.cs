using System.Collections;
using UnityEngine;

namespace Heist
{
    /// Drop this into a map scene to run a full match with bots (no server, no phones). Player 1 of team 1 is keyboard-controlled.
    public class DebugMatch : MonoBehaviour
    {
        public int teams = 5, perTeam = 5;
        public float durationSec = 120f;
        public bool keyboardPlayer = true;
        public bool bots = true;

        IEnumerator Start()
        {
            var map = FindFirstObjectByType<MapInfo>();
            var mm = MatchManager.Instance ?? new GameObject("MatchManager").AddComponent<MatchManager>();
            var spawner = FindFirstObjectByType<ItemSpawner>() ?? mm.gameObject.AddComponent<ItemSpawner>();
            mm.GameEvent += (k, t) => Debug.Log($"[{k}] {t}");
            mm.GameOver += (team, c) => Debug.Log(team == null ? "GAME OVER: draw" : $"GAME OVER: {team} wins ({c?.playerName})");

            var root = new GameObject("Players").transform;
            for (int t = 0; t < teams; t++)
                for (int m = 0; m < perTeam; m++)
                {
                    string team = "t" + (t + 1);
                    var pc = PlayerFactory.Spawn($"{team}-{m + 1}", team, map.SpawnFor(t, m), root);
                    if (t == 0 && m == 0 && keyboardPlayer) pc.gameObject.AddComponent<DebugKeyboardInput>();
                    else if (bots) pc.gameObject.AddComponent<Bot>();
                }
            yield return null; // let Awake/OnEnable register everyone
            mm.StartMatch(durationSec, map);
            spawner.Begin(map);
        }
    }

    /// Dumb but lively AI: chase the gift or its carrier, dash when close, use items when it has one, wander otherwise.
    [RequireComponent(typeof(PlayerController))]
    public class Bot : MonoBehaviour
    {
        PlayerController _pc; PlayerInventory _inv;
        Vector2 _wander; float _nextThink;
        static System.Random _rng = new System.Random(99);

        void Awake() { _pc = GetComponent<PlayerController>(); _inv = GetComponent<PlayerInventory>(); }

        void Update()
        {
            var mm = MatchManager.Instance;
            if (mm == null || mm.phase != "playing") { _pc.SetMove(Vector2.zero); return; }
            var carrier = mm.Carrier;
            Vector2 me = transform.position, target;
            if (carrier == _pc)
            {
                // run away from the nearest enemy, toward the far side of the map
                PlayerController nearest = null; float best = 99;
                foreach (var p in mm.players) if (p.teamId != _pc.teamId) { float d = Vector2.Distance(p.transform.position, me); if (d < best) { best = d; nearest = p; } }
                target = nearest != null ? me + (me - (Vector2)nearest.transform.position).normalized * 5f : me + _wander;
                if (_inv != null && _inv.HasItem && best < 4f) _inv.Use();
            }
            else if (carrier != null && carrier.teamId == _pc.teamId)
            {
                // teammate has it: stay near them as a bodyguard, use defensive items
                target = (Vector2)carrier.transform.position + _wander * 0.4f;
                if (_inv != null && _inv.HasItem && Time.time > _nextThink) { _inv.Use(); _nextThink = Time.time + 2f; }
            }
            else
            {
                target = mm.gift != null ? mm.gift.Position : me;
                float d = Vector2.Distance(target, me);
                if (d < 2.5f && _rng.NextDouble() < 0.05) _pc.Dash();
                if (_inv != null && _inv.HasItem && d < 6f) _inv.Use();
            }
            if (Time.time > _nextThink) { _wander = Random.insideUnitCircle * 3f; _nextThink = Time.time + 1.5f; }
            var move = target - me;
            _pc.SetMove(move.magnitude > 0.5f ? move.normalized : Vector2.zero);
        }
    }
}
