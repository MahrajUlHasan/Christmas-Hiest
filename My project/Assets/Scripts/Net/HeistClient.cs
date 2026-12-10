using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Heist.Net
{
    /// The big screen's connection to Amir's server (shared/protocol.md v3, role=game).
    /// Creates (or joins) a room, reports the map list, spawns the roster on match_start, feeds phone inputs
    /// into PlayerControllers and streams game events + private player_state back out.
    public class HeistClient : MonoBehaviour
    {
        public static HeistClient Instance { get; private set; }

        [Header("Server")]
        public string serverUrl = "http://localhost:3000";
        [Tooltip("Leave empty to create a new room on start. Set to join an existing room (e.g. one the host page created).")]
        public string roomCode = "";

        [Header("State (read-only)")]
        public string phase = "lobby";
        public string mapId = "workshop";
        public string joinUrl = "";
        public bool connected;

        ClientWebSocket _ws, _host;
        CancellationTokenSource _cts;
        [Header("Host controls (on the big screen)")]
        public int durationSec = 240;
        public int mapIndex;
        public int lobbyTeams, lobbyPlayers;
        readonly ConcurrentQueue<string> _inbox = new();
        readonly Dictionary<string, PlayerController> _players = new();
        readonly Dictionary<string, string> _lastState = new();
        double _serverNowAtSync; float _localAtSync;
        float _nextTimer, _nextStats, _nextState;
        MapInfo _map;
        bool _matchPending;
        Dictionary<string, object> _pendingStart;

        public double ServerNowMs => _serverNowAtSync + (Time.time - _localAtSync) * 1000.0;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (MatchManager.Instance == null) gameObject.AddComponent<MatchManager>();
        }

        IEnumerator Start()
        {
            var mm = MatchManager.Instance;
            mm.PhaseChanged += OnPhase;
            mm.HolderChanged += OnHolder;
            mm.GameEvent += OnEvent;
            mm.GameOver += OnGameOver;
            yield return ServerLauncher.EnsureRunning(serverUrl);
            yield return RoomSetup();
            Connect();
        }

        // ------------------------------------------------------------------ room + websocket
        IEnumerator RoomSetup()
        {
            if (string.IsNullOrEmpty(roomCode))
            {
                using var req = UnityWebRequest.PostWwwForm(serverUrl + "/rooms", "");
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) roomCode = Json.Str(Json.ParseObject(req.downloadHandler.text), "code");
                else Debug.LogWarning("HeistClient: could not create room: " + req.error);
            }
            using (var lan = UnityWebRequest.Get(serverUrl + "/lan"))
            {
                yield return lan.SendWebRequest();
                if (lan.result == UnityWebRequest.Result.Success) joinUrl = Json.Str(Json.ParseObject(lan.downloadHandler.text), "url");
            }
            LobbyUI.Instance?.Show(roomCode, joinUrl, serverUrl + "/qr.png?room=" + roomCode);
        }

        async void Connect()
        {
            if (string.IsNullOrEmpty(roomCode)) { Debug.LogError("HeistClient: no room code"); return; }
            _cts = new CancellationTokenSource();
            var wsUrl = serverUrl.Replace("http://", "ws://").Replace("https://", "wss://") + "/ws?role=game&room=" + roomCode;
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    _ws = new ClientWebSocket();
                    await _ws.ConnectAsync(new Uri(wsUrl), _cts.Token);
                    connected = true;
                    _ = ConnectHost();
                    Debug.Log("HeistClient: connected to " + wsUrl);
                    await ReceiveLoop();
                }
                catch (Exception e) { if (!_cts.IsCancellationRequested) Debug.LogWarning("HeistClient: " + e.Message); }
                connected = false;
                if (_cts.IsCancellationRequested) break;
                await Task.Delay(2000);
            }
        }

        /// Second socket as role=host so the laptop running the screen can start/reset without the /host page.
        async Task ConnectHost()
        {
            try
            {
                _host?.Dispose();
                _host = new ClientWebSocket();
                var url = serverUrl.Replace("http://", "ws://").Replace("https://", "wss://") + "/ws?role=host&room=" + roomCode;
                await _host.ConnectAsync(new Uri(url), _cts.Token);
                var buf = new byte[1 << 14];
                while (_host.State == WebSocketState.Open && !_cts.IsCancellationRequested) await _host.ReceiveAsync(new ArraySegment<byte>(buf), _cts.Token); // drain; the game socket already gets everything we need
            }
            catch (Exception e) { if (!_cts.IsCancellationRequested) Debug.LogWarning("HeistClient host socket: " + e.Message); }
        }

        void SendHost(Dictionary<string, object> msg)
        {
            if (_host == null || _host.State != WebSocketState.Open) { Debug.LogWarning("HeistClient: host socket not open"); return; }
            var bytes = Encoding.UTF8.GetBytes(Json.Serialize(msg));
            _ = _host.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
        }

        public bool CanStart => connected && phase == "lobby" && lobbyTeams >= 2;
        public void HostStart() { if (!CanStart) return; var m = Msg("host_start"); m["durationSec"] = durationSec; SendHost(m); }
        public void HostSelectMap(int delta)
        {
            mapIndex = (mapIndex + delta + MapRegistry.All.Length) % MapRegistry.All.Length;
            var m = Msg("host_select_map"); m["mapId"] = MapRegistry.All[mapIndex].id; SendHost(m);
        }
        public void HostReset() { SendHost(Msg("host_reset")); }

        async Task ReceiveLoop()
        {
            var buf = new byte[1 << 16]; var sb = new StringBuilder();
            while (_ws.State == WebSocketState.Open && !_cts.IsCancellationRequested)
            {
                var r = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), _cts.Token);
                if (r.MessageType == WebSocketMessageType.Close) break;
                sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
                if (r.EndOfMessage) { _inbox.Enqueue(sb.ToString()); sb.Clear(); }
            }
        }

        public void Send(Dictionary<string, object> msg)
        {
            if (_ws == null || _ws.State != WebSocketState.Open) return;
            var bytes = Encoding.UTF8.GetBytes(Json.Serialize(msg));
            try { _ = _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token); }
            catch (Exception e) { Debug.LogWarning("HeistClient send: " + e.Message); }
        }

        Dictionary<string, object> Msg(string type) => new() { ["type"] = type };

        void OnDestroy() { _cts?.Cancel(); try { _ws?.Dispose(); _host?.Dispose(); } catch { } }

        /// Big-screen host keys: Enter start, Left/Right map, Up/Down duration, R reset (lobby or game over).
        void HostKeys()
        {
            var k = UnityEngine.InputSystem.Keyboard.current; if (k == null) return;
            var mm = MatchManager.Instance;
            if (phase == "lobby")
            {
                if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) HostStart();
                if (k.leftArrowKey.wasPressedThisFrame) HostSelectMap(-1);
                if (k.rightArrowKey.wasPressedThisFrame) HostSelectMap(1);
                if (k.upArrowKey.wasPressedThisFrame) durationSec = Mathf.Min(900, durationSec + 30);
                if (k.downArrowKey.wasPressedThisFrame) durationSec = Mathf.Max(30, durationSec - 30);
            }
            if (k.rKey.wasPressedThisFrame && (phase == "lobby" || (mm != null && mm.phase == "over"))) HostReset();
            if (k.escapeKey.wasPressedThisFrame && phase == "lobby") Application.Quit();
        }

        // ------------------------------------------------------------------ inbound
        void Update()
        {
            HostKeys();
            while (_inbox.TryDequeue(out var raw))
            {
                Dictionary<string, object> m;
                try { m = Json.ParseObject(raw); } catch { continue; }
                if (m == null) continue;
                Handle(m);
            }
            var mm = MatchManager.Instance;
            if (mm == null || !connected) return;
            if (mm.phase == "playing" && Time.time >= _nextTimer)
            {
                _nextTimer = Time.time + 1f;
                var t = Msg("timer"); t["endsAtMs"] = ServerNowMs + mm.TimeLeft * 1000.0; t["serverNowMs"] = ServerNowMs; t["overtime"] = mm.overtime; Send(t);
            }
            if (mm.phase == "playing" && Time.time >= _nextStats) { _nextStats = Time.time + 5f; SendStats("stats_update"); }
            if (mm.phase == "playing" && Time.time >= _nextPos) { _nextPos = Time.time + 0.1f; SendPositions(); }
            if (Time.time >= _nextState) { _nextState = Time.time + 0.2f; foreach (var pc in _players.Values) SendPlayerState(pc, false); }
        }

        /// 10 Hz spectator snapshot for the /host canvas board: player positions, gift, map size.
        float _nextPos;
        void SendPositions()
        {
            var mm = MatchManager.Instance;
            var ps = new List<object>();
            foreach (var pc in mm.players)
            {
                var v = (Vector2)pc.transform.position;
                ps.Add(new Dictionary<string, object>
                {
                    ["name"] = pc.playerName, ["teamId"] = pc.teamId, ["x"] = v.x, ["y"] = v.y,
                    ["e"] = pc.Elevation, ["carrying"] = pc.Carrying, ["fx"] = pc.Facing.x, ["fy"] = pc.Facing.y,
                });
            }
            var m = Msg("positions"); m["to"] = "host";
            m["players"] = ps;
            if (mm.gift != null) { var g = mm.gift.Position; m["gift"] = new Dictionary<string, object> { ["x"] = g.x, ["y"] = g.y, ["state"] = mm.gift.state.ToString() }; }
            if (_map != null) m["size"] = new Dictionary<string, object> { ["x"] = _map.size.x, ["y"] = _map.size.y };
            Send(m);
        }

        void Handle(Dictionary<string, object> m)
        {
            switch (Json.Str(m, "type"))
            {
                case "welcome":
                    SendMapList();
                    phase = Json.Str(m, "phase", "lobby");
                    ApplyTeams(Json.Arr(m, "teams"));
                    if (phase == "playing" || phase == "countdown")
                    {
                        // server thinks a match is running (we reconnected). Report where we really are.
                        var mm = MatchManager.Instance;
                        var p = Msg("phase"); p["phase"] = mm.phase == "playing" ? "playing" : "lobby"; p["serverNowMs"] = ServerNowMs; Send(p);
                        if (mm.phase == "playing") SendGameState(null);
                    }
                    break;
                case "lobby_state":
                    ApplyTeams(Json.Arr(m, "teams"));
                    phase = Json.Str(m, "phase", phase);
                    var lt = Json.Arr(m, "teams"); lobbyTeams = 0;
                    if (lt != null) foreach (var o in lt) if (o is Dictionary<string, object> t && (Json.Arr(t, "members")?.Count ?? 0) > 0) lobbyTeams++;
                    lobbyPlayers = Json.Arr(m, "players")?.Count ?? 0;
                    var curMap = Json.Str(m, "mapId"); for (int i = 0; i < MapRegistry.All.Length; i++) if (MapRegistry.All[i].id == curMap) mapIndex = i;
                    LobbyUI.Instance?.SetRoster(Json.Arr(m, "players"), lt, curMap);
                    break;
                case "match_start": StartCoroutine(StartMatch(m)); break;
                case "player_input": OnInput(m); break;
                case "player_joined": OnPlayerJoined(Json.Str(m, "name"), Json.Str(m, "teamId")); break;
                case "player_left": if (_players.TryGetValue(Json.Str(m, "name"), out var gone)) gone.SetMove(Vector2.zero); break;
                case "reset": StartCoroutine(ResetToLobby()); break;
            }
        }

        void ApplyTeams(List<object> teams)
        {
            if (teams == null) return;
            foreach (var o in teams) if (o is Dictionary<string, object> t) TeamInfo.SetName(Json.Str(t, "id"), Json.Str(t, "name"));
        }

        IEnumerator StartMatch(Dictionary<string, object> m)
        {
            mapId = Json.Str(m, "mapId", "workshop");
            _serverNowAtSync = Json.Num(m, "serverNowMs", ServerNowMs); _localAtSync = Time.time;
            ApplyTeams(Json.Arr(m, "teams"));
            float duration = (float)Json.Num(m, "durationSec", 240);
            LobbyUI.Instance?.Hide();

            // load the map scene, then spawn the roster at their team zones
            var load = SceneManager.LoadSceneAsync(mapId, LoadSceneMode.Single);
            while (!load.isDone) yield return null;
            yield return null;
            _map = FindFirstObjectByType<MapInfo>();
            _players.Clear(); _lastState.Clear();
            var counts = new Dictionary<string, int>();
            var root = new GameObject("Players").transform;
            foreach (var o in Json.Arr(m, "players") ?? new List<object>())
            {
                if (o is not Dictionary<string, object> p) continue;
                string name = Json.Str(p, "name"), teamId = Json.Str(p, "teamId");
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(teamId)) continue;
                counts[teamId] = counts.GetValueOrDefault(teamId);
                var pc = PlayerFactory.Spawn(name, teamId, _map.SpawnFor(TeamInfo.Index(teamId), counts[teamId]++), root);
                _players[name] = pc;
            }
            var spawner = MatchManager.Instance.GetComponent<ItemSpawner>() ?? MatchManager.Instance.gameObject.AddComponent<ItemSpawner>();
            yield return null;
            MatchManager.Instance.StartMatch(duration, _map);
            spawner.Begin(_map);
        }

        void OnPlayerJoined(string name, string teamId)
        {
            if (string.IsNullOrEmpty(name) || _map == null || MatchManager.Instance.phase != "playing") return;
            if (_players.TryGetValue(name, out var existing)) { SendPlayerState(existing, true); SendGameState(name); return; }
            if (string.IsNullOrEmpty(teamId)) return;
            var pc = PlayerFactory.Spawn(name, teamId, _map.SpawnFor(TeamInfo.Index(teamId), _players.Values.Count(p => p.teamId == teamId)));
            pc.GetComponent<PlayerStatus>().Add(StatusKind.grace, 3f);
            _players[name] = pc;
            MatchManager.Instance.Register(pc);
            SendGameState(name);
        }

        void OnInput(Dictionary<string, object> m)
        {
            if (!_players.TryGetValue(Json.Str(m, "name"), out var pc)) return;
            switch (Json.Str(m, "kind"))
            {
                case "input":
                    var mv = Json.Obj(m, "move");
                    pc.SetMove(mv != null ? new Vector2((float)Json.Num(mv, "x"), (float)Json.Num(mv, "y")) : Vector2.zero);
                    break;
                case "dash": if (pc.Dash()) AudioManager.Instance?.Play("dash", 0.4f); break;
                case "use_item": pc.GetComponent<PlayerInventory>()?.Use(); break;
                case "pass": MatchManager.Instance.Pass(pc); break;
            }
        }

        IEnumerator ResetToLobby()
        {
            var mm = MatchManager.Instance;
            mm.ResetMatch(_map);
            _players.Clear();
            var load = SceneManager.LoadSceneAsync("Lobby", LoadSceneMode.Single);
            while (!load.isDone) yield return null;
            LobbyUI.Instance?.Show(roomCode, joinUrl, serverUrl + "/qr.png?room=" + roomCode);
            var p = Msg("phase"); p["phase"] = "lobby"; p["serverNowMs"] = ServerNowMs; Send(p);
        }

        // ------------------------------------------------------------------ outbound
        void SendMapList()
        {
            var maps = new List<object>();
            foreach (var mp in MapRegistry.All) maps.Add(new Dictionary<string, object> { ["id"] = mp.id, ["name"] = mp.name, ["desc"] = mp.desc, ["thumb"] = mp.thumb });
            var m = Msg("map_list"); m["maps"] = maps; Send(m);
        }

        void OnPhase(string p)
        {
            phase = p;
            var m = Msg("phase"); m["phase"] = p; m["serverNowMs"] = ServerNowMs;
            if (p == "countdown") m["startsAtMs"] = ServerNowMs + 3000;
            Send(m);
        }

        void OnHolder(PlayerController nc, PlayerController prev, string reason)
        {
            var m = Msg("holder_change");
            m["teamId"] = nc != null ? nc.teamId : null; m["name"] = nc != null ? nc.playerName : null; m["reason"] = reason;
            if (prev != null) m["fromName"] = prev.playerName;
            var pos = MatchManager.Instance.gift != null ? MatchManager.Instance.gift.Position : Vector2.zero;
            m["pos"] = new Dictionary<string, object> { ["x"] = pos.x, ["y"] = pos.y };
            Send(m);
            if (nc != null) SendPlayerState(nc, true);
            if (prev != null) SendPlayerState(prev, true);
        }

        void OnEvent(string kind, string text)
        {
            if (kind == "countdown") return;
            var m = Msg("event"); m["kind"] = kind; m["text"] = text; Send(m);
        }

        void OnGameOver(string winnerTeamId, PlayerController carrier)
        {
            var mm = MatchManager.Instance;
            var m = Msg("game_over");
            m["winnerTeamId"] = winnerTeamId; m["draw"] = winnerTeamId == null;
            m["winnerTeam"] = winnerTeamId != null ? TeamObj(winnerTeamId) : null;
            m["holder"] = carrier != null ? new Dictionary<string, object> { ["name"] = carrier.playerName, ["teamId"] = carrier.teamId } : null;
            var top = mm.steals.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault();
            var mvp = top != null ? mm.Find(top) : carrier; // most steals, or the final carrier when nobody stole
            m["mvp"] = mvp != null ? new Dictionary<string, object> { ["name"] = mvp.playerName, ["teamId"] = mvp.teamId, ["holdMs"] = mm.holdSeconds.GetValueOrDefault(mvp.teamId) * 1000.0, ["steals"] = mm.steals.GetValueOrDefault(mvp.playerName) } : null;
            m["holdMs"] = HoldMs(); m["steals"] = Steals();
            Send(m);
        }

        Dictionary<string, object> TeamObj(string teamId) => new()
        {
            ["id"] = teamId, ["name"] = TeamInfo.Name(teamId), ["color"] = "#" + ColorUtility.ToHtmlStringRGB(TeamInfo.Color(teamId)),
            ["members"] = _players.Values.Where(p => p.teamId == teamId).Select(p => (object)p.playerName).ToList(),
        };
        Dictionary<string, object> HoldMs() => MatchManager.Instance.holdSeconds.ToDictionary(kv => kv.Key, kv => (object)(kv.Value * 1000.0));
        Dictionary<string, object> Steals() => MatchManager.Instance.steals.ToDictionary(kv => kv.Key, kv => (object)kv.Value);

        void SendStats(string type) { var m = Msg(type); m["holdMs"] = HoldMs(); m["steals"] = Steals(); Send(m); }

        void SendPlayerState(PlayerController pc, bool force)
        {
            var st = pc.GetComponent<PlayerStatus>(); var inv = pc.GetComponent<PlayerInventory>();
            var statuses = new List<object>();
            var sig = new StringBuilder();
            foreach (var (kind, remaining) in st.Active()) { statuses.Add(new Dictionary<string, object> { ["kind"] = kind.ToString(), ["untilMs"] = ServerNowMs + remaining * 1000.0 }); sig.Append(kind).Append(';'); }
            sig.Append(inv != null ? inv.itemId : "").Append('|').Append(pc.Carrying).Append('|').Append(pc.DashReadyAt > Time.time);
            var s = sig.ToString();
            if (!force && _lastState.TryGetValue(pc.playerName, out var last) && last == s) return;
            _lastState[pc.playerName] = s;
            var m = Msg("player_state");
            m["to"] = pc.playerName; m["item"] = inv != null && inv.HasItem ? inv.itemId : null; m["carrying"] = pc.Carrying; m["statuses"] = statuses;
            m["dashReadyAtMs"] = ServerNowMs + Mathf.Max(0, pc.DashReadyAt - Time.time) * 1000.0; m["serverNowMs"] = ServerNowMs;
            Send(m);
        }

        void SendGameState(string to)
        {
            var mm = MatchManager.Instance;
            var m = Msg("game_state");
            if (to != null) m["to"] = to;
            m["phase"] = mm.phase; m["mapId"] = mapId;
            var c = mm.Carrier;
            m["holder"] = c != null ? new Dictionary<string, object> { ["name"] = c.playerName, ["teamId"] = c.teamId } : null;
            m["timerEndsAtMs"] = ServerNowMs + mm.TimeLeft * 1000.0; m["overtime"] = mm.overtime; m["serverNowMs"] = ServerNowMs;
            m["players"] = _players.Values.Select(p => (object)new Dictionary<string, object>
            {
                ["name"] = p.playerName, ["teamId"] = p.teamId, ["carrying"] = p.Carrying,
                ["pos"] = new Dictionary<string, object> { ["x"] = p.transform.position.x, ["y"] = p.transform.position.y },
                ["statuses"] = p.GetComponent<PlayerStatus>().Active().Select(a => (object)a.kind.ToString()).ToList(),
            }).ToList();
            m["items"] = FindObjectsByType<ItemPickup>(FindObjectsSortMode.None).Select(i => (object)new Dictionary<string, object> { ["id"] = i.itemId, ["pos"] = new Dictionary<string, object> { ["x"] = i.transform.position.x, ["y"] = i.transform.position.y } }).ToList();
            Send(m);
        }
    }

    /// Maps the screen can offer. Must match shared/maps.json (the server rejects unknown ids).
    public static class MapRegistry
    {
        public struct Map { public string id, name, desc, thumb; }
        public static readonly Map[] All =
        {
            new() { id = "workshop", name = "Santa's Workshop", desc = "Conveyor belts push you around the middle. A mezzanine overlooks the gift.", thumb = "map_workshop.png" },
            new() { id = "woods", name = "The Woods", desc = "A frozen pond, two snow forts, and a lot of trees to lose your pursuers in.", thumb = "map_woods.png" },
            new() { id = "market", name = "Christmas Market", desc = "Stalls make tight aisles, a stage overlooks the square, and the rink is a trap.", thumb = "map_market.png" },
        };
    }
}
