using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Heist.Net
{
    /// Big-screen lobby: room code, join URL, QR code, "waiting for host". Built in code, lives in the Lobby scene.
    public class LobbyUI : MonoBehaviour
    {
        public static LobbyUI Instance { get; private set; }
        TextMeshProUGUI _title, _code, _url, _hint, _status;
        RawImage _qr;
        GameObject _root;

        void Awake() { Instance = this; Build(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 90;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f; // scale by height so the stack never overlaps
            _root = gameObject;
            var bg = new GameObject("Bg").AddComponent<Image>(); bg.transform.SetParent(transform, false); bg.color = new Color(0.05f, 0.04f, 0.12f, 1f);
            var brt = bg.rectTransform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;

            _title = Txt("Title", new Vector2(0.5f, 1), new Vector2(0, -80), 96, new Color(1f, 0.42f, 0.42f)); _title.text = "CHRISTMAS HEIST"; _title.fontStyle = FontStyles.Bold;
            _hint = Txt("Hint", new Vector2(0.5f, 1), new Vector2(0, -190), 40, Color.white); _hint.text = "Scan to join on your phone";
            var qrGo = new GameObject("QR"); qrGo.transform.SetParent(transform, false);
            _qr = qrGo.AddComponent<RawImage>(); var qrt = _qr.rectTransform; qrt.anchorMin = qrt.anchorMax = new Vector2(0.5f, 0.5f); qrt.anchoredPosition = new Vector2(0, 60); qrt.sizeDelta = new Vector2(380, 380);
            _qr.color = Color.white; _qr.enabled = false;
            _code = Txt("Code", new Vector2(0.5f, 0), new Vector2(0, 190), 130, new Color(1f, 0.85f, 0.3f)); _code.fontStyle = FontStyles.Bold; _code.characterSpacing = 20;
            _url = Txt("Url", new Vector2(0.5f, 0), new Vector2(0, 110), 40, Color.white);
            _status = Txt("Status", new Vector2(0.5f, 0), new Vector2(0, 40), 30, new Color(0.7f, 0.8f, 1f)); _status.text = "Host: open /host, enter the code, pick a map and press Start";
        }

        public void Show(string code, string joinUrl, string qrUrl)
        {
            _root.SetActive(true);
            _code.text = string.IsNullOrEmpty(code) ? "----" : code;
            _url.text = string.IsNullOrEmpty(joinUrl) ? "" : joinUrl + "/?room=" + code;
            if (!string.IsNullOrEmpty(qrUrl)) StartCoroutine(LoadQr(qrUrl));
        }

        public void Hide() { _root.SetActive(false); }

        IEnumerator LoadQr(string url)
        {
            using var req = UnityWebRequestTexture.GetTexture(url);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            var tex = DownloadHandlerTexture.GetContent(req); tex.filterMode = FilterMode.Point;
            _qr.texture = tex; _qr.enabled = true;
        }

        void Update()
        {
            var c = HeistClient.Instance;
            if (c == null) return;
            _hint.text = c.connected ? "Scan to join on your phone" : "Connecting to server " + c.serverUrl + " ...";
        }

        TextMeshProUGUI Txt(string name, Vector2 anchor, Vector2 pos, float size, Color color)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var t = go.AddComponent<TextMeshProUGUI>(); t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.2f; t.outlineColor = new Color32(13, 10, 30, 255);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(1800, size * 1.4f);
            return t;
        }
    }
}
