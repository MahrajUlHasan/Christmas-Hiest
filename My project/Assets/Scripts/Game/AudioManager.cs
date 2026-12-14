using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// Background music + one-shot SFX from Resources/Audio (see ArtSource/audio/CREDITS.md). Reacts to MatchManager events.
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }
        [Range(0, 1)] public float musicVolume = 0.45f, sfxVolume = 0.9f;

        AudioSource _music, _sfx;
        readonly Dictionary<string, AudioClip> _clips = new();
        bool _hurry;

        public static AudioManager Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("AudioManager");
            return go.AddComponent<AudioManager>();
        }

        void Awake()
        {
            Instance = this; DontDestroyOnLoad(gameObject);
            // Scenes are built in code and their cameras have no AudioListener, so nothing was audible.
            // The manager survives scene loads, so one listener here covers lobby and every map.
            if (FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 0) gameObject.AddComponent<AudioListener>();
            AudioListener.volume = 1f;
            _music = gameObject.AddComponent<AudioSource>(); _music.loop = true; _music.volume = musicVolume;
            _sfx = gameObject.AddComponent<AudioSource>(); _sfx.volume = sfxVolume;
        }

        void Start()
        {
            PlayMusic("bgm_main");
            var mm = MatchManager.Instance;
            if (mm == null) return;
            mm.HolderChanged += (nc, prev, reason) =>
            {
                if (reason == "steal") { Play("steal"); Play("steal_fanfare", 0.7f); }
                else if (reason == "pickup") Play("pickup");
                else if (reason == "pass") Play("pass");
                else if (reason == "drop" && prev != null) Play("drop");
            };
            mm.GameEvent += (kind, text) =>
            {
                switch (kind)
                {
                    case "item_pickup": Play("item_pickup"); break;
                    case "item_use": Play("item_use"); break;
                    case "stun": Play("stun"); break;
                    case "freeze": Play("freeze"); break;
                    case "shield_block": Play("shield_block"); break;
                    case "overtime": Play("overtime"); _music.pitch = 1.12f; break;
                }
            };
            mm.PhaseChanged += p => { if (p == "playing") { _music.pitch = 1f; _hurry = false; PlayMusic("bgm_main"); } };
            mm.GameOver += (team, c) => { Play("game_over"); _music.pitch = 1f; };
        }

        void Update()
        {
            var mm = MatchManager.Instance;
            if (mm == null || mm.phase != "playing") return;
            // last 30 s: music speeds up a touch; last 10 s: tick every second
            if (!_hurry && mm.TimeLeft <= 30f) { _hurry = true; _music.pitch = 1.08f; }
            int left = Mathf.CeilToInt(mm.TimeLeft);
            if (left <= 10 && left != _lastTick && left > 0) { _lastTick = left; Play(left <= 3 ? "final_beep" : "tick", 0.8f); }
        }
        int _lastTick = -1;

        public void PlayMusic(string name)
        {
            var clip = Load(name);
            if (clip == null || _music.clip == clip) return;
            _music.clip = clip; _music.Play();
        }

        public void Play(string name, float volume = 1f)
        {
            var clip = Load("sfx_" + name) ?? Load(name);
            if (clip != null) _sfx.PlayOneShot(clip, volume * sfxVolume);
        }

        AudioClip Load(string name)
        {
            if (_clips.TryGetValue(name, out var c)) return c;
            c = Resources.Load<AudioClip>("Audio/" + name);
            _clips[name] = c;
            return c;
        }
    }
}
