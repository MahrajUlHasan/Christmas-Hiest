using UnityEngine;

namespace Heist
{
    /// Spawns a configured player from Resources/Player.prefab with the right team sheet and label.
    public static class PlayerFactory
    {
        static GameObject _prefab;

        public static PlayerController Spawn(string name, string teamId, Vector2 pos, Transform parent = null)
        {
            if (_prefab == null) _prefab = Resources.Load<GameObject>("Player");
            var go = Object.Instantiate(_prefab, pos, Quaternion.identity, parent);
            go.name = name;
            var pc = go.GetComponent<PlayerController>();
            pc.playerName = name; pc.teamId = teamId;
            var sheet = Resources.Load<CharacterSheet>("Sheets/" + teamId) ?? Resources.Load<CharacterSheet>("Sheets/t1");
            var anim = go.GetComponentInChildren<SpriteAnimator>();
            anim.SetSheet(sheet);
            var label = go.GetComponentInChildren<TMPro.TextMeshPro>();
            if (label != null)
            {
                // big black bold name with a white outline — readable across the whole map
                label.text = name;
                label.fontSize = 3.6f;
                label.fontStyle = TMPro.FontStyles.Bold;
                label.color = Color.black;
                label.outlineWidth = 0.45f;
                label.outlineColor = new Color(1f, 1f, 1f, 0.9f);
            }
            ElevationLayers.Set(pc, 0);
            return pc;
        }
    }
}
