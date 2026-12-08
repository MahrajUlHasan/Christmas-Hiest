using System;
using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// Status kinds, named exactly as in shared/protocol.md so they go straight into player_state.
    public enum StatusKind { stunned, frozen, slowed, sped, reversed, shielded, grace, sacked, on_ice, cooldown_pass }

    /// Timed statuses on one player. Durations are server-relative but we only need "until Time.time" here.
    public class PlayerStatus : MonoBehaviour
    {
        readonly Dictionary<StatusKind, float> _until = new();
        public event Action Changed;

        public void Add(StatusKind kind, float seconds)
        {
            float until = Time.time + seconds;
            if (_until.TryGetValue(kind, out var cur) && cur > until) return;
            _until[kind] = until;
            Changed?.Invoke();
        }

        public void Remove(StatusKind kind) { if (_until.Remove(kind)) Changed?.Invoke(); }
        public bool Has(StatusKind kind) => _until.TryGetValue(kind, out var t) && t > Time.time;
        public float Remaining(StatusKind kind) => _until.TryGetValue(kind, out var t) ? Mathf.Max(0, t - Time.time) : 0;
        public bool CanAct => !Has(StatusKind.stunned) && !Has(StatusKind.frozen);
        public bool Stealable => !Has(StatusKind.grace) && !Has(StatusKind.shielded) && !Has(StatusKind.sacked);

        public IEnumerable<(StatusKind kind, float remaining)> Active()
        {
            foreach (var kv in _until) if (kv.Value > Time.time) yield return (kv.Key, kv.Value - Time.time);
        }

        void Update()
        {
            // drop expired entries so Changed fires once when a status ends
            List<StatusKind> expired = null;
            foreach (var kv in _until) if (kv.Value <= Time.time) (expired ??= new()).Add(kv.Key);
            if (expired == null) return;
            foreach (var k in expired) _until.Remove(k);
            Changed?.Invoke();
        }
    }
}
