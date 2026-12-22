// 美术资源导入规则：Resources/Art 下的 PNG 一律按 Sprite 导入，便于 Resources.Load<Sprite> 直接取用。
using UnityEditor;
using UnityEngine;

namespace CardGame.EditorTools
{
    public class ArtImportPostprocessor : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/Resources/Art/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            string id = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool ui = id.StartsWith("UI_") || id.StartsWith("图标_节点_") || id.StartsWith("图标_属性_")
                || id.StartsWith("卡框_") || id.StartsWith("卡背_") || id == CardGame.Core.ArtIds.BtnSecondary
                || id == CardGame.Core.ArtIds.MapMarkerHere || id == CardGame.Core.ArtIds.PortraitFrame;
            importer.textureCompression = ui ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            switch (id)
            {
                case CardGame.Core.ArtIds.BtnCommon:
                case CardGame.Core.ArtIds.BtnSecondary:
                case CardGame.Core.ArtIds.PanelBody:
                case "UI_弹窗顶部":
                    importer.spriteBorder = new Vector4(14, 12, 14, 12);
                    break;
            }
        }
    }
}
