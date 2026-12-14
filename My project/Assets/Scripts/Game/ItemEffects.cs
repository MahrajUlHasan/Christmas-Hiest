using System.Linq;
using UnityEngine;

namespace Heist
{
    /// What each item does (design doc v2, Items table). Numbers are the doc's defaults.
    public static class ItemEffects
    {
        public static void Use(string id, PlayerController user)
        {
            var st = user.GetComponent<PlayerStatus>();
            var mm = MatchManager.Instance;
            Vector2 aim = user.Facing;
            switch (id)
            {
                case "candy_cane": CandyCane(user, aim); break;
                case "snowball": Projectile.Fire(user, aim, "snowball", 24f, 14f, hit => { hit.GetComponent<PlayerStatus>().Add(StatusKind.stunned, 1.5f); mm?.Drop(hit); mm?.RaiseEvent("stun", $"{hit.playerName} got snowballed by {user.playerName}!"); }); break;
                case "eggnog": st.Add(StatusKind.sped, 4f); break;
                case "ice_patch": AreaEffect.Spawn(user, user.transform.position, 1.5f, 8f, "ice_patch", (p) => p.GetComponent<PlayerStatus>().Add(StatusKind.on_ice, 0.15f), continuous: true); break;
                case "tinsel_shield": st.Add(StatusKind.shielded, 6f); break;
                case "mistletoe_trap": AreaEffect.Spawn(user, user.transform.position, 0.6f, 20f, "mistletoe_trap", (p) => { p.GetComponent<PlayerStatus>().Add(StatusKind.frozen, 2f); mm?.Drop(p); mm?.RaiseEvent("freeze", $"{p.playerName} stepped on {user.playerName}'s mistletoe trap!"); }, continuous: false, armDelay: 0.5f, hidden: true); break;
                case "coal": Projectile.Fire(user, aim, "coal", 18f, 12f, hit => { hit.GetComponent<PlayerStatus>().Add(StatusKind.reversed, 3f); mm?.RaiseEvent("stun", $"{hit.playerName} got coal. Naughty!"); }); break;
                case "reindeer_bell": if (mm != null) foreach (var p in mm.Team(user.teamId)) { p.GetComponent<PlayerStatus>().Add(StatusKind.sped, 5f); Fx.Burst(p.transform.position + Vector3.up, new Color(1f, 0.85f, 0.3f), 8, 2.5f); } break;
                case "santa_sack": if (user.Carrying) st.Add(StatusKind.sacked, 3f); break;
            }
        }

        /// Hooks the first enemy within 5 u in a cone in front of the user and yanks them into touch range.
        static void CandyCane(PlayerController user, Vector2 aim)
        {
            var mm = MatchManager.Instance; if (mm == null) return;
            PlayerController best = null; float bestD = 5f;
            foreach (var p in mm.players)
            {
                if (p == user || p.teamId == user.teamId || p.Elevation != user.Elevation) continue;
                var d = (Vector2)p.transform.position - (Vector2)user.transform.position;
                if (d.magnitude > bestD || Vector2.Dot(d.normalized, aim) < 0.5f) continue;
                bestD = d.magnitude; best = p;
            }
            if (best == null) return;
            var vst = best.GetComponent<PlayerStatus>();
            if (vst.Has(StatusKind.shielded)) { vst.Remove(StatusKind.shielded); user.Knockback(-aim, 2f); mm.RaiseEvent("shield_block", $"{best.playerName}'s shield snapped {user.playerName}'s candy cane!"); return; }
            best.PullTo((Vector2)user.transform.position + aim * 0.7f);
            mm.RaiseEvent("item_use", $"{user.playerName} hooked {best.playerName}!");
            // 0.7 u is just outside the two 0.3 u foot colliders, so the pull alone never triggered a collision steal.
            mm.OnPlayersTouch(user, best);
        }
    }

    /// Thrown item: flies straight, hits the first enemy on the same or lower elevation, blocked by walls and shields.
    public class Projectile : MonoBehaviour
    {
        PlayerController _owner; Vector2 _dir; float _speed, _left, _trailT; System.Action<PlayerController> _onHit;

