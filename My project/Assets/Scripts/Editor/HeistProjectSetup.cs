using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Heist.EditorTools
{
    /// One-shot project configuration: physics layers for elevation, 2D renderer, Y-sorting, player prefab.
    public static class HeistProjectSetup
    {
        public static readonly string[] Layers = { "Walls", "LedgeWall", "PlayersGround", "PlayersHigh", "Zones" };

        [MenuItem("Heist/1. Setup Project")]
        public static void Setup()
        {
            PlayerSettings.runInBackground = true; // keep the match running while the editor is unfocused (MCP-driven tests)
            AddLayers();
            SetupPhysics();
            SetupRendering();
            BuildPlayerPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("Heist: project setup done.");
        }

        static void AddLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            foreach (var name in Layers)
            {
                bool exists = false;
                for (int i = 0; i < layers.arraySize; i++) if (layers.GetArrayElementAtIndex(i).stringValue == name) exists = true;
                if (exists) continue;
                for (int i = 8; i < layers.arraySize; i++)
                {
                    var el = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(el.stringValue)) { el.stringValue = name; break; }
                }
            }
            tagManager.ApplyModifiedProperties();
        }

        static void SetupPhysics()
        {
            int walls = LayerMask.NameToLayer("Walls"), ledge = LayerMask.NameToLayer("LedgeWall");
            int pg = LayerMask.NameToLayer("PlayersGround"), ph = LayerMask.NameToLayer("PlayersHigh"), zones = LayerMask.NameToLayer("Zones");
            // players on different levels never touch; ledges only stop ground-level players; zones are triggers for players only
            Physics2D.IgnoreLayerCollision(pg, ph, true);
            Physics2D.IgnoreLayerCollision(ph, ledge, true);
            Physics2D.IgnoreLayerCollision(pg, ledge, false);
            Physics2D.IgnoreLayerCollision(walls, walls, true);
            Physics2D.IgnoreLayerCollision(zones, walls, true);
            Physics2D.IgnoreLayerCollision(zones, ledge, true);
            Physics2D.IgnoreLayerCollision(zones, zones, true);
            Physics2D.gravity = Vector2.zero;
        }

        static void SetupRendering()
        {
            // 2D renderer so sprites, sorting layers and 2D lights all behave; Y-axis transparency sorting for the 3/4 view
            const string rendererPath = "Assets/Settings/Renderer2D.asset";
            var r2d = AssetDatabase.LoadAssetAtPath<Renderer2DData>(rendererPath);
            if (r2d == null) { r2d = ScriptableObject.CreateInstance<Renderer2DData>(); AssetDatabase.CreateAsset(r2d, rendererPath); }
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                var so = new SerializedObject(asset);
                var list = so.FindProperty("m_RendererDataList");
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).objectReferenceValue = r2d;
                so.FindProperty("m_DefaultRendererIndex").intValue = 0;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(asset);
            }
            GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
            GraphicsSettings.transparencySortAxis = new Vector3(0, 1, 0);
        }

        static void MapBlobShadow(GameObject go)
        {
            MapBuilder.AddBlobShadow(go.transform, 0.9f);
            // carrier beacon: team-colored ring under the feet, enabled only while carrying (toggled by Gift)
            var beacon = new GameObject("Beacon");
            beacon.transform.SetParent(go.transform, false);
            beacon.transform.localPosition = new Vector3(0, 0.1f, 0);
            beacon.transform.localScale = new Vector3(2.2f, 2.2f, 1);
            var bsr = beacon.AddComponent<SpriteRenderer>();
            bsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Tiles/tile_shadow_blob.png");
            bsr.color = new Color(1, 1, 1, 0.9f); bsr.sortingOrder = 3;
            beacon.AddComponent<BeaconPulse>();
            beacon.SetActive(false);
        }

        [MenuItem("Heist/2. Build Player Prefab")]
        public static void BuildPlayerPrefab()
        {
            const string path = "Assets/Resources/Player.prefab";
            System.IO.Directory.CreateDirectory("Assets/Resources");
            var go = new GameObject("Player");
            go.layer = LayerMask.NameToLayer("PlayersGround");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0; rb.freezeRotation = true; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.3f; col.offset = new Vector2(0, 0.35f); // feet area only, so heads can overlap in a crowd
            go.AddComponent<PlayerStatus>();
            go.AddComponent<PlayerInventory>();
            var pc = go.AddComponent<PlayerController>();

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            visual.layer = go.layer;
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            var anim = visual.AddComponent<SpriteAnimator>();
            anim.sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>("Assets/Resources/Sheets/t1.asset");
            pc.anim = anim; pc.visual = visual.transform;

            MapBlobShadow(go);

            var gift = new GameObject("Gift");
            gift.transform.SetParent(go.transform, false);
            gift.transform.localPosition = new Vector3(0, 2.0f, 0);
            gift.layer = go.layer;
            var gsr = gift.AddComponent<SpriteRenderer>();
            gsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Items/item_gift.png");
            gsr.sortingOrder = 11;
            gift.SetActive(false);

            var label = new GameObject("Name");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0, 2.1f, 0);
            var tm = label.AddComponent<TMPro.TextMeshPro>();
            tm.text = "Player"; tm.fontSize = 1.6f; tm.alignment = TMPro.TextAlignmentOptions.Center;
            tm.rectTransform.sizeDelta = new Vector2(6, 1);
            tm.sortingOrder = 12;

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            Debug.Log("Heist: player prefab saved to " + path);
        }
    }
}
