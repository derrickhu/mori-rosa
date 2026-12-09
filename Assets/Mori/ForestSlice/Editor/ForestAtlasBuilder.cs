using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Mori.ForestSlice.Editor
{
    /// <summary>
    /// 商业级 SpriteAtlas 自动生成与合批管家：
    /// 维护 4 张微信小游戏专用合批图集 (Atlas_UiKit / Atlas_UiIcons / Atlas_CampWorld / Atlas_CombatVfx)，
    /// 打包前由 WeChatMiniGameBuilder 自动重建并压缩，将 UI 与营地 DrawCall 降低 >70%。
    /// </summary>
    public static class ForestAtlasBuilder
    {
        const string AtlasDir = "Assets/Mori/ForestSlice/Atlases";
        const string ArtDir = "Assets/Mori/ForestSlice/Resources/ForestArt";

        [MenuItem("Mori/Build/Rebuild 4 SpriteAtlases")]
        public static void RebuildAllMenu()
        {
            string report = RebuildAll();
            Debug.Log("[ForestAtlasBuilder] " + report);
        }

        public static string RebuildAll()
        {
            if (EditorSettings.spritePackerMode != SpritePackerMode.AlwaysOnAtlas)
                EditorSettings.spritePackerMode = SpritePackerMode.AlwaysOnAtlas;

            if (!Directory.Exists(AtlasDir))
                Directory.CreateDirectory(AtlasDir);

            string[] allFiles = Directory.Exists(ArtDir)
                ? Directory.GetFiles(ArtDir, "*.png", SearchOption.TopDirectoryOnly)
                : new string[0];

            var uiKit = new List<Object>();
            var uiIcons = new List<Object>();
            var campWorld = new List<Object>();
            var combatVfx = new List<Object>();

            foreach (string fullPath in allFiles)
            {
                string key = Path.GetFileNameWithoutExtension(fullPath);
                if (!Mori.ForestSlice.EditorTools.ForestArtPostprocessor.IsAtlasPackedKey(key))
                    continue;

                string fileName = Path.GetFileName(fullPath).ToLowerInvariant();
                string assetPath = fullPath.Replace("\\", "/");
                if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
                {
                    var wxPs = ti.GetPlatformTextureSettings("WeixinMiniGame");
                    if (wxPs.overridden || ti.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        ti.textureCompression = TextureImporterCompression.Uncompressed;
                        ti.ClearPlatformTextureSettings("WeixinMiniGame");
                        ti.ClearPlatformTextureSettings("WebGL");
                        ti.SaveAndReimport();
                    }
                }
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp == null) continue;

                if (fileName.StartsWith("uikit_"))
                    uiKit.Add(sp);
                else if (fileName.StartsWith("ww_") || fileName.StartsWith("ico_")
                         || fileName.StartsWith("dock_") || fileName.StartsWith("orb_")
                         || fileName.StartsWith("rec_") || fileName == "btn_back_red.png"
                         || fileName.StartsWith("bust_") || fileName.StartsWith("mod_")
                         || fileName.StartsWith("truck_"))
                    uiIcons.Add(sp);
                else if (fileName.StartsWith("vfx_") || fileName.StartsWith("proj_") || fileName.StartsWith("bp_"))
                    combatVfx.Add(sp);
                else
                    campWorld.Add(sp);
            }

            CreateOrUpdateAtlas("Atlas_UiKit", uiKit, padding: 4, highQualityUi: true);
            CreateOrUpdateAtlas("Atlas_UiIcons", uiIcons, padding: 4, highQualityUi: true);
            CreateOrUpdateAtlas("Atlas_CampWorld", campWorld, padding: 4, highQualityUi: true);
            CreateOrUpdateAtlas("Atlas_CombatVfx", combatVfx, padding: 4, highQualityUi: false);

            AssetDatabase.SaveAssets();
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
            AssetDatabase.Refresh();

            return $"ATLASES_PACKED: UiKit={uiKit.Count}, UiIcons={uiIcons.Count}, CampWorld={campWorld.Count}, CombatVfx={combatVfx.Count}";
        }

        static void CreateOrUpdateAtlas(string atlasName, List<Object> packables, int padding, bool highQualityUi)
        {
            string atlasPath = $"{AtlasDir}/{atlasName}.spriteatlas";
            SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            if (atlas == null)
            {
                atlas = new SpriteAtlas();
                AssetDatabase.CreateAsset(atlas, atlasPath);
            }

            Object[] existing = atlas.GetPackables();
            if (existing != null && existing.Length > 0)
                atlas.Remove(existing);

            if (packables.Count > 0)
                atlas.Add(packables.ToArray());

            atlas.SetIncludeInBuild(true);

            var packSet = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                enableRotation = false,
                enableTightPacking = false,
                padding = padding,
            };
            atlas.SetPackingSettings(packSet);

            var texSet = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear,
            };
            atlas.SetTextureSettings(texSet);

            ApplyPlatformSettings(atlas, "WebGL", highQualityUi);
            ApplyPlatformSettings(atlas, "WeixinMiniGame", highQualityUi);

            EditorUtility.SetDirty(atlas);
        }

        static void ApplyPlatformSettings(SpriteAtlas atlas, string platformName, bool highQualityUi)
        {
            var plat = atlas.GetPlatformSettings(platformName);
            plat.name = platformName;
            plat.overridden = true;
            plat.maxTextureSize = 2048;
            plat.compressionQuality = highQualityUi ? 100 : 80;
            plat.format = highQualityUi ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            atlas.SetPlatformSettings(plat);
        }
    }
}
