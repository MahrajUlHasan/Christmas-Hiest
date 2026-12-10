using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Heist
{
    /// Authoritative match rules (design doc v2): phases, timer, gift pickup/steal/pass/drop, win.
    /// Emits C# events that HeistClient turns into protocol messages; nothing here knows about networking.
    public class MatchManager : MonoBehaviour
    {
        static MatchManager _instance;
        public static MatchManager Instance => _instance != null ? _instance : (_instance = FindFirstObjectByType<MatchManager>());

        [Header("Tuning (design doc)")]
        public float stealStun = 1f, stealKnockback = 2f, grace = 2f;
        public float passDistance = 12f, passTime = 0.4f;
        public float shoveDistance = 2f;
        public float overtimeSeconds = 30f;

        [Header("State")]
        public string phase = "lobby"; // lobby | countdown | playing | over
        public Gift gift;
        public float timerEndsAt;
        public bool overtime;
        public readonly List<PlayerController> players = new();
        public readonly Dictionary<string, float> holdSeconds = new();
        public readonly Dictionary<string, int> steals = new();

        // ---- events (consumed by HeistClient and the HUD)
        public event Action<string> PhaseChanged;                                   // phase
        public event Action<PlayerController, PlayerController, string> HolderChanged; // new carrier (null = neutral), previous, reason
        public event Action<string, string> GameEvent;                              // kind, text
        public event Action<string, PlayerController> GameOver;                     // winnerTeamId (null = draw), carrier

        public PlayerController Carrier => gift != null ? gift.carrier : null;
        public float TimeLeft => Mathf.Max(0, timerEndsAt - Time.time);

        void Awake() { _instance = this; Application.runInBackground = true; }
        void Start() { AudioManager.Ensure(); GameUI.Ensure(); Fx.Ensure(); }
        void OnDestroy() { if (_instance == this) _instance = null; }

        // ---------------------------------------------------------------- flow
        public void StartMatch(float durationSec, MapInfo map)
        {
            foreach (var p in FindObjectsByType<PlayerController>(FindObjectsSortMode.None)) Register(p);
            EnsureGift();
            gift.PlaceNeutral(map.pedestal);
            holdSeconds.Clear(); steals.Clear(); overtime = false;
            foreach (var p in players) { holdSeconds[p.teamId] = 0; steals[p.playerName] = 0; }
            StartCoroutine(Countdown(durationSec));
        }

        System.Collections.IEnumerator Countdown(float durationSec)
        {
            SetPhase("countdown");
            for (int i = 3; i > 0; i--) { GameEvent?.Invoke("countdown", i.ToString()); AudioManager.Instance?.Play("tick"); yield return new WaitForSeconds(1f); }
            AudioManager.Instance?.Play("go");
            timerEndsAt = Time.time + durationSec;
            SetPhase("playing");
        }

        public void EndMatch()
        {
            var c = Carrier;
            SetPhase("over");
            GameOver?.Invoke(c != null ? c.teamId : null, c);
        }

        public void ResetMatch(MapInfo map)
        {
            if (gift != null && map != null) gift.PlaceNeutral(map.pedestal);
            players.Clear();
            overtime = false; SetPhase("lobby");
        }

        void SetPhase(string p) { phase = p; PhaseChanged?.Invoke(p); }

        void Update()
        {
            if (phase != "playing") return;
            var c = Carrier;
            if (c != null) holdSeconds[c.teamId] = holdSeconds.GetValueOrDefault(c.teamId) + Time.deltaTime;
            if (Time.time < timerEndsAt) return;
            if (c != null || overtime) { EndMatch(); return; }
            // timer hit zero with the gift on the ground: overtime, first pickup wins
            overtime = true; timerEndsAt = Time.time + overtimeSeconds;
            GameEvent?.Invoke("overtime", "OVERTIME! First team to grab the gift wins!");
        }

        void EnsureGift()
        {
            if (gift != null) return;
            var go = new GameObject("Gift");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ItemCatalog.Instance != null ? ItemCatalog.Instance.giftSprite : null;
            gift = go.AddComponent<Gift>();
        }

        // ---------------------------------------------------------------- gift rules
        public void TryPickup(PlayerController pc)
        {
            if (phase != "playing" || gift.state != Gift.State.Neutral) return;
            if (!pc.GetComponent<PlayerStatus>().CanAct) return;
            var prev = gift.carrier;
            gift.SetCarrier(pc);
            pc.GetComponent<PlayerStatus>().Add(StatusKind.grace, grace);
            HolderChanged?.Invoke(pc, prev, "pickup");
            GameEvent?.Invoke("pickup", $"{pc.playerName} grabbed the gift!");
            if (overtime) EndMatch();
        }

        /// Called from PlayerController collisions (both orders arrive; rules are symmetric so that is fine).
        public void OnPlayersTouch(PlayerController a, PlayerController b)
        {
            if (phase != "playing" || a.teamId == b.teamId || a.Elevation != b.Elevation) return;
            var carrier = Carrier;
            if (carrier == b) TrySteal(a, b);
            else if (carrier == a) TrySteal(b, a);
            else if (a.IsDashing) Shove(a, b);
        }

        void TrySteal(PlayerController attacker, PlayerController victim)
        {
            var aSt = attacker.GetComponent<PlayerStatus>(); var vSt = victim.GetComponent<PlayerStatus>();
            if (!aSt.CanAct) return;
            var dir = ((Vector2)victim.transform.position - (Vector2)attacker.transform.position).normalized;
            if (vSt.Has(StatusKind.shielded))
            {
                vSt.Remove(StatusKind.shielded);
                attacker.Knockback(-dir, shoveDistance);
                GameEvent?.Invoke("shield_block", $"{victim.playerName}'s tinsel shield blocked {attacker.playerName}!");
                return;
            }
            if (!vSt.Stealable) return;
            gift.SetCarrier(attacker);
            victim.Knockback(dir, stealKnockback);
            vSt.Add(StatusKind.stunned, stealStun);
            aSt.Add(StatusKind.grace, grace);
            steals[attacker.playerName] = steals.GetValueOrDefault(attacker.playerName) + 1;
            HolderChanged?.Invoke(attacker, victim, "steal");
            GameEvent?.Invoke("steal", $"{attacker.playerName} stole the gift from {victim.playerName}!");
        }

        void Shove(PlayerController dasher, PlayerController target)
        {
            var dir = ((Vector2)target.transform.position - (Vector2)dasher.transform.position).normalized;
            target.Knockback(dir, shoveDistance);
        }

        /// Pass lobs the gift toward the facing direction. If a teammate is inside the aim cone
        /// (45° half-angle, up to passRange) the throw targets their spot — they must still be there
        /// when it lands. Otherwise it flies passDistance and drops neutral.
        public float passRange = 30f, passConeDot = 0.7f;
        public bool Pass(PlayerController carrier)
        {
            if (phase != "playing" || Carrier != carrier) return false;
            var st = carrier.GetComponent<PlayerStatus>();
            if (!st.CanAct || st.Has(StatusKind.sacked)) return false;
            var dir = carrier.Facing;

            PlayerController mate = null; float best = passRange;
            foreach (var p in players)
            {
                if (p == carrier || p.teamId != carrier.teamId || p.Elevation != carrier.Elevation) continue;
                var d = (Vector2)p.transform.position - (Vector2)carrier.transform.position;
                if (d.magnitude > best || Vector2.Dot(d.normalized, dir) < passConeDot) continue;
                best = d.magnitude; mate = p;
            }

            var to = mate != null ? (Vector2)mate.transform.position : (Vector2)carrier.transform.position + dir * passDistance;
            var dist = Vector2.Distance(carrier.transform.position, to);
            gift.ThrowTo(carrier, to, passTime + dist * 0.04f);
            st.Add(StatusKind.cooldown_pass, 1f);
            HolderChanged?.Invoke(null, carrier, "pass");
            GameEvent?.Invoke("pass", mate != null ? $"{carrier.playerName} passed to {mate.playerName}!" : $"{carrier.playerName} threw the gift!");
            return true;
        }

        /// Snowball stun / mistletoe freeze on a carrier: the gift falls 1 u in front of them.
        public void Drop(PlayerController carrier, string reason = "drop")
        {
            if (Carrier != carrier) return;
            var pos = (Vector2)carrier.transform.position + carrier.Facing * 1f;
            gift.PlaceNeutral(pos);
            HolderChanged?.Invoke(null, carrier, reason);
            GameEvent?.Invoke("drop", $"{carrier.playerName} dropped the gift!");
        }

        public void RaiseEvent(string kind, string text) => GameEvent?.Invoke(kind, text);

        public void OnGiftLanded(Vector2 pos) { HolderChanged?.Invoke(null, null, "drop"); }

        // ---------------------------------------------------------------- roster
        public void Register(PlayerController pc) { if (!players.Contains(pc)) players.Add(pc); }
        public void Unregister(PlayerController pc) { players.Remove(pc); }
        public IEnumerable<PlayerController> Team(string teamId) => players.Where(p => p.teamId == teamId);
        public PlayerController Find(string name) => players.FirstOrDefault(p => p.playerName == name);
    }
}
