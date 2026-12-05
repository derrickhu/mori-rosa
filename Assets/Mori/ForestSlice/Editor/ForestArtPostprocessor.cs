using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mori.ForestSlice.EditorTools
{
    /// <summary>
    /// ForestArt / Audio 导入设置：
    /// - 平铺图走 Default + Repeat；树木图集走 Default + Clamp 2048
    /// - uikit_* 手绘 UI 套件自动写入精准九宫格 spriteBorder + 100 PPU + ASTC_4x4
    /// - Resources/Audio 音效自动强制 Mono + DecompressOnLoad + Vorbis 轻量压缩
    /// </summary>
    public sealed class ForestArtPostprocessor : AssetPostprocessor
    {
        const string Root = "Assets/Mori/ForestSlice/Resources/ForestArt/";
        const string ModelsRoot = "Assets/Mori/ForestSlice/Resources/Models/";
        const string AudioRoot = "Assets/Mori/ForestSlice/Resources/Audio/";
        const string DefaultAppIconPath = "Assets/Mori/AppIcon/app_icon_hoarder_512.png";

        static readonly Dictionary<string, Vector4> UiKitBorders = new Dictionary<string, Vector4>
        {
            ["uikit_panel_navy"] = new Vector4(36f, 36f, 36f, 36f),
            ["uikit_panel_cream"] = new Vector4(32f, 32f, 32f, 32f),
            ["uikit_panel_sub"] = new Vector4(28f, 28f, 28f, 28f),
            ["uikit_sheet_broken_paper"] = new Vector4(44f, 44f, 44f, 44f),
            ["uikit_pill_dark"] = new Vector4(28f, 22f, 28f, 22f),
            ["uikit_btn_blue"] = new Vector4(44f, 36f, 44f, 34f),
            ["uikit_btn_green"] = new Vector4(44f, 36f, 44f, 34f),
            ["uikit_btn_orange"] = new Vector4(44f, 36f, 44f, 34f),
            ["uikit_btn_red"] = new Vector4(44f, 36f, 44f, 34f),
            ["uikit_btn_grey"] = new Vector4(44f, 36f, 44f, 34f),
            ["uikit_stone_tray"] = new Vector4(30f, 28f, 30f, 28f),
            ["uikit_dock_tile"] = new Vector4(24f, 24f, 24f, 24f),
            ["uikit_tab_active"] = new Vector4(24f, 24f, 24f, 24f),
            ["uikit_tab_idle"] = new Vector4(24f, 24f, 24f, 24f),
        };

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioRoot)) return;
            var ai = (AudioImporter)assetImporter;
            bool isBgm = assetPath.StartsWith(AudioRoot + "Bgm/");
            bool isAmb = assetPath.StartsWith(AudioRoot + "Ambience/");
            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            bool isCrispUi = !isBgm && !isAmb && (fileName.StartsWith("sfx_ui_") || fileName == "sfx_dialog_blip");

            ai.forceToMono = !isBgm;
            ai.loadInBackground = false;
            AudioImporterSampleSettings ss = ai.defaultSampleSettings;
            ss.compressionFormat = AudioCompressionFormat.Vorbis;
            ss.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;

            if (isBgm)
            {
                // 立体声 BGM：CompressedInMemory 防止 WebGL/微信解码占爆内存，32kHz Vorbis 保留温暖吉他与低频声场
                ss.loadType = AudioClipLoadType.CompressedInMemory;
                ss.quality = 0.38f;
                ss.sampleRateOverride = 32000;
            }
            else if (isAmb)
            {
                // 循环环境底噪与皮卡引擎：单声道 + CompressedInMemory 轻量流式解压
                ss.loadType = AudioClipLoadType.CompressedInMemory;
                ss.quality = 0.35f;
                ss.sampleRateOverride = 22050;
            }
            else
            {
                // 短音效常驻内存即点即响；UI 点击保留 44.1kHz 高频瞬态不发闷
                ss.loadType = AudioClipLoadType.DecompressOnLoad;
                ss.quality = isCrispUi ? 0.50f : 0.45f;
                ss.sampleRateOverride = isCrispUi ? 44100u : 22050u;
            }

            ai.defaultSampleSettings = ss;
            ai.SetOverrideSampleSettings("WeixinMiniGame", ss);
            ai.SetOverrideSampleSettings("WebGL", ss);
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            for (int i = 0; i < imported.Length; i++)
            {
                if (imported[i] == DefaultAppIconPath)
                {
                    var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultAppIconPath);
                    if (iconTex != null)
                        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { iconTex });
                    break;
                }
            }
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelsRoot)) return;
            var mi = (ModelImporter)assetImporter;
            mi.isReadable = true; // 供 ForestCityToonTruckRig 运行时烘焙平滑描边法线至 Tangent，防止微信真机报不可读！
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.meshCompression = ModelImporterMeshCompression.Low;
        }

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(ModelsRoot))
            {
                string mKey = Path.GetFileNameWithoutExtension(assetPath);
                var mImp = (TextureImporter)assetImporter;
                mImp.textureType = TextureImporterType.Default;
                mImp.mipmapEnabled = false;
                mImp.filterMode = FilterMode.Bilinear;
                mImp.wrapMode = TextureWrapMode.Clamp;
                mImp.alphaIsTransparency = false;
                mImp.maxTextureSize = 1024;
                ApplyWeixinCompression(mImp, mKey, 1024);
                return;
            }
            if (!assetPath.StartsWith(Root)) return;
            string key = Path.GetFileNameWithoutExtension(assetPath);
            var imp = (TextureImporter)assetImporter;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 2048;
            imp.alphaIsTransparency = true;

            if (key.EndsWith("_tile"))
            {
                imp.textureType = TextureImporterType.Default;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.alphaIsTransparency = false;
                ApplyWeixinCompression(imp, key, 512);
                return;
            }

            if (key == "trees_atlas" || key.Contains("_puppet_atlas") || key.Contains("_turntable") || key.Contains("_8dir_atlas"))
            {
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureType = TextureImporterType.Default;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.alphaIsTransparency = true;
                ApplyWeixinCompression(imp, key, (key == "trees_atlas" || key.Contains("_turntable") || key.Contains("_8dir_atlas")) ? 2048 : 1024);
                return;
            }

            bool isAnimStrip = key.StartsWith("anim_");
            bool isWwUi = key.StartsWith("ww_") || key.StartsWith("uikit_") || key.StartsWith("ui_");
            bool isLargeBg = key == "battle_arena_bg" || key == "city_road_cross_bg" || key == "ww_hero_cabin_bg" || key == "uikit_chalkboard_bg" || key == "city_tactical_map_bg";
            bool useUiMipmaps = key.StartsWith("fullbody_") || key.StartsWith("bust_");
            imp.mipmapEnabled = useUiMipmaps;
            imp.filterMode = useUiMipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
            imp.mipMapBias = useUiMipmaps ? -0.35f : 0f;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.spritePixelsPerUnit = key == "uikit_pill_dark" ? 155f
                : (key == "uikit_panel_sub" ? 220f
                : ((key == "uikit_tab_active" || key == "uikit_tab_idle") ? 155f
                : (key.StartsWith("uikit_btn_") ? 140f : (isWwUi || key == "battle_arena_bg" ? 100f : ForestArt.PPU))));
            imp.maxTextureSize = isLargeBg || isAnimStrip ? 2048 : (key.StartsWith("uikit_") ? 1024 : (isWwUi ? 512 : 2048));
            if (UiKitBorders.TryGetValue(key, out Vector4 sliceBorder))
                imp.spriteBorder = sliceBorder;
            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            st.spriteAlignment = (int)SpriteAlignment.Custom;
            st.spritePivot = PivotFor(key);
            imp.SetTextureSettings(st);
            int weixinMaxSize = (isLargeBg || isAnimStrip)
                ? 2048
                : (key == "uikit_header_bag" || key == "uikit_sheet_broken_paper" ? 1024 : (isWwUi ? 512 : ((key.StartsWith("fullbody_") || key.StartsWith("loading_") || key == "crisis_horde_bg") ? 1024 : 512)));
            if (IsAtlasPackedKey(key))
            {
                // 合批图集内的源贴图保持未压缩，避免 SpriteAtlas 二次有损压图及 100+ 导入警告；压缩由图集本身按 ASTC_4x4/6x6 统一执行
                imp.ClearPlatformTextureSettings("WeixinMiniGame");
                imp.ClearPlatformTextureSettings("WebGL");
            }
            else
            {
                ApplyWeixinCompression(imp, key, weixinMaxSize);
            }
        }

        public static bool IsAtlasPackedKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.EndsWith("_tile") || key.Contains("_atlas") || key.Contains("_turntable") || key.StartsWith("anim_")
                || key.StartsWith("fullbody_") || key.StartsWith("loading_") || key.StartsWith("wx_icon_")
                || key.StartsWith("city_") || key == "uikit_chalkboard_bg" || key == "ww_hero_cabin_bg"
                || key == "battle_arena_bg" || key == "city_road_cross_bg" || key == "crisis_horde_bg")
                return false;

            if (key.StartsWith("uikit_")) return true;
            if (key.StartsWith("ww_") || key.StartsWith("ico_") || key.StartsWith("dock_")
                || key.StartsWith("orb_") || key.StartsWith("rec_") || key == "btn_back_red"
                || key.StartsWith("bust_") || key.StartsWith("mod_") || key.StartsWith("truck_"))
                return true;
            if (key.StartsWith("vfx_") || key.StartsWith("proj_") || key.StartsWith("bp_"))
                return true;

            return key.StartsWith("villager_") || key.StartsWith("camp_") || key.StartsWith("tuft_")
                || key.StartsWith("stump") || key.StartsWith("prop_") || key.StartsWith("tree_")
                || key.StartsWith("barricade") || key == "beast_ranch" || key == "campfire"
                || key.StartsWith("farm_") || key == "fence" || key == "fishing_dock"
                || key.StartsWith("generator_") || key == "heating_tower" || key == "herb_hut"
                || key == "hunter_tower" || key.StartsWith("kitchen") || key.StartsWith("sawmill")
                || key.StartsWith("smithy") || key.StartsWith("tailor") || key.StartsWith("shelter")
                || key.StartsWith("tent") || key == "refugee_cabin" || key == "radio_post"
                || key == "road_gate" || key.StartsWith("well") || key == "logs"
                || key == "loot_pile" || key == "deer" || key == "boar" || key.StartsWith("fx_");
        }

        static void ApplyWeixinCompression(TextureImporter imp, string key, int maxSize)
        {
            // iOS / Android 微信小游戏 WebGL1 原生硬件支持 ASTC（且 DecompressASTC 桌面兜底开启），彻底解决 iOS 不支持 ETC2 花屏报错！
            bool highDetail = key == "battle_arena_bg" || key == "city_road_cross_bg" || key == "city_tactical_map_bg" || key.StartsWith("ww_") || key.StartsWith("uikit_") || key.StartsWith("ui_") || key.StartsWith("city_crate_") || key.StartsWith("city_prop_") || key.Contains("_puppet_atlas") || key.Contains("_8dir_atlas") || key.Contains("_turntable") || key.Contains("_albedo") || key.StartsWith("anim_") || key.StartsWith("fullbody_") || key.StartsWith("bust_") || key.StartsWith("ico_") || key.StartsWith("orb_") || key.StartsWith("mod_") || key.StartsWith("truck_") || key.StartsWith("dock_");
            TextureImporterPlatformSettings ps = imp.GetPlatformTextureSettings("WeixinMiniGame");
            ps.overridden = true;
            ps.maxTextureSize = maxSize;
            ps.format = highDetail ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            ps.compressionQuality = 50;
            ps.crunchedCompression = false;
            ps.textureCompression = TextureImporterCompression.Compressed;
            imp.SetPlatformTextureSettings(ps);
        }

        static Vector2 PivotFor(string key)
        {
            if (key.StartsWith("ww_") || key.StartsWith("uikit_") || key.StartsWith("ui_") || key.StartsWith("ico_") || key.StartsWith("orb_") || key.StartsWith("mod_") || key.StartsWith("truck_") ||
                key.StartsWith("dock_") || key.StartsWith("btn_") ||
                key.StartsWith("rec_") || key.StartsWith("bust_") || key.StartsWith("fullbody_") || key.StartsWith("fx_") ||
                key.StartsWith("proj_") || key.StartsWith("loading_") || key.StartsWith("wx_icon_") ||
                key == "crisis_horde_bg" || key == "battle_arena_bg" || key == "city_road_cross_bg" || key == "cargo_stack_unit" || key == "city_gold_airdrop")
                return new Vector2(0.5f, 0.5f);
            if (key.StartsWith("prop_")) return new Vector2(0.5f, 0.12f);
            if (key.StartsWith("farm_") || key.StartsWith("city_")) return new Vector2(0.5f, 0.5f);
            if (key == "fishing_dock") return new Vector2(0.5f, 0.3f);
            if (key == "road_gate") return new Vector2(0.5f, 0.2f);
            if (key.StartsWith("tuft_")) return new Vector2(0.5f, 0.2f);
            if (key.StartsWith("tree_")) return new Vector2(0.5f, 0.035f);
            if (key == "deer" || key == "boar" || key.StartsWith("zombie_") || key.StartsWith("survivor_") || key.StartsWith("villager_"))
                return new Vector2(0.5f, 0.04f);
            return new Vector2(0.5f, 0.08f);
        }
    }
}
