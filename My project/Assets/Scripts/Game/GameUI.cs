using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Heist
{
    /// Big-screen HUD built in code: flashy timer, holder banner, hold-time bars, event ticker, and the full-screen
    /// "NEW HOLDER" splash with the carrier's sprite. Subscribes to MatchManager events.
    public class GameUI : MonoBehaviour
    {
        public static GameUI Instance { get; private set; }

        Canvas _canvas;
        TextMeshProUGUI _timer, _banner, _bannerSub, _ticker, _overtime;
        Image _bannerBg, _splashBg, _splashSprite, _flash, _bannerStripe;
        RectTransform _bannerRect, _splashRect, _splashSpriteRect;
        TextMeshProUGUI _splashName, _splashTitle, _splashTeam;
        readonly List<(Image bar, TextMeshProUGUI label, string team)> _bars = new();
        readonly List<string> _events = new();
        int _lastSecond = -1;
        Coroutine _splashCo;

        public static GameUI Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameUI");
            return go.AddComponent<GameUI>();
        }

        void Awake() { Instance = this; DontDestroyOnLoad(gameObject); Build(); }

        void Start()
        {
            var mm = MatchManager.Instance; if (mm == null) return;
            mm.HolderChanged += OnHolder;
            // panel log shows gift events only — item pickup/use spam is noise
            mm.GameEvent += (k, t) => { if (k == "pickup" || k == "steal" || k == "pass" || k == "drop" || k == "overtime") AddEvent(t); };
            mm.GameOver += OnGameOver;
            mm.PhaseChanged += p => { if (p == "playing") { _events.Clear(); _ticker.text = ""; BuildBars(mm); SetBanner(null); } };
            if (mm.phase == "playing") { BuildBars(mm); SetBanner(mm.Carrier); }
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            gameObject.AddComponent<GraphicRaycaster>();

            // flash overlay (steals) and splash (new holder), both hidden until used
            _flash = Img("Flash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0)); _flash.raycastTarget = false;
            _splashBg = Img("Splash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0)); _splashRect = _splashBg.rectTransform;
            _splashSprite = Img("SplashSprite", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(256, 512), Color.white, _splashBg.transform); _splashSprite.preserveAspect = true; _splashSpriteRect = _splashSprite.rectTransform;
            _splashTitle = Txt("SplashTitle", new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1600, 120), 84, Color.white, _splashBg.transform);
            _splashName = Txt("SplashName", new Vector2(0.5f, 0.5f), new Vector2(0, -280), new Vector2(1600, 140), 110, Color.white, _splashBg.transform);
            _splashTeam = Txt("SplashTeam", new Vector2(0.5f, 0.5f), new Vector2(0, -380), new Vector2(1600, 80), 56, Color.white, _splashBg.transform);
            _splashBg.gameObject.SetActive(false);

            // ---- right side panel (~24% of a 1920-wide reference) holding all match info
            var panel = Img("Panel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.05f, 0.10f, 0.94f));
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(1, 0); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(1, 0.5f);
            prt.offsetMin = new Vector2(-460, 0); prt.offsetMax = Vector2.zero;

            // timer top of panel with a dark plate
            var plate = Img("TimerPlate", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -64), new Vector2(400, 116), new Color(0.09f, 0.09f, 0.18f, 0.95f), panel.transform);
            _timer = Txt("Timer", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 116), 82, Color.white, plate.transform);
            _timer.text = "4:00"; _timer.fontStyle = FontStyles.Bold;
            _overtime = Txt("Overtime", new Vector2(0.5f, 1), new Vector2(0, -186), new Vector2(420, 44), 30, new Color(1f, 0.42f, 0.42f), panel.transform); _overtime.text = "";

            // holder banner under the timer
            _bannerBg = Img("Banner", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -270), new Vector2(430, 92), new Color(0.3f, 0.3f, 0.35f, 0.9f), panel.transform); _bannerRect = _bannerBg.rectTransform;
            _bannerStripe = Img("Stripe", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(16, 92), Color.white, _bannerBg.transform);
            _banner = Txt("BannerText", new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(400, 56), 34, Color.white, _bannerBg.transform); _banner.fontStyle = FontStyles.Bold; _banner.textWrappingMode = TextWrappingModes.NoWrap; _banner.enableAutoSizing = true; _banner.fontSizeMin = 14; _banner.fontSizeMax = 34; // one line, shrinks for long team names so it never runs into the player name
            _bannerSub = Txt("BannerSub", new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(400, 30), 24, new Color(1, 1, 1, 0.85f), _bannerBg.transform);
            SetBanner(null);

            // gift-event log, bottom of the panel
            _ticker = Txt("Ticker", new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(420, 380), 24, Color.white, panel.transform);
            _ticker.alignment = TextAlignmentOptions.BottomLeft; _ticker.textWrappingMode = TextWrappingModes.Normal; _ticker.text = "";
        }

        void BuildBars(MatchManager mm)
        {
            foreach (var b in _bars) Destroy(b.bar.transform.parent.gameObject);
            _bars.Clear();
            var panel = transform.Find("Panel"); if (panel == null) return;
            var teams = new List<string>(); foreach (var p in mm.players) if (!teams.Contains(p.teamId)) teams.Add(p.teamId);
            teams.Sort();
            for (int i = 0; i < teams.Count; i++)
            {
                var row = Img("Row_" + teams[i], new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -400 - i * 48), new Vector2(410, 40), new Color(0.09f, 0.09f, 0.18f, 0.8f), panel);
                var bar = Img("Bar", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(0, 30), TeamInfo.Color(teams[i]), row.transform);
                var label = Txt("Label", new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(390, 40), 22, Color.white, row.transform); label.alignment = TextAlignmentOptions.Left; label.fontStyle = FontStyles.Bold;
                label.text = TeamInfo.Name(teams[i]);
                _bars.Add((bar, label, teams[i]));
            }
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            var mm = MatchManager.Instance; if (mm == null) return;
            _canvas.enabled = mm.phase != "lobby"; // the Lobby scene has its own screen
            if (mm.phase == "playing" || mm.phase == "over")
            {
                float left = mm.TimeLeft; int sec = Mathf.CeilToInt(left);
                _timer.text = $"{sec / 60}:{sec % 60:00}";
                bool hurry = left <= 30f;
                _timer.color = hurry ? Color.Lerp(new Color(1f, 0.3f, 0.3f), Color.white, Mathf.PingPong(Time.time * 4f, 1f)) : Color.white;
                if (sec != _lastSecond) { _lastSecond = sec; if (hurry && mm.phase == "playing") StartCoroutine(Punch(_timer.rectTransform, 1.25f, 0.25f)); }
                _overtime.text = mm.overtime ? "OVERTIME: FIRST GRAB WINS" : "";
            }
            float total = 0.01f; foreach (var kv in mm.holdSeconds) total = Mathf.Max(total, kv.Value);
            foreach (var (bar, label, team) in _bars)
            {
                float v = mm.holdSeconds.TryGetValue(team, out var s) ? s : 0;
                bar.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(bar.rectTransform.sizeDelta.x, 400f * (v / Mathf.Max(total, 1f)), Time.deltaTime * 5f), 30);
                label.text = $"{TeamInfo.Name(team)}  {v:0}s";
            }
        }

        // ------------------------------------------------------------------ events
        void OnHolder(PlayerController nc, PlayerController prev, string reason)
        {
            SetBanner(nc);
            if (reason == "steal") StartCoroutine(Flash(new Color(1, 1, 1, 0.6f), 0.25f));
            if (nc != null && (reason == "steal" || reason == "pickup") && (prev == null || prev.teamId != nc.teamId))
            {
                if (_splashCo != null) StopCoroutine(_splashCo);
                _splashCo = StartCoroutine(Splash(nc, reason));
            }
        }

        void SetBanner(PlayerController c)
        {
            if (c == null)
            {
                _bannerBg.color = new Color(0.25f, 0.25f, 0.32f, 0.92f); _bannerStripe.color = Color.white;
                _banner.text = "THE GIFT IS LOOSE!"; _bannerSub.text = "grab it";
            }
            else
            {
                var col = TeamInfo.Color(c.teamId);
                _bannerBg.color = new Color(col.r * 0.55f, col.g * 0.55f, col.b * 0.55f, 0.95f); _bannerStripe.color = col;
                _banner.text = $"TEAM {TeamInfo.Name(c.teamId)} HOLDS THE GIFT"; _bannerSub.text = c.playerName;
            }
            StartCoroutine(Punch(_bannerRect, 1.12f, 0.3f));
        }

        void OnGameOver(string team, PlayerController c)
        {
            if (_splashCo != null) StopCoroutine(_splashCo);
            _splashCo = StartCoroutine(Splash(c, "win", team));
        }

        public void AddEvent(string text)
        {
            _events.Add(text);
            while (_events.Count > 5) _events.RemoveAt(0);
            _ticker.text = string.Join("\n", _events);
        }

        // ------------------------------------------------------------------ animations
        IEnumerator Splash(PlayerController c, string reason, string winnerTeam = null)
        {
            bool win = reason == "win";
            string teamId = c != null ? c.teamId : winnerTeam;
            var col = teamId != null ? TeamInfo.Color(teamId) : new Color(0.3f, 0.3f, 0.4f);
            _splashBg.gameObject.SetActive(true);
            _splashBg.color = new Color(col.r * 0.35f, col.g * 0.35f, col.b * 0.35f, 0.92f);
            var sr = c != null ? c.GetComponentInChildren<SpriteAnimator>()?.GetComponent<SpriteRenderer>() : null;
            _splashSprite.sprite = sr != null ? sr.sprite : null; _splashSprite.enabled = _splashSprite.sprite != null;
            _splashTitle.text = win ? (teamId == null ? "THE GIFT REMAINS UNSTOLEN" : "WINNERS!") : reason == "steal" ? "HEIST!" : "GIFT TAKEN!";
            _splashName.text = c != null ? c.playerName.ToUpperInvariant() : "";
            _splashTeam.text = teamId != null ? $"TEAM {TeamInfo.Name(teamId)}" + (win ? "" : " HAS THE GIFT") : "nobody held the gift";
            if (win) _splashTeam.text += "\n<size=60%>host: press R for the lobby</size>";
            _splashTitle.color = _splashName.color = Color.white; _splashTeam.color = col;
            AudioManager.Instance?.Play(win ? "game_over" : "splash", 0.9f);

            float dur = win ? 12f : 1.6f, t = 0;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / 0.2f), o = Mathf.Clamp01((dur - t) / 0.3f);
                _splashRect.localScale = Vector3.one;
                float k = Mathf.Lerp(0.6f, 1f, Ease(u)) * (win ? 1f : 1f + Mathf.Sin(t * 10f) * 0.03f);
                _splashSpriteRect.localScale = Vector3.one * k;
                _splashTitle.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-1200, 0, Ease(u)), 330);
                _splashName.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(1200, 0, Ease(u)), -280);
                var a = Mathf.Min(u, o);
                _splashBg.color = new Color(col.r * 0.35f, col.g * 0.35f, col.b * 0.35f, 0.92f * a);
                foreach (var g in new Graphic[] { _splashSprite, _splashTitle, _splashName, _splashTeam }) { var gc = g.color; g.color = new Color(gc.r, gc.g, gc.b, a); }
                yield return null;
            }
            _splashBg.gameObject.SetActive(false);
        }

        IEnumerator Flash(Color c, float dur)
        {
            float t = 0;
            while (t < dur) { t += Time.deltaTime; _flash.color = new Color(c.r, c.g, c.b, c.a * (1 - t / dur)); yield return null; }
            _flash.color = Color.clear;
        }

        IEnumerator Punch(RectTransform r, float scale, float dur)
        {
            float t = 0;
            while (t < dur) { t += Time.deltaTime; float u = t / dur; r.localScale = Vector3.one * Mathf.Lerp(scale, 1f, Ease(u)); yield return null; }
            r.localScale = Vector3.one;
        }

        static float Ease(float u) => 1f - (1f - u) * (1f - u) * (1f - u);

        // ------------------------------------------------------------------ helpers
        Image Img(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color, Transform parent = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent != null ? parent : transform, false);
            var img = go.AddComponent<Image>(); img.color = color; img.raycastTarget = false;
            var rt = img.rectTransform; rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(anchorMin.x, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
            if (anchorMin == Vector2.zero && anchorMax == Vector2.one) { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
            else { rt.anchoredPosition = pos; rt.sizeDelta = size; }
            return img;
        }

        TextMeshProUGUI Txt(string name, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, Color color, Transform parent = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent != null ? parent : transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = fontSize; t.color = color; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            t.outlineWidth = 0.25f; t.outlineColor = new Color32(13, 10, 30, 255);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return t;
        }
    }
}
