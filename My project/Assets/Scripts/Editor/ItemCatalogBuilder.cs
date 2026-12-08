using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Heist.EditorTools
{
    /// Builds Assets/Resources/ItemCatalog.asset from shared/items.json and the sprites in Assets/Sprites.
    public static class ItemCatalogBuilder
    {
        [System.Serializable] class J { public string id; public string name; public string desc; public string sprite; public string rarity; public bool aimed; public bool carrierOnly; }
        [System.Serializable] class JRoot { public J[] items; }

        [MenuItem("Heist/4. Build Item Catalog")]
        public static void Build()
        {
            var jsonPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "shared", "items.json"));
            var root = JsonUtility.FromJson<JRoot>(File.ReadAllText(jsonPath));
            Directory.CreateDirectory("Assets/Resources");
            const string path = "Assets/Resources/ItemCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<ItemCatalog>(path);
            if (cat == null) { cat = ScriptableObject.CreateInstance<ItemCatalog>(); AssetDatabase.CreateAsset(cat, path); }
            var list = new List<ItemCatalog.Item>();
            foreach (var j in root.items)
                list.Add(new ItemCatalog.Item
                {
                    id = j.id, displayName = j.name, aimed = j.aimed, carrierOnly = j.carrierOnly,
                    rarity = (ItemCatalog.Rarity)System.Enum.Parse(typeof(ItemCatalog.Rarity), j.rarity),
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Sprites/Items/item_{j.id}.png"),
                });
            cat.items = list.ToArray();
            cat.giftSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Items/item_gift.png");
            var icons = new List<Sprite>();
            foreach (var f in Directory.GetFiles("Assets/Sprites/Icons", "icon_*.png")) icons.Add(AssetDatabase.LoadAssetAtPath<Sprite>(f.Replace('\\', '/')));
            cat.statusIcons = icons.ToArray();
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            Debug.Log($"Heist: item catalog built with {list.Count} items from {jsonPath}");
        }
    }
}
