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
                label.text = name;
                label.fontSize = 2.4f;
                label.fontStyle = TMPro.FontStyles.Bold;
                label.color = TeamInfo.Color(teamId);
                label.outlineWidth = 0.35f;
                label.outlineColor = new Color(0f, 0f, 0f, 0.9f);
            }
            ElevationLayers.Set(pc, 0);
            return pc;
        }
    }
}
