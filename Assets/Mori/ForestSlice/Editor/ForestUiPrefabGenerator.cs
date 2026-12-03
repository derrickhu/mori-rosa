using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mori.ForestSlice.Editor
{
    /// <summary>
    /// 一键导出 5 大核心界面标准 UI Prefab 到 Assets/Mori/ForestSlice/Resources/UiPrefabs/，
    /// 供策划与美术直接在 Prefab / Scene 视图中可视化检视与微调布局。
    /// </summary>
    public static class ForestUiPrefabGenerator
    {
        const string PrefabDir = "Assets/Mori/ForestSlice/Resources/UiPrefabs";

        static readonly (string childName, string prefabName)[] Targets =
        {
            ("MainCampHud", "MainCampHud.prefab"),
            ("QuickListModal", "QuickBuildDrawer.prefab"),
            ("HeroCabinDetailModal", "HeroDetailModal.prefab"),
            ("TacticalFormationModal", "ChalkboardFormation.prefab"),
            ("BagInventoryFullModal", "BagInventoryModal.prefab"),
        };

        [MenuItem("Mori/UI/Generate 5 Core UI Prefabs")]
        public static void GenerateCorePrefabsMenu()
        {
            string report = GenerateCorePrefabs();
            Debug.Log("[ForestUiPrefabGenerator] " + report);
        }

        public static string GenerateCorePrefabs()
        {
            if (!Directory.Exists(PrefabDir))
                Directory.CreateDirectory(PrefabDir);

            GameObject tempRoot = null;
            GameObject tempCamGo = null;
            var saved = new List<string>();
            bool prevEs = EventSystemExisted();

            try
            {
                Camera cam = Camera.main;
                if (cam == null)
                {
                    tempCamGo = new GameObject("TempPrefabCam", typeof(Camera));
                    cam = tempCamGo.GetComponent<Camera>();
                }

                tempRoot = new GameObject("TempHudPrefabBuilder");
                var hud = tempRoot.AddComponent<ForestSurvivalHud>();
                var sim = new ForestSurvivalSim();
                hud.Init(cam, sim, null);

                Canvas canvas = tempRoot.GetComponentInChildren<Canvas>(true);
                if (canvas == null)
                    return "FAIL: SurvivalComicCanvas not found";

                Transform canvasTf = canvas.transform;
                foreach (var (childName, prefabName) in Targets)
                {
                    Transform target = canvasTf.Find(childName);
                    if (target == null)
                    {
                        Debug.LogWarning($"[ForestUiPrefabGenerator] Missing child: {childName}");
                        continue;
                    }

                    // 暂时启用以便在 Prefab 视图中打开即见真实排布（主 HUD 本身默认启用）
                    bool prevActive = target.gameObject.activeSelf;
                    target.gameObject.SetActive(true);
                    string outPath = $"{PrefabDir}/{prefabName}";
                    PrefabUtility.SaveAsPrefabAsset(target.gameObject, outPath);
                    target.gameObject.SetActive(prevActive);
                    saved.Add(prefabName);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                if (tempRoot != null) Object.DestroyImmediate(tempRoot);
                if (tempCamGo != null) Object.DestroyImmediate(tempCamGo);
                if (!prevEs)
                {
                    var es = GameObject.Find("EventSystem");
                    if (es != null && es.scene.IsValid())
                        Object.DestroyImmediate(es);
                }
            }

            return $"PREFABS_SAVED ({saved.Count}/5): " + string.Join(", ", saved);
        }

        static bool EventSystemExisted() => UnityEngine.EventSystems.EventSystem.current != null;
    }
}
