using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Heist
{
    /// One item slot per player. Use() runs the effect from ItemEffects.
    public class PlayerInventory : MonoBehaviour
    {
        public string itemId;
        public event Action Changed;
        public bool HasItem => !string.IsNullOrEmpty(itemId);

        public bool Give(string id)
        {
            if (HasItem) return false;
            itemId = id; Changed?.Invoke();
            MatchManager.Instance?.RaiseEvent("item_pickup", $"{GetComponent<PlayerController>().playerName} picked up {ItemCatalog.Instance.Get(id)?.displayName}");
            return true;
        }

        public bool Use()
        {
            if (!HasItem) return false;
            var pc = GetComponent<PlayerController>();
            if (!pc.GetComponent<PlayerStatus>().CanAct) return false;
            var def = ItemCatalog.Instance.Get(itemId);
            if (def != null && def.carrierOnly && !pc.Carrying) return false;
            var id = itemId; itemId = null; Changed?.Invoke();
            ItemEffects.Use(id, pc);
            Fx.Puff(pc.transform.position + Vector3.up, TeamInfo.Color(pc.teamId));
            MatchManager.Instance?.RaiseEvent("item_use", $"{pc.playerName} used {def?.displayName}");
            return true;
        }
    }

    /// An item lying on the map. Walk over it with an empty slot to take it.
    public class ItemPickup : MonoBehaviour
    {
        public string itemId;
        public ItemSpawner spawner;
        float _t;

        public static ItemPickup Spawn(string id, Vector2 pos, ItemSpawner spawner)
        {
            var go = new GameObject("Item_" + id);
            go.transform.position = pos;
            go.layer = LayerMask.NameToLayer("Zones");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = ItemCatalog.Instance.Get(id)?.sprite; sr.sortingOrder = 5;
            var col = go.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = 0.45f;
            var p = go.AddComponent<ItemPickup>(); p.itemId = id; p.spawner = spawner;
            return p;
        }

        void Update() { _t += Time.deltaTime; transform.localScale = Vector3.one * (1f + Mathf.Sin(_t * 3f) * 0.06f); }

        void OnTriggerEnter2D(Collider2D other) { Take(other); }
        void OnTriggerStay2D(Collider2D other) { Take(other); }
        void Take(Collider2D other)
        {
            var inv = other.GetComponentInParent<PlayerInventory>();
            if (inv == null || !inv.Give(itemId)) return;
            Fx.Burst(transform.position, new Color(1f, 0.9f, 0.4f), 10, 3f);
            Fx.Sparkles(transform.position, new Color(1f, 0.9f, 0.4f));
            spawner?.OnTaken(this);
            Destroy(gameObject);
        }
    }

    /// Every 12 s tops items up: at least `snowballTarget` snowballs are always on the map,
    /// plus up to `maxOnMap` other random items. Uses MapInfo.itemSpawns.
    public class ItemSpawner : MonoBehaviour
    {
        public float interval = 12f;
        public int maxOnMap = 4;
        public int snowballTarget = 10;
        public int seed = 1234;
        readonly Dictionary<int, ItemPickup> _occupied = new();
        System.Random _rng;
        float _next;
        MapInfo _map;

        public void Begin(MapInfo map, bool initialBurst = true)
        {
            _map = map; _rng = new System.Random(seed); _next = Time.time + interval;
            foreach (var p in _occupied.Values) if (p != null) Destroy(p.gameObject);
            _occupied.Clear();
            if (initialBurst) TopUp();
            enabled = true;
        }

        public void Stop() { enabled = false; foreach (var p in _occupied.Values) if (p != null) Destroy(p.gameObject); _occupied.Clear(); }

        void Update()
        {
            if (_map == null || MatchManager.Instance == null || MatchManager.Instance.phase != "playing") return;
            if (Time.time < _next) return;
            _next = Time.time + interval;
            TopUp();
        }

        List<int> FreeSpots() => Enumerable.Range(0, _map.itemSpawns.Count).Where(i => !_occupied.TryGetValue(i, out var p) || p == null).ToList();

        void SpawnAt(int idx, string id) => _occupied[idx] = ItemPickup.Spawn(id, _map.itemSpawns[idx], this);

        void TopUp()
        {
            if (_map.itemSpawns.Count == 0) return;
            var free = FreeSpots();
            int snowballs = _occupied.Values.Count(p => p != null && p.itemId == "snowball");
            while (snowballs < snowballTarget && free.Count > 0)
            {
                int i = _rng.Next(free.Count); SpawnAt(free[i], "snowball"); free.RemoveAt(i); snowballs++;
            }
            int others = _occupied.Values.Count(p => p != null && p.itemId != "snowball");
            if (others < maxOnMap && free.Count > 0)
            {
                var item = ItemCatalog.Instance.Roll(_rng);
                SpawnAt(free[_rng.Next(free.Count)], item.id);
            }
        }

        public void OnTaken(ItemPickup p)
        {
            foreach (var kv in _occupied.Where(kv => kv.Value == p).ToList()) _occupied.Remove(kv.Key);
        }
    }
}
