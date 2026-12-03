using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Mori.ForestSlice.Editor
{
    /// <summary>
    /// Unity MCP 双分辨率实机 QA 辅助工具：
    /// 负责在 Editor GameView 上切换 720x1280 (16:9) / 1170x2532 (全面屏)，驱动 10 大核心玩法状态并输出 Render Stats。
    /// </summary>
    public static class ForestDualResQaHelper
    {
        public static string SetGameViewResolution(int w, int h)
        {
            Assembly editorAsm = typeof(UnityEditor.Editor).Assembly;
            Type gameViewType = editorAsm.GetType("UnityEditor.GameView");
            Type gvSizesType = editorAsm.GetType("UnityEditor.GameViewSizes");
            Type gvSizeType = editorAsm.GetType("UnityEditor.GameViewSize");
            Type gvSizeTypeEnum = editorAsm.GetType("UnityEditor.GameViewSizeType");
            if (gameViewType == null || gvSizesType == null || gvSizeType == null)
                return "FAIL: GameView reflection types unavailable";

            object sizesInst = gvSizesType.GetProperty("instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetValue(null);
            if (sizesInst == null) return "FAIL: GameViewSizes.instance null";

            object curGroup = gvSizesType.GetProperty("currentGroup", BindingFlags.Public | BindingFlags.Instance)?.GetValue(sizesInst);
            if (curGroup == null) return "FAIL: currentGroup null";

            Type groupType = curGroup.GetType();
            MethodInfo getBuiltin = groupType.GetMethod("GetBuiltinCount");
            MethodInfo getCustom = groupType.GetMethod("GetCustomCount");
            MethodInfo getSize = groupType.GetMethod("GetGameViewSize");
            int total = (int)getBuiltin.Invoke(curGroup, null) + (int)getCustom.Invoke(curGroup, null);

            int targetIdx = -1;
            PropertyInfo pw = gvSizeType.GetProperty("width");
            PropertyInfo ph = gvSizeType.GetProperty("height");
            for (int i = 0; i < total; i++)
            {
                object sz = getSize.Invoke(curGroup, new object[] { i });
                if ((int)pw.GetValue(sz) == w && (int)ph.GetValue(sz) == h)
                {
                    targetIdx = i;
                    break;
                }
            }

            if (targetIdx < 0)
            {
                object fixedResEnum = Enum.Parse(gvSizeTypeEnum, "FixedResolution");
                object newSz = Activator.CreateInstance(gvSizeType, fixedResEnum, w, h, $"QA_{w}x{h}");
                MethodInfo addCustom = groupType.GetMethod("AddCustomSize");
                addCustom.Invoke(curGroup, new object[] { newSz });
                targetIdx = total;
            }

            EditorWindow gv = EditorWindow.GetWindow(gameViewType);
            PropertyInfo selIdxProp = gameViewType.GetProperty("selectedSizeIndex", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            selIdxProp?.SetValue(gv, targetIdx);
            gv.Repaint();
            return $"GAMEVIEW_SET {w}x{h} (idx={targetIdx})";
        }

        public static string TriggerQaState(string state)
        {
            var boot = UnityEngine.Object.FindObjectOfType<ForestSliceBoot>();
            if (boot == null) return "FAIL: ForestSliceBoot not found in scene (Play Mode?)";

            // 立即跳过启动 Loading 遮罩与开场对话，露出真实游戏画面
            var hudType = typeof(ForestSurvivalHud);
            const BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Instance;
            hudType.GetField("_bootLoadingActive", BF)?.SetValue(boot.Hud, false);
            var loadingGo = hudType.GetField("_loadingOverlay", BF)?.GetValue(boot.Hud) as GameObject;
            if (loadingGo != null) loadingGo.SetActive(false);
            var dlgGo = hudType.GetField("_comicDialogOverlay", BF)?.GetValue(boot.Hud) as GameObject;
            if (dlgGo != null) dlgGo.SetActive(false);

            if (state != "city_drive" && boot.Hud.CityArena != null && boot.Hud.CityArena.IsRunning)
            {
                var cdHud = hudType.GetField("_cityDriveHud", BF)?.GetValue(boot.Hud) as GameObject;
                if (cdHud != null) cdHud.SetActive(false);
                var ocModal = hudType.GetField("_cityOverclockModal", BF)?.GetValue(boot.Hud) as GameObject;
                if (ocModal != null) ocModal.SetActive(false);
                var settleModal = hudType.GetField("_lootSettleModal", BF)?.GetValue(boot.Hud) as GameObject;
                if (settleModal != null) settleModal.SetActive(false);
                hudType.GetMethod("ClearCityHudOverlays", BF)?.Invoke(boot.Hud, null);
                boot.Hud.CityArena.FinishAndReturnCamp();
                var mainHud = hudType.GetField("_mainHudLayer", BF)?.GetValue(boot.Hud) as GameObject;
                if (mainHud != null) mainHud.SetActive(true);
                var trackLayer = hudType.GetField("_worldTrackLayer", BF)?.GetValue(boot.Hud) as GameObject;
                if (trackLayer != null) trackLayer.SetActive(true);
            }
            if (state != "main_camp")
            {
                boot.Sim.GmSetPlayerLevel(8, boot.View.Map);
                ClearTransientToasts(boot.Hud);
            }
            boot.Hud.CloseAllModals();
            if (dlgGo != null) dlgGo.SetActive(false);

            switch (state)
            {
                case "main_camp":
                    boot.World.Tick(0.05f);
                    boot.View.Tick(0.05f);
                    boot.Hud.Tick(0.05f);
                    break;

                case "quick_build":
                    boot.Hud.OpenQuickBuildList(showWarehouse: false);
                    break;

                case "hero_detail":
                    boot.Sim.Add(SurvRes.HeroExp, 2000);
                    boot.Hud.OpenHeroDetailModal(0, 0);
                    var upMethod = hudType.GetMethod("OnDetailLevelUpClicked", BF);
                    upMethod?.Invoke(boot.Hud, null);
                    ClearTransientToasts(boot.Hud);
                    break;

                case "chalkboard_formation":
                    boot.Sim.GmUnlockAllHeroesAndFormations();
                    if (boot.Sim.GetDeployedHeroCount() < 5)
                        boot.Sim.AutoDeployRecommendedFormation();
                    boot.Hud.OpenTacticalFormationModal();
                    break;

                case "bag_inventory":
                    boot.Sim.Add(SurvRes.Plank, 24);
                    boot.Sim.Add(SurvRes.MetalPipe, 12);
                    boot.Sim.Add(SurvRes.HerbPoultice, 6);
                    boot.Sim.Add(SurvRes.PlateArmor, 3);
                    boot.Hud.OpenBagInventoryModal(0);
                    break;

                case "garage_ache_v2":
                    // 回归校验主角阿澈 V2 四槽混搭换装不破损
                    boot.Sim.SetLeaderSlotTier(PuppetEquipSlot.Headgear, OutfitTier.Armored);
                    boot.Sim.SetLeaderSlotTier(PuppetEquipSlot.BodyArmor, OutfitTier.Reinforced);
                    boot.Sim.SetLeaderSlotTier(PuppetEquipSlot.LegsBoots, OutfitTier.Refugee);
                    boot.Sim.SetLeaderSlotTier(PuppetEquipSlot.WeaponTool, OutfitTier.Armored);
                    boot.Hud.OpenWarGarageModal(1);
                    break;

                case "camp_chop":
                    boot.World.ChopQueue.Add(new ForestSurvivalWorld.ChopTask { isPile = false, chunkX = 6, chunkY = 3, gx = 19.5f, gy = 10.5f });
                    for (int i = 0; i < 6; i++)
                    {
                        boot.Sim.Tick(0.08f);
                        boot.World.Tick(0.08f);
                        boot.View.Tick(0.08f);
                        boot.Hud.Tick(0.08f);
                    }
                    boot.View.SpawnTapRipple(ForestSliceView.Iso(16.5f, 17.5f));
                    boot.View.PlayTreeHitWobble(19.5f, 10.5f);
                    break;

                case "tactical_combat":
                    boot.Sim.GmUnlockAllHeroesAndFormations();
                    boot.Sim.AutoDeployRecommendedFormation();
                    boot.Sim.GmSetBattleStage(3);
                    boot.Hud.StartWaveDefenseBattle();
                    for (int i = 0; i < 38; i++)
                    {
                        boot.Sim.Tick(0.06f);
                        boot.World.Tick(0.06f);
                        boot.View.Tick(0.06f);
                        boot.Hud.Tick(0.06f);
                    }
                    break;

                case "city_drive":
                    hudType.GetMethod("ExitArenaAndCloseResult", BF)?.Invoke(boot.Hud, null);
                    var sh = boot.Sim.Find("shelter");
                    if (sh != null) { sh.state = NodeState.Active; sh.level = Mathf.Max(1, sh.level); }
                    var tr = boot.Sim.Find("relic_truck");
                    if (tr != null) { tr.state = NodeState.Active; tr.level = Mathf.Max(1, tr.level); }
                    var rg = boot.Sim.Find("relic_road_gate");
                    if (rg != null) { rg.state = NodeState.Active; rg.level = Mathf.Max(1, rg.level); }
                    boot.Sim.Add(SurvRes.Ration, 10);
                    boot.Hud.LaunchCityRunForSite(0);
                    for (int i = 0; i < 12; i++)
                    {
                        boot.Hud.CityArena?.SetJoystickInput(new Vector2(0.8f, 0.35f));
                        boot.Sim.Tick(0.05f);
                        boot.World.Tick(0.05f);
                        boot.Hud.Tick(0.05f);
                    }
                    break;

                case "resident_demand":
                    boot.Hud.OpenResidentDemandDrawer();
                    break;

                case "hero_roster":
                    boot.Hud.OpenHeroModal(1);
                    break;

                case "radio_gacha":
                    boot.Sim.Add(SurvRes.RecruitTicket, 5);
                    boot.Hud.OpenRadioRecruitModal();
                    break;

                case "workshop_queue":
                {
                    var saw = boot.Sim.Find("sawmill") ?? boot.Sim.Nodes.Find(n => n.kind == NodeKind.Sawmill);
                    if (saw != null)
                    {
                        saw.state = NodeState.Active;
                        saw.level = Mathf.Max(1, saw.level);
                        boot.Sim.Add(SurvRes.Wood, 20);
                        var recs = boot.Sim.GetWorkshopRecipes(saw);
                        if (recs != null && recs.Length > 0)
                        {
                            boot.Sim.TryEnqueueRecipe(saw, recs[0], out _);
                            boot.Sim.TryEnqueueRecipe(saw, recs[0], out _);
                        }
                        if (saw.queue.Count > 0) saw.queue[0].timer = saw.queue[0].duration * 0.45f;
                        boot.Hud.OpenWorkshopDrawer(saw, 0);
                    }
                    else
                    {
                        UnityEngine.Debug.LogWarning("[QA] Sawmill node not found!");
                    }
                    break;
                }

                case "farm_drawer":
                {
                    var fm = boot.Sim.Find("farm_a");
                    if (fm != null)
                    {
                        fm.state = NodeState.Active;
                        fm.level = Mathf.Max(1, fm.level);
                        boot.Sim.Add(SurvRes.SeedVeggie, 10);
                        boot.Sim.TryPlantFarmPlot(0, CropSeedKind.Veggie, true, out _);
                        if (boot.Sim.FarmPlots.Count > 0) boot.Sim.FarmPlots[0].timer = boot.Sim.FarmPlots[0].duration * 0.52f;
                        boot.Hud.OpenFarmDrawer();
                    }
                    break;
                }

                case "hero_spotlight":
                    if (boot.Sim.Heroes.Count > 2)
                        hudType.GetMethod("ShowHeroSpotlight", BF)?.Invoke(boot.Hud, new object[] { boot.Sim.Heroes[2] });
                    break;

                case "arena_result":
                    boot.Sim.GmUnlockAllHeroesAndFormations();
                    boot.Sim.AutoDeployRecommendedFormation();
                    boot.Sim.GmSetBattleStage(1);
                    boot.Hud.StartWaveDefenseBattle();
                    for (int i = 0; i < 6; i++)
                    {
                        boot.Sim.Tick(0.05f);
                        boot.World.Tick(0.05f);
                        boot.Hud.Tick(0.05f);
                    }
                    boot.World.Arena?.SkipToBattleResolution();
                    boot.Hud.Tick(0.05f);
                    break;

                case "camp_construct_and_ration":
                {
                    // 回归测试：无炊事房且 0 口粮时砍树不死锁，且施工气泡不折行、主角无异常青白光弧
                    boot.Sim.Add(SurvRes.Ration, -boot.Sim.Get(SurvRes.Ration));
                    var kit = boot.Sim.Find("kitchen");
                    if (kit != null) kit.state = NodeState.HiddenInForest;
                    var wh = boot.Sim.Find("warehouse");
                    if (wh != null)
                    {
                        wh.state = NodeState.Constructing;
                        wh.siteUncovered = true;
                        wh.buildTimer = 1f;
                        wh.buildDuration = 4f;
                    }
                    int targetCx = -1, targetCy = -1;
                    int chunksX = ForestMap.N / ForestMap.ChunkSize;
                    for (int cy = 0; cy < chunksX && targetCx < 0; cy++)
                    {
                        for (int cx = 0; cx < chunksX; cx++)
                        {
                            if (boot.View.CanChopChunk(cx, cy))
                            {
                                targetCx = cx;
                                targetCy = cy;
                                break;
                            }
                        }
                    }
                    bool chopAccepted = targetCx >= 0 && boot.World.TryEnqueueChopChunk(targetCx, targetCy);
                    boot.World.Tick(0.05f);
                    boot.View.Tick(0.05f);
                    boot.Hud.Tick(0.05f);
                    if (!chopAccepted)
                        UnityEngine.Debug.LogWarning($"[QA] Chop rejected with 0 ration! target=({targetCx},{targetCy})");
                    break;
                }

                case "audio_settings":
                    boot.Hud.OpenAudioSettingsModal();
                    break;

                case "fishing_mode":
                    boot.Hud.EnterFishingMode();
                    break;

                default:
                    return $"UNKNOWN_STATE: {state}";
            }

            boot.Hud.Tick(0.02f);
            ComicUiTween.CompleteAll();
            Canvas.ForceUpdateCanvases();
            return $"STATE_OK:{state} | DrawCalls={UnityEditor.UnityStats.drawCalls} Batches={UnityEditor.UnityStats.batches} SetPass={UnityEditor.UnityStats.setPassCalls} TargetFPS={Application.targetFrameRate} VSync={QualitySettings.vSyncCount} Screen={Screen.width}x{Screen.height}";
        }

        static void ClearTransientToasts(ForestSurvivalHud hud)
        {
            if (hud == null) return;
            var f = typeof(ForestSurvivalHud).GetField("_worldToasts", BindingFlags.NonPublic | BindingFlags.Instance);
            if (!(f?.GetValue(hud) is IList list)) return;
            FieldInfo rtField = null;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                object item = list[i];
                if (item == null) continue;
                rtField ??= item.GetType().GetField("rt", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var rt = rtField?.GetValue(item) as RectTransform;
                if (rt != null) UnityEngine.Object.DestroyImmediate(rt.gameObject);
            }
            list.Clear();
        }

        public static string CaptureStateSync(string state, int w, int h, string fileName)
        {
            string res = TriggerQaState(state);
            Camera cam = Camera.main;
            if (cam == null) return res + " | FAIL:Camera.main null";
            ComicUiTween.CompleteAll();
            Canvas.ForceUpdateCanvases();

            string dir = "Assets/Screenshots/qa";
            Directory.CreateDirectory(dir);
            string fullPath = Path.Combine(dir, fileName);

            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
            }
            return res + $" | SAVED:{fullPath}";
        }
    }
}
