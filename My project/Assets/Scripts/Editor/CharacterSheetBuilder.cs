using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Heist.EditorTools
{
    /// Slices Assets/Sprites/Characters/player_tN.png by the grid in player_sheet.json and builds a CharacterSheet asset per team.
    public static class CharacterSheetBuilder
    {
        const string Dir = "Assets/Sprites/Characters";
        const string OutDir = "Assets/Sprites/Characters/Sheets";

        [System.Serializable] class ClipDef { public string name; public int row; public int frames; public float fps; public bool loop; }
        [System.Serializable] class Manifest { public int frameWidth; public int frameHeight; public int columns; public float pivotX; public float pivotY; public ClipDef[] clips; }

        [MenuItem("Heist/Build Character Sheets")]
        public static void Build()
        {
            var json = File.ReadAllText(Path.Combine(Dir, "player_sheet.json"));
            var m = JsonUtility.FromJson<Manifest>(json);
            Directory.CreateDirectory(OutDir);

            foreach (var png in Directory.GetFiles(Dir, "player_t*.png"))
            {
                var path = png.Replace('\\', '/');
                var teamId = Path.GetFileNameWithoutExtension(path).Substring("player_".Length);
                Slice(path, m);
                var sprites = new Dictionary<string, Sprite>();
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path)) if (o is Sprite s) sprites[s.name] = s;

                var sheetPath = $"{OutDir}/{teamId}.asset";
                var sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>(sheetPath);
                if (sheet == null) { sheet = ScriptableObject.CreateInstance<CharacterSheet>(); AssetDatabase.CreateAsset(sheet, sheetPath); }
                sheet.teamId = teamId;
                var clips = new List<CharacterSheet.Clip>();
                foreach (var d in m.clips)
                {
                    var frames = new Sprite[d.frames];
                    for (int f = 0; f < d.frames; f++) frames[f] = sprites[$"{d.name}_{f}"];
                    clips.Add(new CharacterSheet.Clip { name = d.name, frames = frames, fps = d.fps, loop = d.loop });
                }
                sheet.clips = clips.ToArray();
                EditorUtility.SetDirty(sheet);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Heist: character sheets built.");
        }

        static void Slice(string path, Manifest m)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = 16;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            int texH = tex != null ? tex.height : m.frameHeight * m.clips.Length;
            var pivot = new Vector2(m.pivotX, m.pivotY);

            var factory = new UnityEditor.U2D.Sprites.SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(ti);
            provider.InitSpriteEditorDataProvider();
            var rects = new List<SpriteRect>();
            foreach (var d in m.clips)
            {
                for (int f = 0; f < d.frames; f++)
                {
                    // texture rows count from the bottom; sheet rows count from the top
                    float y = texH - (d.row + 1) * m.frameHeight;
                    rects.Add(new SpriteRect
                    {
                        name = $"{d.name}_{f}",
                        rect = new Rect(f * m.frameWidth, y, m.frameWidth, m.frameHeight),
                        alignment = SpriteAlignment.Custom,
                        pivot = pivot,
                        spriteID = GUID.Generate(),
                    });
                }
            }
            provider.SetSpriteRects(rects.ToArray());
            provider.Apply();
            ti.SaveAndReimport();
        }

    }
}
