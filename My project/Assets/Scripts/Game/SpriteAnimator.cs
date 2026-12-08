using UnityEngine;

namespace Heist
{
    /// Plays CharacterSheet clips on a SpriteRenderer. Direction-aware: Play("walk", facing) picks walk_down/up/side and flips X for left.
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteAnimator : MonoBehaviour
    {
        public CharacterSheet sheet;

        SpriteRenderer _sr;
        CharacterSheet.Clip _clip;
        float _time;
        string _clipName;

        SpriteRenderer SR => _sr != null ? _sr : (_sr = GetComponent<SpriteRenderer>());
        void Awake() { _sr = GetComponent<SpriteRenderer>(); }

        public void SetSheet(CharacterSheet s) { sheet = s; _clip = null; _clipName = null; }

        /// baseName: idle | walk | dash | stunned | frozen. facing: unit-ish vector; (0,0) keeps the last direction.
        public void Play(string baseName, Vector2 facing)
        {
            string name = baseName;
            bool flip = SR.flipX;
            if (baseName == "idle" || baseName == "walk" || baseName == "dash")
            {
                if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y)) { name += "_side"; flip = facing.x < 0; }
                else if (facing.y > 0) name += "_up";
                else name += "_down";
            }
            SR.flipX = flip;
            if (name == _clipName) return;
            _clipName = name;
            _clip = sheet != null ? sheet.Get(name) : null;
            _time = 0;
            Apply();
        }

        void Update()
        {
            if (_clip == null || _clip.frames.Length <= 1) return;
            _time += Time.deltaTime;
            Apply();
        }

        void Apply()
        {
            if (_clip == null || _clip.frames.Length == 0) return;
            int i = Mathf.FloorToInt(_time * _clip.fps);
            i = _clip.loop ? i % _clip.frames.Length : Mathf.Min(i, _clip.frames.Length - 1);
            SR.sprite = _clip.frames[i];
        }
    }
}
