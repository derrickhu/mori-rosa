using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;

namespace Mori.ForestSlice.EditorTools
{
    /// <summary>
    /// 自动化烘焙《末日囤货狂》TextMeshPro ExtraBold SDF 字体资产与双共享材质（粗墨线描边 + 清爽无描边），
    /// 并强制将 TMP Mobile/Distance Field Shader 加入 GraphicsSettings.m_AlwaysIncludedShaders，防止微信小游戏裁剪。
    /// </summary>
    public static class ForestTmpFontBaker
    {
        const string FontTtfResPath = "Fonts/MoriBold";
        const string OutDir = "Assets/Mori/ForestSlice/Resources/Fonts";
        const string OutAssetPath = OutDir + "/MoriComicSDF.asset";
        const string OutMatOutlinePath = OutDir + "/MoriComicSDF_Outline.mat";
        const string OutMatCleanPath = OutDir + "/MoriComicSDF_Clean.mat";

        [MenuItem("末日囤货狂/1. 烘焙 TMP 漫画 SDF 字体资产 (MoriComicSDF)", priority = 40)]
        public static void BakeFromMenu()
        {
            BakeAll(forceRebuild: true);
        }

        public static void EnsureBaked()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<Material>(OutMatOutlinePath) == null ||
                AssetDatabase.LoadAssetAtPath<Material>(OutMatCleanPath) == null)
            {
                BakeAll(forceRebuild: true);
            }
            else
            {
                VerifyShaderIncluded();
            }
        }

        public static void BakeAll(bool forceRebuild = true)
        {
            EnsureTmpEssentialResources();
            VerifyShaderIncluded();

            Font ttf = Resources.Load<Font>(FontTtfResPath);
            if (ttf == null)
            {
                Debug.LogError("[ForestTmpFontBaker] 找不到源字体 Resources/" + FontTtfResPath);
                return;
            }

            if (forceRebuild)
            {
                if (File.Exists(OutAssetPath)) AssetDatabase.DeleteAsset(OutAssetPath);
                if (File.Exists(OutMatOutlinePath)) AssetDatabase.DeleteAsset(OutMatOutlinePath);
                if (File.Exists(OutMatCleanPath)) AssetDatabase.DeleteAsset(OutMatCleanPath);
            }

            // 清理 Unity FontEngine 缓存的旧 TTF 内存句柄，确保重切 MoriBold.ttf 后立即可加载全部新字形
            FontEngine.UnloadAllFontFaces();

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                ttf,
                samplingPointSize: 64,
                atlasPadding: 10,
                renderMode: GlyphRenderMode.SDFAA,
                atlasWidth: 2048,
                atlasHeight: 2048,
                atlasPopulationMode: AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);

            if (fontAsset == null)
            {
                Debug.LogError("[ForestTmpFontBaker] CreateFontAsset 失败！请检查 MoriBold.ttf 是否开启 Include Font Data。");
                return;
            }

            fontAsset.name = "MoriComicSDF";
            Shader sdfShader = Shader.Find("TextMeshPro/Mobile/Distance Field") ?? Shader.Find("TextMeshPro/Distance Field");
            if (sdfShader == null)
            {
                Debug.LogError("[ForestTmpFontBaker] 找不到 TextMeshPro/Mobile/Distance Field Shader！");
                return;
            }

            // 预烘焙全脚本扫描出的常用汉字、数字与标点，首屏零动态字模卡顿
            string prebakeChars = CollectScriptGlyphs(4096);
            fontAsset.TryAddCharacters(prebakeChars, out _);

            AssetDatabase.CreateAsset(fontAsset, OutAssetPath);

            if (fontAsset.atlasTextures != null)
            {
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                {
                    Texture2D tex = fontAsset.atlasTextures[i];
                    if (tex == null) continue;
                    tex.name = "MoriComicSDF Atlas " + i;
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }

            if (fontAsset.material != null)
            {
                fontAsset.material.name = "MoriComicSDF Material";
                fontAsset.material.shader = sdfShader;
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            // 创建 2 个全局共享材质预设（通过 fontSharedMaterial 复用，100% 保持 UGUI 静态合批！）
            Material matOutline = new Material(sdfShader)
            {
                name = "MoriComicSDF_Outline"
            };
            matOutline.CopyPropertiesFromMaterial(fontAsset.material);
            ConfigureOutlineMaterial(matOutline, withOutline: true);
            AssetDatabase.CreateAsset(matOutline, OutMatOutlinePath);

            Material matClean = new Material(sdfShader)
            {
                name = "MoriComicSDF_Clean"
            };
            matClean.CopyPropertiesFromMaterial(fontAsset.material);
            ConfigureOutlineMaterial(matClean, withOutline: false);
            AssetDatabase.CreateAsset(matClean, OutMatCleanPath);

            AssignAsDefaultTmpFont(fontAsset);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ForestTmpFontBaker] ✔ 成功烘焙 MoriComicSDF.asset（预载字符={prebakeChars.Length}，共享材质=Outline/Clean）");
        }

        static void ConfigureOutlineMaterial(Material mat, bool withOutline)
        {
            if (mat.HasProperty("_TextureWidth")) mat.SetFloat("_TextureWidth", 2048f);
            if (mat.HasProperty("_TextureHeight")) mat.SetFloat("_TextureHeight", 2048f);
            if (mat.HasProperty("_GradientScale")) mat.SetFloat("_GradientScale", 11f);
            if (mat.HasProperty("_Sharpness")) mat.SetFloat("_Sharpness", 0.28f);
            if (mat.HasProperty("_FaceDilate")) mat.SetFloat("_FaceDilate", 0.0f);

            if (withOutline)
            {
                mat.EnableKeyword("OUTLINE_ON");
                mat.EnableKeyword("UNDERLAY_ON");
                // 100% 不透明暖炭黑实心锐利漫画描边 + 零模糊硬切底影（对齐主场景刀切墨线）
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color32(28, 22, 18, 255));
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.19f);
                if (mat.HasProperty("_OutlineSoftness")) mat.SetFloat("_OutlineSoftness", 0.0f);
                if (mat.HasProperty("_UnderlayColor")) mat.SetColor("_UnderlayColor", new Color32(24, 18, 14, 210));
                if (mat.HasProperty("_UnderlayOffsetX")) mat.SetFloat("_UnderlayOffsetX", 0.0f);
                if (mat.HasProperty("_UnderlayOffsetY")) mat.SetFloat("_UnderlayOffsetY", -0.34f);
                if (mat.HasProperty("_UnderlayDilate")) mat.SetFloat("_UnderlayDilate", 0.05f);
                if (mat.HasProperty("_UnderlaySoftness")) mat.SetFloat("_UnderlaySoftness", 0.0f);
            }
            else
            {
                mat.DisableKeyword("OUTLINE_ON");
                mat.DisableKeyword("UNDERLAY_ON");
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0f);
                if (mat.HasProperty("_OutlineSoftness")) mat.SetFloat("_OutlineSoftness", 0f);
            }
        }

        static void EnsureTmpEssentialResources()
        {
            if (TMP_Settings.instance != null) return;
            string[] candidates =
            {
                "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage",
                Path.GetFullPath("Library/PackageCache/com.unity.textmeshpro@3.0.9/Package Resources/TMP Essential Resources.unitypackage"),
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    AssetDatabase.ImportPackage(candidates[i], interactive: false);
                    Debug.Log("[ForestTmpFontBaker] 自动导入 TMP Essential Resources: " + candidates[i]);
                    break;
                }
            }
        }

        static void AssignAsDefaultTmpFont(TMP_FontAsset fontAsset)
        {
            TMP_Settings settings = TMP_Settings.instance;
            if (settings == null) return;
            var so = new SerializedObject(settings);
            SerializedProperty prop = so.FindProperty("m_defaultFontAsset");
            if (prop != null)
            {
                prop.objectReferenceValue = fontAsset;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
            }
        }

        public static void VerifyShaderIncluded()
        {
            Shader sdfMobile = Shader.Find("TextMeshPro/Mobile/Distance Field");
            Shader sdfFull = Shader.Find("TextMeshPro/Distance Field");
            if (sdfMobile == null && sdfFull == null) return;

            Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAssets == null || graphicsAssets.Length == 0) return;
            var so = new SerializedObject(graphicsAssets[0]);
            SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null || !list.isArray) return;

            bool changed = false;
            changed |= EnsureShaderInArray(list, sdfMobile);
            changed |= EnsureShaderInArray(list, sdfFull);
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                Debug.Log("[ForestTmpFontBaker] 已将 TextMeshPro Distance Field Shader 注册至 AlwaysIncludedShaders");
            }
        }

        static bool EnsureShaderInArray(SerializedProperty arrayProp, Shader shader)
        {
            if (shader == null) return false;
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                if (arrayProp.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    return false;
            }
            int idx = arrayProp.arraySize;
            arrayProp.InsertArrayElementAtIndex(idx);
            arrayProp.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
            return true;
        }

        static string CollectScriptGlyphs(int maxCount)
        {
            var set = new HashSet<char>();
            string ascii = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·×÷★☆✓✔✘×◀▶▲▼←→↑↓…—（）【】《》「」、，。！？：；";
            for (int i = 0; i < ascii.Length; i++) set.Add(ascii[i]);

            string[] scanDirs =
            {
                Path.GetFullPath("Assets/Mori"),
                Path.GetFullPath("Packages/com.gp.publish-sdk/Runtime"),
            };
            for (int d = 0; d < scanDirs.Length; d++)
            {
                string scriptsDir = scanDirs[d];
                if (!Directory.Exists(scriptsDir)) continue;
                foreach (string file in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories))
                {
                    string content = File.ReadAllText(file, Encoding.UTF8);
                    for (int i = 0; i < content.Length; i++)
                    {
                        char ch = content[i];
                        if (ch >= 0x4E00 && ch <= 0x9FFF)
                        {
                            set.Add(ch);
                            if (set.Count >= maxCount) break;
                        }
                    }
                    if (set.Count >= maxCount) break;
                }
                if (set.Count >= maxCount) break;
            }

            var sb = new StringBuilder(set.Count);
            foreach (char ch in set) sb.Append(ch);
            return sb.ToString();
        }
    }
}
