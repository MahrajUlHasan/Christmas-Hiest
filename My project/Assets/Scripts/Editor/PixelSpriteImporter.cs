using UnityEditor;
using UnityEngine;

namespace Heist.EditorTools
{
    /// Pixel-art import defaults for everything under Assets/Sprites: 16 PPU, point filter, no compression.
    /// Character sheets (Assets/Sprites/Characters/player_*.png) are sliced into a 16x32 grid, pivot at the feet.
    public class PixelSpriteImporter : AssetPostprocessor
    {
        const string Root = "Assets/Sprites/";
        const int PPU = 16;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spritePixelsPerUnit = PPU;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.isReadable = false;

            if (assetPath.Contains("/Characters/") && System.IO.Path.GetFileName(assetPath).StartsWith("player_"))
                ti.spriteImportMode = SpriteImportMode.Multiple; // sliced by CharacterSheetBuilder
            else
            {
                ti.spriteImportMode = SpriteImportMode.Single;
                var s = ti.spritePivot; // tiles/props: pivot bottom-center so tall props (lamp post, tree) sit on their tile
                ti.spritePivot = assetPath.Contains("/Tiles/") ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = ti.spritePivot;
                ti.SetTextureSettings(settings);
            }
        }
    }
}
