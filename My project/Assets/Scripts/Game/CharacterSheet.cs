using System;
using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// Frame-based animation data for one team skin. Built from player_tN.png + player_sheet.json by the editor tool.
    [CreateAssetMenu(menuName = "Heist/Character Sheet")]
    public class CharacterSheet : ScriptableObject
    {
        [Serializable]
        public class Clip
        {
            public string name;
            public Sprite[] frames;
            public float fps = 8;
            public bool loop = true;
        }

        public string teamId;
        public Clip[] clips;

        Dictionary<string, Clip> _byName;

        public Clip Get(string clipName)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, Clip>();
                foreach (var c in clips) _byName[c.name] = c;
            }
            return _byName.TryGetValue(clipName, out var clip) ? clip : null;
        }
    }
}
