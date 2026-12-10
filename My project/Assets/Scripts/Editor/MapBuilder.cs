using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Heist.EditorTools
{
    /// Builds a playable scene from a MapDefinition's ASCII rows. Re-running overwrites the scene.
    public static class MapBuilder
    {
        const string TilesDir = "Assets/Tiles", SpritesDir = "Assets/Sprites/Tiles", ScenesDir = "Assets/Scenes";

        // ---- legend: char -> what to place. floor = tile under it; wall = solid tile; prop = sprite object; zone = trigger
        class Entry { public string floor; public string wall; public string prop; public Zone.Kind? zone; public Vector2 push; public bool high; public bool ledge; public Vector2Int propSize = Vector2Int.one; public bool solidProp = true; }
        static readonly Dictionary<char, Entry> Legend = new()
        {
            // floors (ground level)
            ['.'] = new Entry(),
            ['w'] = new Entry { floor = "slate" },
            ['W'] = new Entry { floor = "slate_dark" },
            ['s'] = new Entry { floor = "snow" },
            ['p'] = new Entry { floor = "snow_packed" },
            ['o'] = new Entry { floor = "cobble_dark" },
            ['h'] = new Entry { floor = "snow_path" },
            ['e'] = new Entry { floor = "pond_edge" },
            ['i'] = new Entry { floor = "ice", zone = Zone.Kind.Ice },
            ['d'] = new Entry { floor = "snow_drift", zone = Zone.Kind.SnowDrift },
            ['c'] = new Entry { floor = "conveyor", zone = Zone.Kind.Conveyor, push = new Vector2(2.5f, 0) },
            ['C'] = new Entry { floor = "conveyor", zone = Zone.Kind.Conveyor, push = new Vector2(-2.5f, 0) },
            // high ground floors
            ['H'] = new Entry { floor = "carpet", high = true },
            ['Z'] = new Entry { floor = "stage", high = true },
            ['S'] = new Entry { floor = "snow_fort", high = true },
            ['R'] = new Entry { floor = "roof", high = true },
            ['k'] = new Entry { floor = "plank", high = true },
            ['l'] = new Entry { floor = "ledge", ledge = true },                       // cliff edge: blocks ground players, high players drop off it
            ['r'] = new Entry { floor = "ramp", zone = Zone.Kind.Ramp },               // stairs, up = +y (toward the top of the ASCII)
            // walls and solid props
            ['B'] = new Entry { wall = "wall_brick" },
            ['#'] = new Entry { wall = "wall_brick" },
            ['L'] = new Entry { wall = "wall_log" },
            ['t'] = new Entry { wall = "table" },
            ['f'] = new Entry { wall = "fence" },
            ['g'] = new Entry { wall = "log_pile" },
            ['T'] = new Entry { prop = "tree", propSize = new Vector2Int(2, 2) },
            ['q'] = new Entry { prop = "pine_small" },
            ['u'] = new Entry { prop = "stump" },
            ['b'] = new Entry { prop = "bush" },
            ['m'] = new Entry { prop = "lamp_post" },
            ['n'] = new Entry { prop = "snowman" },
            ['y'] = new Entry { prop = "candy_pole" },
            ['A'] = new Entry { prop = "stall", propSize = new Vector2Int(2, 2) },
            ['G'] = new Entry { prop = "stall_green", propSize = new Vector2Int(2, 2) },
            ['J'] = new Entry { prop = "gingerbread", propSize = new Vector2Int(2, 2) },
            ['V'] = new Entry { wall = "wall_brick", prop = "wreath", solidProp = false },
            ['x'] = new Entry { prop = "chimney" },
            // markers (floor = default): pedestal, item spawns, team spawns 1-6
            ['P'] = new Entry { prop = "pedestal", solidProp = false },
            ['*'] = new Entry(),
            ['1'] = new Entry(), ['2'] = new Entry(), ['3'] = new Entry(), ['4'] = new Entry(), ['5'] = new Entry(), ['6'] = new Entry(),
        };

        [MenuItem("Heist/3. Build All Maps")]
        public static void BuildAll()
        {
            EnsureTiles();
            foreach (var file in Directory.GetFiles("Assets/Maps", "*.map.txt"))
                Build(MapDefinition.Parse(File.ReadAllText(file)));
            Debug.Log("Heist: all maps built.");
        }

        public static Tile TileFor(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<Tile>($"{TilesDir}/{name}.asset");
            if (t == null) Debug.LogError("Heist: missing tile " + name);
            return t;
        }

        /// One Tile asset per sprite in Assets/Sprites/Tiles.
        public static void EnsureTiles()
        {
            Directory.CreateDirectory(TilesDir);
            foreach (var png in Directory.GetFiles(SpritesDir, "tile_*.png"))
            {
                var path = png.Replace('\\', '/');
                var name = Path.GetFileNameWithoutExtension(path).Substring("tile_".Length);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) continue;
                var tilePath = $"{TilesDir}/{name}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, tilePath); }
                tile.sprite = sprite;
                tile.colliderType = Tile.ColliderType.Grid;
                EditorUtility.SetDirty(tile);
            }
            AssetDatabase.SaveAssets();
        }

        public static void Build(MapDefinition def)
        {
            var rows = def.rows;
            int H = rows.Length, W = 0; foreach (var r in rows) W = Mathf.Max(W, r.Length);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // camera framing the whole map, pixel perfect at 16 PPU with a 960x544 reference
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera"; cam.orthographic = true; cam.orthographicSize = H / 2f;
            cam.transform.position = new Vector3(W / 2f, H / 2f, -10);
            cam.backgroundColor = new Color(0.68f, 0.78f, 0.91f); cam.clearFlags = CameraClearFlags.SolidColor; // pale winter sky
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cam.rect = new Rect(0, 0, 0.76f, 1f); // right ~24% of the screen belongs to the HUD side panel
            var pp = cam.gameObject.AddComponent<PixelPerfectCamera>();
            pp.assetsPPU = 16; pp.refResolutionX = W * 16; pp.refResolutionY = H * 16; pp.cropFrame = PixelPerfectCamera.CropFrame.None;

            var grid = new GameObject("Grid").AddComponent<Grid>();
            var floor = NewTilemap(grid, "Floor", -20, null);
            var floorHigh = NewTilemap(grid, "FloorHigh", -10, null);
            var walls = NewTilemap(grid, "Walls", 0, "Walls");
            var ledges = NewTilemap(grid, "Ledges", -9, "LedgeWall");
            var shadows = NewTilemap(grid, "Shadows", -8, null);
            bool IsWall(int x, int y) { if (y < 0 || y >= H || x < 0 || x >= W) return true; char c = x < rows[H - 1 - y].Length ? rows[H - 1 - y][x] : ' '; return Legend.TryGetValue(c, out var le) && le.wall != null; }
            var shadowTile = TileFor("shadow_s");
            var propsRoot = new GameObject("Props").transform;
            var zonesRoot = new GameObject("Zones").transform;
            var info = new GameObject("MapInfo").AddComponent<MapInfo>();
            info.mapId = def.mapId; info.displayName = def.displayName; info.size = new Vector2(W, H);
            var teamSpawns = new Vector2[6];

            var defaultTile = TileFor(def.defaultFloor);
            for (int row = 0; row < H; row++)
            {
                int y = H - 1 - row; // ASCII top row is the top of the map
                for (int x = 0; x < W; x++)
                {
                    char ch = x < rows[row].Length ? rows[row][x] : ' ';
                    if (!Legend.TryGetValue(ch, out var e)) e = Legend['.'];
                    var cell = new Vector3Int(x, y, 0);
                    var center = new Vector2(x + 0.5f, y + 0.5f);

                    // floor under everything
                    var floorTile = e.floor != null ? TileFor(e.floor) : defaultTile;
                    if (e.high) { floorHigh.SetTile(cell, floorTile); floor.SetTile(cell, defaultTile); }
                    else if (e.ledge) { ledges.SetTile(cell, floorTile); floor.SetTile(cell, defaultTile); }
                    else floor.SetTile(cell, floorTile);

                    if (e.wall != null)
                    {
                        // 2.5D: a wall block shows its front face on the row whose cell below is open floor; rows above show the flat top
                        bool face = !IsWall(x, y - 1);
                        string tileName = e.wall == "wall_brick" ? (face ? "wall_face" : "wall_top") : e.wall;
                        walls.SetTile(cell, TileFor(tileName));
                        if (face && y > 0) shadows.SetTile(new Vector3Int(x, y - 1, 0), shadowTile);
                    }
                    if ((e.ledge || e.prop != null) && y > 0 && !IsWall(x, y - 1)) shadows.SetTile(new Vector3Int(x, y - 1, 0), shadowTile);
                    if (e.prop != null) PlaceProp(e, x, y, propsRoot);
                    if (e.zone.HasValue) PlaceZone(e, center, zonesRoot);
                    if (e.ledge) { var z = PlaceZone(new Entry { zone = Zone.Kind.Ramp }, center, zonesRoot); z.name = "Ledge"; }

                    if (ch == 'P') info.pedestal = center;
                    else if (ch == '*') info.itemSpawns.Add(center);
                    else if (ch >= '1' && ch <= '6') teamSpawns[ch - '1'] = center;
                }
            }
            foreach (var s in teamSpawns) if (s != Vector2.zero) info.teamSpawns.Add(s);

            walls.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
            var wrb = walls.gameObject.AddComponent<Rigidbody2D>(); wrb.bodyType = RigidbodyType2D.Static;
            walls.gameObject.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Polygons;
            ledges.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
            var lrb = ledges.gameObject.AddComponent<Rigidbody2D>(); lrb.bodyType = RigidbodyType2D.Static;
            ledges.gameObject.AddComponent<CompositeCollider2D>();

            // invisible boundary so props with small colliders (trees) never let anyone out of the map
            var bounds = new GameObject("Bounds"); bounds.layer = LayerMask.NameToLayer("Walls");
            var edge = bounds.AddComponent<EdgeCollider2D>();
            edge.points = new[] { new Vector2(0, 0), new Vector2(W, 0), new Vector2(W, H), new Vector2(0, H), new Vector2(0, 0) };

            Directory.CreateDirectory(ScenesDir);
            var scenePath = $"{ScenesDir}/{def.mapId}.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AddToBuildSettings(scenePath);
            Debug.Log($"Heist: built {def.displayName} ({W}x{H}) -> {scenePath}");
        }

        static Tilemap NewTilemap(Grid grid, string name, int order, string layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(grid.transform, false);
            if (layer != null) go.layer = LayerMask.NameToLayer(layer);
            var tm = go.AddComponent<Tilemap>();
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingOrder = order;
            r.mode = TilemapRenderer.Mode.Individual; // lets tall tiles sort against sprites
            return tm;
        }

        static void PlaceProp(Entry e, int x, int y, Transform parent)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/tile_{e.prop}.png");
            var go = new GameObject(e.prop);
            go.transform.SetParent(parent, false);
            // bottom-center pivot: sit the prop on the bottom edge of its footprint
            go.transform.position = new Vector3(x + e.propSize.x / 2f, y, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = 10;
            if (e.solidProp) AddBlobShadow(go.transform, e.propSize.x);
            if (e.solidProp)
            {
                go.layer = LayerMask.NameToLayer("Walls");
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(e.propSize.x * 0.8f, 0.6f); // only the base blocks, so players can walk "behind" tall props
                col.offset = new Vector2(0, 0.3f);
            }
        }

        public static void AddBlobShadow(Transform parent, float widthTiles)
        {
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(parent, false);
            sh.transform.localPosition = new Vector3(0, 0.05f, 0);
            sh.transform.localScale = new Vector3(widthTiles, 1, 1);
            var sr = sh.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/tile_shadow_blob.png");
            sr.sortingOrder = 2; sr.color = new Color(1, 1, 1, 0.8f);
        }

        static GameObject PlaceZone(Entry e, Vector2 center, Transform parent)
        {
            var go = new GameObject(e.zone.ToString());
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.layer = LayerMask.NameToLayer("Zones");
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = Vector2.one * 0.98f;
            var z = go.AddComponent<Zone>(); z.kind = e.zone.Value; z.push = e.push; z.rampTo = 1;
            return go;
        }

        public static void AddToBuildSettings(string scenePath, bool first = false)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == scenePath || s.path.Contains("GetStarted"));
            if (first) scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true)); else scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// The boot scene: camera + HeistClient (creates the room, connects) + LobbyUI (code, QR, URL).
        [MenuItem("Heist/5. Build Lobby Scene")]
        public static void BuildLobby()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera"; cam.orthographic = true; cam.orthographicSize = 17; cam.transform.position = new Vector3(0, 0, -10);
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.12f); cam.clearFlags = CameraClearFlags.SolidColor;
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            var boot = new GameObject("Bootstrap"); boot.AddComponent<Heist.Net.HeistClient>();
            new GameObject("LobbyUI").AddComponent<Heist.Net.LobbyUI>();
            Directory.CreateDirectory(ScenesDir);
            var path = $"{ScenesDir}/Lobby.unity";
            EditorSceneManager.SaveScene(scene, path);
            AddToBuildSettings(path, true);
            Debug.Log("Heist: built Lobby scene -> " + path);
        }
    }
}