        public static void Fire(PlayerController owner, Vector2 dir, string spriteId, float range, float speed, System.Action<PlayerController> onHit)
        {
            var go = new GameObject("Proj_" + spriteId);
            go.transform.position = (Vector2)owner.transform.position + Vector2.up * 0.8f + dir * 0.6f;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = ItemCatalog.Instance.Get(spriteId)?.sprite; sr.sortingOrder = 30; go.transform.localScale = Vector3.one * 0.6f;
            var p = go.AddComponent<Projectile>(); p._owner = owner; p._dir = dir.normalized; p._speed = speed; p._left = range; p._onHit = onHit;
        }

        void Update()
        {
            float step = _speed * Time.deltaTime; _left -= step;
            var from = (Vector2)transform.position;
            if (Physics2D.Raycast(from, _dir, step, LayerMask.GetMask("Walls"))) { Fx.Puff(transform.position, Color.white); Destroy(gameObject); return; }
            transform.position = from + _dir * step;
            _trailT += Time.deltaTime;
            if (_trailT > 0.06f) { _trailT = 0; Fx.Burst(transform.position, new Color(1f, 1f, 1f, 0.7f), 2, 0.8f); }
            var mm = MatchManager.Instance;
            if (mm != null)
                foreach (var p in mm.players)
                {
                    if (p == _owner || p.teamId == _owner.teamId || p.Elevation > _owner.Elevation) continue;
                    if (Vector2.Distance(p.transform.position + Vector3.up * 0.6f, transform.position) > 0.7f) continue;
                    var st = p.GetComponent<PlayerStatus>();
                    if (st.Has(StatusKind.shielded)) { st.Remove(StatusKind.shielded); mm.RaiseEvent("shield_block", $"{p.playerName}'s tinsel shield blocked a {name.Substring(5)}!"); }
                    else _onHit(p);
                    Fx.Burst(transform.position + Vector3.down * 0.6f, TeamInfo.Color(_owner.teamId), 22, 5f);
                    Fx.Sparkles(transform.position, TeamInfo.Color(_owner.teamId));
                    Destroy(gameObject); return;
                }
            if (_left <= 0) Destroy(gameObject);
        }
    }

    /// Placed effect (ice patch, mistletoe trap): affects enemies of the owner inside the radius.
    public class AreaEffect : MonoBehaviour
    {
        PlayerController _owner; float _radius, _until, _armedAt; System.Action<PlayerController> _apply; bool _continuous;

        public static void Spawn(PlayerController owner, Vector2 pos, float radius, float lifetime, string spriteId, System.Action<PlayerController> apply, bool continuous, float armDelay = 0f, bool hidden = false)
        {
            var go = new GameObject("Area_" + spriteId);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = ItemCatalog.Instance.Get(spriteId)?.sprite; sr.sortingOrder = 1;
            go.transform.localScale = Vector3.one * (hidden ? 0.6f : radius * 2f);
            if (hidden) sr.color = new Color(1, 1, 1, 0.6f);
            var a = go.AddComponent<AreaEffect>(); a._owner = owner; a._radius = radius; a._until = Time.time + lifetime; a._armedAt = Time.time + armDelay; a._apply = apply; a._continuous = continuous;
            Fx.Puff((Vector3)pos + Vector3.up * 0.5f, TeamInfo.Color(owner.teamId));
        }

        void Update()
        {
            if (Time.time > _until) { Destroy(gameObject); return; }
            if (Time.time < _armedAt) return;
            var mm = MatchManager.Instance; if (mm == null) return;
            foreach (var p in mm.players)
            {
                if (p.teamId == _owner.teamId || p.Elevation != _owner.Elevation) continue;
                if (Vector2.Distance(p.transform.position, transform.position) > _radius) continue;
                _apply(p);
                if (!_continuous) { Destroy(gameObject); return; }
            }
        }
    }
}
