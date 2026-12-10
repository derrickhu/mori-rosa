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
        const string AtlasSourcesRoot = "Assets/Mori/ForestSlice/AtlasSources/";
        const string ModelsRoot = "Assets/Mori/ForestSlice/Resources/Models/";
        const string AudioRoot = "Assets/Mori/ForestSlice/Resources/Audio/";
        const string DefaultAppIconPath = "Assets/Mori/AppIcon/app_icon_hoarder_512.png";

        static readonly Dictionary<string, Vector4> UiKitBorders = new Dictionary<string, Vector4>
        {
            // 方案 E · 2× Retina 原生高精度九宫格 (PPU=200 -> 1 贴图像素 ≈ 1 真机 Retina 物理像素，杜绝糊边)
            ["uikit_panel_navy"] = new Vector4(48f, 48f, 48f, 48f),
            ["uikit_panel_airy"] = new Vector4(48f, 48f, 48f, 48f),
            ["uikit_panel_cream"] = new Vector4(44f, 44f, 44f, 44f),
            ["uikit_panel_sub"] = new Vector4(44f, 44f, 44f, 44f),
            ["uikit_sheet_broken_paper"] = new Vector4(88f, 88f, 88f, 88f),
            ["uikit_pill_dark"] = new Vector4(48f, 36f, 48f, 36f),
            ["uikit_btn_blue"] = new Vector4(56f, 44f, 56f, 44f),
            ["uikit_btn_green"] = new Vector4(56f, 44f, 56f, 44f),
            ["uikit_btn_orange"] = new Vector4(56f, 44f, 56f, 44f),
            ["uikit_btn_red"] = new Vector4(56f, 44f, 56f, 44f),
            ["uikit_btn_grey"] = new Vector4(56f, 44f, 56f, 44f),
            ["uikit_stone_tray"] = new Vector4(56f, 52f, 56f, 52f),
            ["uikit_dock_tile"] = new Vector4(48f, 48f, 48f, 48f),
            ["uikit_tab_active"] = new Vector4(48f, 48f, 48f, 48f),
            ["uikit_tab_idle"] = new Vector4(48f, 48f, 48f, 48f),
            ["uikit_selection_brackets"] = new Vector4(88f, 88f, 88f, 88f),
            ["uikit_hud_xp_fill"] = new Vector4(20f, 12f, 20f, 12f),
        };

        static bool IsRetina2xUiKit(string key)
        {
            return UiKitBorders.ContainsKey(key) && key != "uikit_hud_xp_fill"
                || key.StartsWith("uikit_clipped_card_")
                || key == "uikit_btn_close_x";
        }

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
                int modelMaxSz = mKey.StartsWith("truck_") ? 1024 : 512;
                var mImp = (TextureImporter)assetImporter;
                mImp.textureType = TextureImporterType.Default;
                mImp.mipmapEnabled = false;
                mImp.filterMode = FilterMode.Bilinear;
                mImp.wrapMode = TextureWrapMode.Clamp;
                mImp.alphaSource = TextureImporterAlphaSource.FromInput;
                mImp.alphaIsTransparency = false;
                mImp.maxTextureSize = modelMaxSz;
                ApplyWeixinCompression(mImp, mKey, modelMaxSz);
                return;
            }
            if (!assetPath.StartsWith(Root) && !assetPath.StartsWith(AtlasSourcesRoot)) return;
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
                ApplyWeixinCompression(imp, key, (key == "city_asphalt_tile" || key == "city_concrete_tile") ? 1024 : 512);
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
            bool isLargeBg = key.StartsWith("battle_arena_bg") || key == "farm_garden_stage_bg" || key == "city_road_cross_bg" || key == "ww_hero_cabin_bg" || key == "uikit_chalkboard_bg" || key == "city_tactical_map_bg" || key == "uikit_hud_bottom_dock" || key == "uikit_top_cap_aqua" || key == "uikit_header_bag";
            bool useUiMipmaps = key.StartsWith("fullbody_") || key.StartsWith("bust_");
            imp.mipmapEnabled = useUiMipmaps;
            imp.filterMode = useUiMipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
            imp.mipMapBias = useUiMipmaps ? -0.35f : 0f;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.spritePixelsPerUnit = IsRetina2xUiKit(key) ? 200f
                : (isWwUi || key.StartsWith("battle_arena_bg") ? 100f : ForestArt.PPU);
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
            if (key.EndsWith("_tile") || key.EndsWith("_albedo") || key.Contains("_atlas") || key.Contains("_turntable") || key.StartsWith("anim_")
                || key.StartsWith("fullbody_") || key.StartsWith("loading_") || key.StartsWith("wx_icon_")
                || key.StartsWith("city_") || key.StartsWith("bp_") || key == "uikit_chalkboard_bg" || key == "ww_hero_cabin_bg" || key == "uikit_hud_bottom_dock"
                || key == "uikit_top_cap_aqua" || key == "uikit_header_bag"
                || key.StartsWith("battle_arena_bg") || key == "farm_garden_stage_bg" || key == "city_road_cross_bg" || key == "crisis_horde_bg")
                return false;

            if (key.StartsWith("uikit_")) return true;
            if (key.StartsWith("ww_") || key.StartsWith("ico_") || key.StartsWith("dock_")
                || key.StartsWith("orb_") || key.StartsWith("rec_") || key == "btn_back_red"
                || key.StartsWith("bust_") || key.StartsWith("mod_") || key.StartsWith("truck_")
                || key.StartsWith("fish_") || key.StartsWith("flora_")
                || key.StartsWith("farm_plot_") || key.StartsWith("farm_crop_")
                || key.StartsWith("farm_grow_") || key.StartsWith("farm_sprouts_"))
                return true;
            if (key.StartsWith("vfx_") || key.StartsWith("proj_"))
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
                || key == "loot_pile" || key == "deer" || key == "boar" || key.StartsWith("fx_")
                || key.StartsWith("river_");
        }

        static void ApplyWeixinCompression(TextureImporter imp, string key, int maxSize)
        {
            // iOS / Android 微信小游戏 WebGL1 原生硬件支持 ASTC（且 DecompressASTC 桌面兜底开启），彻底解决 iOS 不支持 ETC2 花屏报错！
            bool highDetail = key == "ground_tile" || key == "water_tile" || key == "city_asphalt_tile" || key == "city_concrete_tile" || key == "trees_atlas" || key == "farm_garden_stage_bg" || key.StartsWith("camp_plaza") || key.StartsWith("camp_plank") || key.StartsWith("battle_arena_bg") || key == "city_road_cross_bg" || key == "city_tactical_map_bg" || key.StartsWith("ww_") || key.StartsWith("uikit_") || key.StartsWith("ui_") || key.StartsWith("city_crate_") || key.StartsWith("city_prop_") || key.StartsWith("city_decal_") || key.StartsWith("city_poi_") || key.StartsWith("city_hw_") || key.Contains("_puppet_atlas") || key.Contains("_8dir_atlas") || key.Contains("_turntable") || key.Contains("_albedo") || key.StartsWith("anim_") || key.StartsWith("fullbody_") || key.StartsWith("bust_") || key.StartsWith("ico_") || key.StartsWith("orb_") || key.StartsWith("mod_") || key.StartsWith("truck_") || key.StartsWith("dock_");
            TextureImporterPlatformSettings ps = imp.GetPlatformTextureSettings("WeixinMiniGame");
            ps.overridden = true;
            ps.maxTextureSize = maxSize;
            ps.format = highDetail ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            ps.compressionQuality = highDetail ? 100 : 80;
            ps.crunchedCompression = false;
            ps.textureCompression = TextureImporterCompression.Compressed;
            imp.SetPlatformTextureSettings(ps);
        }

        static Vector2 PivotFor(string key)
        {
            if (key.StartsWith("ww_") || key.StartsWith("uikit_") || key.StartsWith("ui_") || key.StartsWith("ico_") || key.StartsWith("orb_") || key.StartsWith("mod_") || key.StartsWith("truck_") || key.StartsWith("fish_") || key.StartsWith("flora_") ||
                key.StartsWith("dock_") || key.StartsWith("btn_") ||
                key.StartsWith("rec_") || key.StartsWith("bust_") || key.StartsWith("fullbody_") || key.StartsWith("fx_") ||
                key.StartsWith("proj_") || key.StartsWith("loading_") || key.StartsWith("wx_icon_") ||
                key == "crisis_horde_bg" || key.StartsWith("battle_arena_bg") || key == "farm_garden_stage_bg" || key == "city_road_cross_bg" || key == "cargo_stack_unit" || key == "city_gold_airdrop")
                return new Vector2(0.5f, 0.5f);
            if (key.StartsWith("prop_")) return new Vector2(0.5f, 0.12f);
            if (key.StartsWith("city_hw_")) return new Vector2(0.5f, 0.04f);
            if (key.StartsWith("farm_") || key.StartsWith("city_") || key.StartsWith("camp_plaza") || key.StartsWith("camp_plank")) return new Vector2(0.5f, 0.5f);
            if (key == "fishing_dock") return new Vector2(0.5f, 0.3f);
            if (key == "river_fish_shadow") return new Vector2(0.5f, 0.5f);
            if (key.StartsWith("river_")) return new Vector2(0.5f, 0.22f);
            if (key == "road_gate") return new Vector2(0.5f, 0.2f);
            if (key.StartsWith("tuft_")) return new Vector2(0.5f, 0.2f);
            if (key.StartsWith("tree_")) return new Vector2(0.5f, 0.035f);
            if (key == "deer" || key == "boar" || key.StartsWith("zombie_") || key.StartsWith("survivor_") || key.StartsWith("villager_"))
                return new Vector2(0.5f, 0.04f);
            return new Vector2(0.5f, 0.08f);
        }
    }
}
