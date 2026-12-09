using System.Collections;
using System.IO;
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
        Transform _roster; TextMeshProUGUI _mapLabel, _count, _controls;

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
            _status = Txt("Status", new Vector2(0.5f, 0), new Vector2(0, 40), 26, new Color(0.7f, 0.8f, 1f)); _status.text = "";
            _controls = Txt("Controls", new Vector2(1, 0), new Vector2(-40, 40), 30, Color.white); _controls.alignment = TextAlignmentOptions.BottomRight; _controls.rectTransform.sizeDelta = new Vector2(760, 260); _controls.text = "";
            // roster: team cards down the left, player count + map on the right
            var rosterGo = new GameObject("Roster"); rosterGo.transform.SetParent(transform, false);
            var rrt = rosterGo.AddComponent<RectTransform>(); rrt.anchorMin = new Vector2(0, 1); rrt.anchorMax = new Vector2(0, 1); rrt.pivot = new Vector2(0, 1); rrt.anchoredPosition = new Vector2(40, -40); rrt.sizeDelta = new Vector2(480, 1000);
            var vl = rosterGo.AddComponent<VerticalLayoutGroup>(); vl.spacing = 12; vl.childForceExpandHeight = false; vl.childControlHeight = true; vl.childControlWidth = true;
            _roster = rosterGo.transform;
            _count = Txt("Count", new Vector2(1, 1), new Vector2(-40, -40), 40, Color.white); _count.alignment = TextAlignmentOptions.TopRight; _count.rectTransform.sizeDelta = new Vector2(600, 60); _count.text = "";
            _mapLabel = Txt("Map", new Vector2(1, 1), new Vector2(-40, -100), 32, new Color(1f, 0.85f, 0.3f)); _mapLabel.alignment = TextAlignmentOptions.TopRight; _mapLabel.rectTransform.sizeDelta = new Vector2(600, 50); _mapLabel.text = "";
        }

        public void Show(string code, string joinUrl, string qrUrl)
        {
            _root.SetActive(true);
            _code.text = string.IsNullOrEmpty(code) ? "----" : code;
            _url.text = string.IsNullOrEmpty(joinUrl) ? "" : joinUrl + "/?room=" + code;
            if (!string.IsNullOrEmpty(qrUrl)) StartCoroutine(LoadQr(qrUrl));
        }

        public void Hide() { _root.SetActive(false); }

        /// Team cards from lobby_state: colored header with the team name, members underneath, unassigned players last.
        public void SetRoster(System.Collections.Generic.List<object> players, System.Collections.Generic.List<object> teams, string mapId)
        {
            foreach (Transform c in _roster) Destroy(c.gameObject);
            int total = 0; var loose = new System.Collections.Generic.List<string>();
            if (players != null) foreach (var o in players) if (o is System.Collections.Generic.Dictionary<string, object> p) { total++; if (string.IsNullOrEmpty(Json.Str(p, "teamId"))) loose.Add(Json.Str(p, "name")); }
            if (teams != null) foreach (var o in teams) if (o is System.Collections.Generic.Dictionary<string, object> t)
            {
                var id = Json.Str(t, "id"); var members = Json.Arr(t, "members");
                var names = new System.Collections.Generic.List<string>(); if (members != null) foreach (var m in members) names.Add(m.ToString());
                Card(TeamInfo.Name(id), TeamInfo.Color(id), names);
            }
            if (loose.Count > 0) Card("PICKING A TEAM", new Color(0.4f, 0.4f, 0.5f), loose);
            _count.text = total == 0 ? "Waiting for players..." : $"{total} player{(total == 1 ? "" : "s")} joined";
            var map = System.Array.Find(MapRegistry.All, m => m.id == mapId);
            _mapLabel.text = string.IsNullOrEmpty(map.id) ? "" : "Map: " + map.name;
        }

        void Card(string title, Color color, System.Collections.Generic.List<string> members)
        {
            var card = new GameObject("Card").AddComponent<Image>(); card.transform.SetParent(_roster, false); card.color = new Color(color.r * 0.3f, color.g * 0.3f, color.b * 0.3f, 0.9f);
            var le = card.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 44 + members.Count * 30 + 12;
            var head = new GameObject("Head").AddComponent<Image>(); head.transform.SetParent(card.transform, false); head.color = color;
            var hrt = head.rectTransform; hrt.anchorMin = new Vector2(0, 1); hrt.anchorMax = new Vector2(1, 1); hrt.pivot = new Vector2(0.5f, 1); hrt.anchoredPosition = Vector2.zero; hrt.sizeDelta = new Vector2(0, 44);
            var ht = new GameObject("T").AddComponent<TextMeshProUGUI>(); ht.transform.SetParent(head.transform, false); ht.text = title; ht.fontSize = 28; ht.fontStyle = FontStyles.Bold; ht.color = Color.white; ht.alignment = TextAlignmentOptions.MidlineLeft; ht.margin = new Vector4(14, 0, 0, 0);
            var htr = ht.rectTransform; htr.anchorMin = Vector2.zero; htr.anchorMax = Vector2.one; htr.offsetMin = htr.offsetMax = Vector2.zero;
            var body = new GameObject("Body").AddComponent<TextMeshProUGUI>(); body.transform.SetParent(card.transform, false); body.text = string.Join("\n", members); body.fontSize = 24; body.color = Color.white; body.alignment = TextAlignmentOptions.TopLeft; body.margin = new Vector4(14, 6, 0, 0);
            var brt = body.rectTransform; brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 1); brt.offsetMin = new Vector2(0, 0); brt.offsetMax = new Vector2(0, -44);
        }

        IEnumerator LoadQr(string url)
        {
            using var req = UnityWebRequestTexture.GetTexture(url);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            var tex = DownloadHandlerTexture.GetContent(req); tex.filterMode = FilterMode.Point;
            _qr.texture = tex; _qr.enabled = true;
            // also save it next to the app so the host can print it or paste it in a chat
            try { File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "qr-" + _code.text + ".png"), tex.EncodeToPNG()); } catch { }
        }

        void Update()
        {
            var c = HeistClient.Instance;
            if (c == null) return;
            _hint.text = c.connected ? "Scan to join on your phone" : "Connecting to server " + c.serverUrl + " ... " + ServerLauncher.Status;
            var map = MapRegistry.All[Mathf.Clamp(c.mapIndex, 0, MapRegistry.All.Length - 1)];
            string gate = c.CanStart ? "<color=#6fe08a>ENTER  start the match</color>" : "<color=#ff6b6b>Need 2+ teams with players to start</color>";
            _controls.text = $"<b>HOST CONTROLS</b>\n{gate}\n<  >  map: <color=#ffe066>{map.name}</color>\n^  v  duration: <color=#ffe066>{c.durationSec / 60}:{c.durationSec % 60:00}</color>\nR  reset room";
            _status.text = string.IsNullOrEmpty(c.joinUrl) ? "" : "Host from a phone instead: " + c.joinUrl + "/host?room=" + c.roomCode;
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
