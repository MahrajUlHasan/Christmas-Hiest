using System;
using System.Linq;
using UnityEngine;

namespace Heist
{
    /// Item ids, rarity and sprites. Mirrors shared/items.json; built by Heist/4. Build Item Catalog.
    [CreateAssetMenu(menuName = "Heist/Item Catalog")]
    public class ItemCatalog : ScriptableObject
    {
        public enum Rarity { common, uncommon, rare }

        [Serializable]
        public class Item
        {
            public string id;
            public string displayName;
            public Rarity rarity;
            public bool aimed;
            public bool carrierOnly;
            public Sprite sprite;
        }

        public Item[] items;
        public Sprite giftSprite;
        public Sprite[] statusIcons; // named icon_<status>

        static ItemCatalog _instance;
        public static ItemCatalog Instance => _instance != null ? _instance : (_instance = Resources.Load<ItemCatalog>("ItemCatalog"));

        public Item Get(string id) => items.FirstOrDefault(i => i.id == id);
        public Sprite Icon(string status) => statusIcons?.FirstOrDefault(s => s != null && s.name == "icon_" + status);

        /// Weighted random: common 60 / uncommon 30 / rare 10.
        public Item Roll(System.Random rng)
        {
            float r = (float)rng.NextDouble() * 100f;
            var rarity = r < 60 ? Rarity.common : r < 90 ? Rarity.uncommon : Rarity.rare;
            var pool = items.Where(i => i.rarity == rarity).ToArray();
            if (pool.Length == 0) pool = items;
            return pool[rng.Next(pool.Length)];
        }
    }
}
