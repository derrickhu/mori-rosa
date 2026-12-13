using UnityEngine;

namespace Mori.ForestSlice
{
    public sealed partial class ForestCityScavengeArena
    {
        // =====================================================================
        // 波次导演：0 秒空窗期节奏 + 3 段式撤离岔口 + 第 3 段区域尸王
        // =====================================================================
        void SpawnOpeningWelcomeWave()
        {
            // 1. 开场即有目标但留足清晰辨识距离：14~26m 迎面尸潮 + 双红油桶
            for (int i = 0; i < 15; i++)
            {
                float lx = Mathf.Lerp(-0.76f, 0.76f, (i % 5) / 4f) + ((float)_rng.NextDouble() - 0.5f) * 0.14f;
                float dz = 14.5f + (i / 5) * 4.2f + (float)_rng.NextDouble() * 1.2f;
                SpawnHighwayZombie(lx, dz, i, isBoss: false);
            }
            SpawnHighwayBarrel(-0.26f, 17.5f);
            SpawnHighwayBarrel( 0.44f, 22.5f);

            // 2. 公路前方 23.5m 清晰出现首组【红转蓝射门】vs【物资押运箱】（~4.3s 完整阅览与射击翻蓝时间！）
            SpawnHighwayGate(HighwayGateKind.AttackPower, laneX: -0.49f, distZ: 23.5f, initialVal: -10, maxVal: 25, stepPerHit: 2, shootable: true);
            SpawnHighwayCrate(laneX: 0.49f, distZ: 24.0f, isRare: false);
        }

        void TickWaveDirector(float dt)
        {
            // 1. 岔口抉择期间暂停常规刷新，让玩家看清左撤离 / 右深入
            if (IsForkActive)
                return;

            // 2. 第 1 / 第 2 段里程到达 -> 刷新双车道撤离岔口！
            if (CurrentSegment <= 2 && !_forkSpawnedForSegment && SegmentElapsedSec >= SegmentDurationSec)
            {
                _forkSpawnedForSegment = true;
                IsForkActive = true;
                SpawnSegmentExtractionFork(CurrentSegment);
                return;
            }

            // 3. 第 3 段深区：召唤区域尸王 + 护卫尸潮 + 战场补给门
            if (CurrentSegment == 3 && !_bossSpawned)
            {
                _bossSpawned = true;
                SpawnZoneHighwayBoss();
                return;
            }

            // 持续密集迎面尸潮（与清晰巡航车速等比匹配，始终保持活络割草节奏且不拥堵糊屏！）
            _hordeTrickleTimer -= dt;
            if (_hordeTrickleTimer <= 0f)
            {
                _hordeTrickleTimer = CurrentSegment == 3 ? 2.15f : (CurrentSegment == 2 ? 1.40f : 1.60f);
                int liveCap = CurrentSegment == 3 ? 28 : 40;
                if (LiveZombieCount < liveCap)
                {
                    int pack = CurrentSegment == 1 ? 5 : (CurrentSegment == 2 ? 6 : 5);
                    float centerX = ((float)_rng.NextDouble() - 0.5f) * 0.95f;
                    for (int i = 0; i < pack; i++)
                    {
                        float lx = Mathf.Clamp(centerX + ((float)_rng.NextDouble() - 0.5f) * 0.92f, -0.84f, 0.84f);
                        float dz = MaxRoadDist - 2.0f - (float)_rng.NextDouble() * 4.5f;
                        SpawnHighwayZombie(lx, dz, _waveCursor * 10 + i, isBoss: false);
                    }
                }
            }

            // 主节奏节拍器（按 ~25m 清晰间距刷新策略门 / 押运箱 / 油桶链，同屏最多 1~2 组，一目了然！）
            _waveTimer -= dt;
            if (_waveTimer <= 0f)
            {
                _waveTimer = CurrentSegment == 3 ? 5.6f : (CurrentSegment == 2 ? 4.3f : 4.8f);
                SpawnNextRhythmBeat();
            }
        }

        void SpawnNextRhythmBeat()
        {
            int beat = _waveCursor % 5;
            _waveCursor++;
            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;

            if (CurrentSegment == 3)
            {
                // Boss 战期间交替给战术支援门 + 爆破油桶 + 稀有补给箱，越打越燃！
                if (beat % 2 == 0)
                {
                    bool needHeal = TruckHp < MaxTruckHp * 0.58f;
                    HighwayGateKind leftK = needHeal ? HighwayGateKind.NanoRepair : HighwayGateKind.TeslaField;
                    HighwayGateKind rightK = (beat == 0) ? HighwayGateKind.BulletStream : HighwayGateKind.AttackPower;
                    SpawnHighwayGate(leftK, -0.49f, MaxRoadDist - 1.0f, leftK == HighwayGateKind.NanoRepair ? 28 : 1, 35, 2, shootable: false);
                    SpawnHighwayGate(rightK, 0.49f, MaxRoadDist - 1.0f, rightK == HighwayGateKind.BulletStream ? -10 : -12, 30, 2, shootable: true);
                }
                else
                {
                    SpawnHighwayBarrel(-0.42f, MaxRoadDist - 2.5f);
                    SpawnHighwayBarrel(0.42f, MaxRoadDist - 2.5f);
                    SpawnHighwayCrate(((float)_rng.NextDouble() > 0.5f ? 0.52f : -0.52f), MaxRoadDist - 1.2f, isRare: true);
                }
                return;
            }

            switch (beat)
            {
                case 0:
                {
                    // 成对竞争策略门：红转蓝射门 vs 武装爆发门！
                    bool swap = (_waveCursor % 2) == 1;
                    float lA = swap ? 0.49f : -0.49f;
                    float lB = -lA;
                    if (_waveCursor <= 2 || BonusGateStreams < 2)
                    {
                        SpawnHighwayGate(HighwayGateKind.BulletStream, lA, MaxRoadDist - 0.8f, -10, 1, 2, shootable: true);
                        SpawnHighwayGate(HighwayGateKind.FireRate, lB, MaxRoadDist - 0.8f, -12, 30, 3, shootable: true);
                    }
                    else
                    {
                        HighwayGateKind spec = (_waveCursor % 3 == 0) ? HighwayGateKind.GoldDozer
                            : ((_waveCursor % 3 == 1) ? HighwayGateKind.SideSawBoost : HighwayGateKind.TeslaField);
                        SpawnHighwayGate(spec, lA, MaxRoadDist - 0.8f, 1, 1, 1, shootable: false);
                        SpawnHighwayGate(HighwayGateKind.AttackPower, lB, MaxRoadDist - 0.8f, -14, 30, 3, shootable: true);
                    }
                    break;
                }
                case 1:
                {
                    // 密集尸潮横队 + 双爆破油桶（一炮连环炸飞十几个，爽感拉满！）
                    int cnt = 8 + CurrentSegment * 2 + zIdx;
                    for (int i = 0; i < cnt; i++)
                    {
                        float lx = Mathf.Lerp(-0.82f, 0.82f, (i % 6) / 5f) + ((float)_rng.NextDouble() - 0.5f) * 0.12f;
                        float dz = MaxRoadDist - 1.0f - (i / 6) * 2.6f;
                        SpawnHighwayZombie(lx, dz, _waveCursor * 17 + i, isBoss: false);
                    }
                    SpawnHighwayBarrel(-0.36f, MaxRoadDist - 3.0f);
                    SpawnHighwayBarrel(0.36f, MaxRoadDist - 3.0f);
                    break;
                }
                case 2:
                {
                    // 左道抢货押运箱 vs 右道火力/修复门（搜刮 vs 变强经典二选一！）
                    bool crateLeft = (_waveCursor % 2) == 0;
                    bool rareCrate = CurrentSegment >= 2 || (_waveCursor >= 4);
                    SpawnHighwayCrate(crateLeft ? -0.50f : 0.50f, MaxRoadDist - 1.0f, rareCrate);
                    HighwayGateKind otherGate = TruckHp < MaxTruckHp * 0.65f ? HighwayGateKind.NanoRepair
                        : (CurrentSegment >= 2 && _waveCursor % 4 == 2 ? HighwayGateKind.OverclockPod : HighwayGateKind.FireRate);
                    bool shoot = otherGate == HighwayGateKind.FireRate;
                    SpawnHighwayGate(otherGate, crateLeft ? 0.49f : -0.49f, MaxRoadDist - 1.0f, shoot ? -12 : 25, 30, 3, shoot);
                    break;
                }
                case 3:
                {
                    // 城区特色路障/地形机关 + 高价值补给箱 + 精锐护卫
                    float hazardLane = (_waveCursor % 2 == 0) ? -0.48f : 0.48f;
                    if (zIdx >= 3)
                        SpawnHighwayHazard(hazardLane, MaxRoadDist - 1.5f, isToxic: true);
                    else if (zIdx >= 2)
                        SpawnHighwayHazard(hazardLane, MaxRoadDist - 1.5f, isToxic: false);
                    if (zIdx >= 1 || CurrentSegment >= 2)
                        SpawnHighwayBarricade(hazardLane, MaxRoadDist - 0.8f, Mathf.Max(1, CurrentSite.reqRamLv));

                    SpawnHighwayCrate(-hazardLane, MaxRoadDist - 1.2f, isRare: CurrentSegment >= 2);
                    for (int i = 0; i < 6; i++)
                        SpawnHighwayZombie(Mathf.Lerp(-0.78f, 0.78f, i / 5f), MaxRoadDist - 3.6f - (i % 2) * 1.4f, _waveCursor * 23 + i, isBoss: false);
                    break;
                }
                default:
                {
                    // 双补给箱 + 高速尸潮冲锋 + 战术门
                    SpawnHighwayCrate(-0.52f, MaxRoadDist - 0.8f, isRare: false);
                    SpawnHighwayCrate(0.52f, MaxRoadDist - 0.8f, isRare: CurrentSegment >= 2);
                    SpawnHighwayBarrel(0f, MaxRoadDist - 3.2f);
                    for (int i = 0; i < 7; i++)
                        SpawnHighwayZombie(Mathf.Lerp(-0.80f, 0.80f, i / 6f), MaxRoadDist - 4.2f, _waveCursor * 31 + i, isBoss: false);
                    break;
                }
            }
        }

        void SpawnSegmentExtractionFork(int finishedSeg)
        {
            ClearedPoiCount = Mathf.Max(ClearedPoiCount, finishedSeg);
            float z = MaxRoadDist - 0.5f;
            SpawnHighwayGate(HighwayGateKind.ForkExtract, laneX: -0.49f, distZ: z, initialVal: 100, maxVal: 100, stepPerHit: 0, shootable: false, isFork: true, forkSeg: finishedSeg);
            SpawnHighwayGate(HighwayGateKind.ForkDeepen, laneX: 0.49f, distZ: z, initialVal: finishedSeg == 1 ? 140 : 180, maxVal: 180, stepPerHit: 0, shootable: false, isFork: true, forkSeg: finishedSeg);

            string nextDesc = finishedSeg == 1 ? "中危封锁(×1.4掉率)" : "深区尸王金库(×1.8掉率)";
            OnCityToast?.Invoke($"★ 抵达 {finishedSeg} 号撤离分路口！左道【安全撤离 100%】· 右道【深入 {nextDesc}】");
            ForestAudioManager.Play(GameSfx.UpgradeBurst, 0.76f, 0.02f, 0.15f);
        }

        void SpawnZoneHighwayBoss()
        {
            _bossZombie = SpawnHighwayZombie(0f, MaxRoadDist - 1.5f, 999, isBoss: true);
            string bName = CurrentSite != null ? CurrentSite.bossName : "区域尸王";
            OnCityToast?.Invoke($"★ 警告！区域首领【{bName}】封锁大桥！左右滑闪避红区重砸，击毙爆战略金库！");
            OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.35f), $"首领降临：{bName}!", new Color32(255, 86, 86, 255));
            AddTrauma(0.38f);
            ForestAudioManager.Play(GameSfx.BarrelExplode, 0.88f, 0.02f, 0.12f);
        }

        // =====================================================================
        // 可射击红转蓝策略门 & 岔口拱门
        // =====================================================================
        void SpawnHighwayGate(
            HighwayGateKind kind,
            float laneX,
            float distZ,
            int initialVal,
            int maxVal,
            int stepPerHit,
            bool shootable,
            bool isFork = false,
            int forkSeg = 0)
        {
            EnsureGateGlassTexture();
            var root = new GameObject("HighwayGate_" + kind + "_" + _nextGateId);
            root.transform.SetParent(_arenaRoot.transform, false);

            // 1. 两侧水泥墩脚下的晴日冷蓝紫赛璐璐落地影（彻底消除悬浮贴片感！）
            Color celShadowCol = new Color(0.14f, 0.22f, 0.36f, 0.36f);
            var shL = ForestCityVectorVfx.BuildSoftGlowEllipse(root.transform, "GateShadowL", 0.36f, 0.16f, celShadowCol, -9480, additive: false);
            var shR = ForestCityVectorVfx.BuildSoftGlowEllipse(root.transform, "GateShadowR", 0.36f, 0.16f, celShadowCol, -9480, additive: false);

            // 2. 门洞内嵌美漫斜纹反光力场玻璃（精准嵌套在手绘钢架拱门内框，绝不溢出！）
            var panelGo = new GameObject("ForcefieldPanel");
            panelGo.transform.SetParent(root.transform, false);
            panelGo.AddComponent<MeshFilter>().sharedMesh = BuildUnitCenteredQuadMesh();
            var panelMr = panelGo.AddComponent<MeshRenderer>();
            var panelMat = new Material(Shader.Find("Sprites/Default"))
            {
                name = "GateGlassMat",
                mainTexture = _gateGlassTex,
            };
            panelMr.sharedMaterial = panelMat;

            // 3. 原生手绘美漫粗黑描边钢桁架门框（常规战术门用 city_hw_gate_frame，撤离岔口用带沙袋重型拱门 city_hw_fork_arch！）
            var frameGo = new GameObject("ComicGantryFrame");
            frameGo.transform.SetParent(root.transform, false);
            var frameSr = frameGo.AddComponent<SpriteRenderer>();
            string frameKey = isFork ? "city_hw_fork_arch" : "city_hw_gate_frame";
            frameSr.sprite = ForestArt.Get(frameKey, () => ForestArt.Get("city_extract_gate", () => _whiteQuadSprite));

            var g = new HighwayGate
            {
                id = _nextGateId++,
                kind = kind,
                laneX = laneX,
                halfLaneW = 0.46f,
                distZ = distZ,
                value = initialVal,
                maxValue = maxVal,
                stepPerHit = stepPerHit,
                shootable = shootable,
                isFork = isFork,
                forkSegment = forkSeg,
                rootTr = root.transform,
                frameSr = frameSr,
                panelMr = panelMr,
                panelMat = panelMat,
                shadowLeftMr = shL,
                shadowRightMr = shR,
            };
            _gates.Add(g);
            SyncGateTransformAndColors(g);
        }

        static Mesh _unitQuadMesh;
        static Mesh BuildUnitCenteredQuadMesh()
        {
            if (_unitQuadMesh != null) return _unitQuadMesh;
            _unitQuadMesh = new Mesh { name = "UnitCenteredQuad" };
            _unitQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
            };
            _unitQuadMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            _unitQuadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _unitQuadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _unitQuadMesh.RecalculateBounds();
            return _unitQuadMesh;
        }

        void SyncGateTransformAndColors(HighwayGate g)
        {
            if (g.rootTr == null) return;
            ProjectRoad(g.laneX - g.halfLaneW, g.distZ, out Vector2 leftW, out float sc);
            ProjectRoad(g.laneX + g.halfLaneW, g.distZ, out Vector2 rightW, out _);
            Vector2 center = (leftW + rightW) * 0.5f;
            float laneSpanW = Mathf.Max(0.56f, rightW.x - leftW.x);
            float gateW = laneSpanW * (g.isFork ? 1.00f : 1.02f);

            // 按实测手绘贴图宽高比严格还原，零拉伸零压扁！
            float aspect = g.isFork ? 1.395f : 1.283f;
            float frameH = (gateW / aspect) * (g.isFork ? 1.12f : 1.04f);
            g.cachedFrameH = frameH;
            float pop = g.hitPopTimer > 0f ? (1f + Mathf.Sin((g.hitPopTimer / 0.16f) * Mathf.PI) * 0.14f) : 1f;

            // root 锚定在路面接触点（同时按 sprite.bounds.min.y 自适应归零，任何 pivot 下底墩均 100% 稳踩路面！）
            g.rootTr.localPosition = new Vector3(center.x, center.y, 0f);
            g.rootTr.localScale = new Vector3(pop, pop, 1f);

            int sort = SortOrderForDist(g.distZ, 8);
            float fade = Mathf.Clamp01((MaxRoadDist - 0.5f - g.distZ) / 4.2f);
            float fogT = Mathf.Clamp01(g.distZ / MaxRoadDist);

            if (g.frameSr != null && g.frameSr.sprite != null)
            {
                Bounds nb = g.frameSr.sprite.bounds;
                float sx = nb.size.x > 0.01f ? gateW / nb.size.x : gateW;
                float sy = nb.size.y > 0.01f ? frameH / nb.size.y : frameH;
                g.frameSr.transform.localPosition = new Vector3(0f, -nb.min.y * sy, 0f);
                g.frameSr.transform.localScale = new Vector3(sx, sy, 1f);
                g.frameSr.sortingOrder = sort + 2;
                float flashBoostFrame = g.hitPopTimer > 0f ? 0.25f : (g.flipFlashTimer > 0f ? 0.35f : 0f);
                Color sunlitFrame = Color.Lerp(Color.white, new Color(0.90f, 0.94f, 0.98f, 1f), fogT * 0.22f);
                sunlitFrame = Color.Lerp(sunlitFrame, Color.white, flashBoostFrame);
                sunlitFrame.a = fade;
                g.frameSr.color = sunlitFrame;
            }

            // 精准对准实测门洞内框：gate_frame 内宽 62.6% × 内高 68%；fork_arch 内宽 57.6% × 内高 63%
            float innerW = gateW * (g.isFork ? 0.576f : 0.624f);
            float innerH = frameH * (g.isFork ? 0.625f : 0.675f);
            float innerCenterY = frameH * (g.isFork ? 0.355f : 0.370f);
            g.panelMr.transform.localPosition = new Vector3(0f, innerCenterY, 0f);
            g.panelMr.transform.localScale = new Vector3(innerW, innerH, 1f);
            g.panelMr.sortingOrder = sort;

            if (g.shadowLeftMr != null)
            {
                g.shadowLeftMr.transform.localPosition = new Vector3(-gateW * 0.38f, 0.02f * sc, 0f);
                g.shadowLeftMr.transform.localScale = new Vector3(sc * 1.15f, sc * 1.0f, 1f);
                g.shadowLeftMr.sortingOrder = -9505;
            }
            if (g.shadowRightMr != null)
            {
                g.shadowRightMr.transform.localPosition = new Vector3(gateW * 0.38f, 0.02f * sc, 0f);
                g.shadowRightMr.transform.localScale = new Vector3(sc * 1.15f, sc * 1.0f, 1f);
                g.shadowRightMr.sortingOrder = -9505;
            }

            GetGateHudCopy(g, out _, out _, out _, out Color accent);
            float flashBoost = g.hitPopTimer > 0f ? 0.34f : (g.flipFlashTimer > 0f ? 0.52f : 0f);
            Color fill = Color.Lerp(accent, Color.white, flashBoost);
            g.panelMat.color = new Color(fill.r, fill.g, fill.b, (g.isFork ? 0.72f : 0.64f) * fade);
        }

        static void GetGateHudCopy(HighwayGate g, out string header, out string mainVal, out string sub, out Color accent)
        {
            if (g.isFork)
            {
                if (g.kind == HighwayGateKind.ForkExtract)
                {
                    header = "安全撤离";
                    mainVal = "100%带回";
                    sub = "左滑驶出高速";
                    accent = new Color32(48, 232, 122, 255);
                }
                else
                {
                    header = g.forkSegment == 1 ? "深入中危" : "决战尸王";
                    mainVal = g.forkSegment == 1 ? "掉率×1.4" : "掉率×1.8";
                    sub = g.forkSegment == 1 ? "右滑+超频芯片" : "右滑冲金库!";
                    accent = new Color32(255, 114, 48, 255);
                }
                return;
            }

            bool pos = g.value >= 0;
            Color redCol = new Color32(238, 56, 62, 255);
            Color blueCol = new Color32(44, 178, 255, 255);
            Color goldCol = new Color32(255, 198, 42, 255);
            Color greenCol = new Color32(56, 228, 132, 255);

            switch (g.kind)
            {
                case HighwayGateKind.BulletStream:
                    header = pos ? "弹道进化" : "射击解锁";
                    mainVal = pos ? "弹道 +1" : $"{g.value}";
                    sub = pos ? "宽屏齐射!" : "射满翻蓝";
                    accent = pos ? goldCol : redCol;
                    break;
                case HighwayGateKind.FireRate:
                    header = "射速";
                    mainVal = pos ? $"+{g.value}%" : $"{g.value}%";
                    sub = pos ? "狂暴扫射" : "射击转正";
                    accent = pos ? blueCol : redCol;
                    break;
                case HighwayGateKind.AttackPower:
                    header = "火力";
                    mainVal = pos ? $"+{g.value}%" : $"{g.value}%";
                    sub = pos ? "弹幕升级" : "射击转正";
                    accent = pos ? blueCol : redCol;
                    break;
                case HighwayGateKind.SideSawBoost:
                    header = "近战武装";
                    mainVal = "双侧电锯";
                    sub = "贴身绞肉!";
                    accent = goldCol;
                    break;
                case HighwayGateKind.GoldDozer:
                    header = "无敌霸体";
                    mainVal = "黄金推土铲";
                    sub = "6秒全碾压";
                    accent = goldCol;
                    break;
                case HighwayGateKind.TeslaField:
                    header = "雷电清屏";
                    mainVal = "高压磁暴";
                    sub = "7秒连锁闪电";
                    accent = new Color32(52, 224, 255, 255);
                    break;
                case HighwayGateKind.NanoRepair:
                    header = "应急整备";
                    mainVal = $"+{g.value}%甲";
                    sub = "瞬回+护盾";
                    accent = greenCol;
                    break;
                default: // OverclockPod
                    header = "战地空投";
                    mainVal = "超频3选1";
                    sub = "战车改装!";
                    accent = new Color32(168, 108, 255, 255);
                    break;
            }
        }

        void OnBulletHitGate(HighwayGate g)
        {
            if (!g.shootable || g.triggered) return;
            int prev = g.value;
            g.value = Mathf.Min(g.maxValue, g.value + g.stepPerHit);
            g.hitPopTimer = 0.16f;
            ProjectRoad(g.laneX, g.distZ, out Vector2 wp, out _);
            SpawnHitSparks(wp + new Vector2(0f, 0.55f), g.value >= 0 ? new Color(0.42f, 0.92f, 1f, 1f) : new Color(1f, 0.52f, 0.42f, 1f), 3);

            if (prev < 0 && g.value >= 0)
            {
                // 关键爽感瞬间：红门翻蓝门！闪光 + 冲击波 + 升调提示音！
                if (g.kind == HighwayGateKind.BulletStream) g.value = 1;
                g.flipFlashTimer = 0.30f;
                SpawnShockwaveRing(wp + new Vector2(0f, 0.6f), new Color(0.32f, 0.94f, 1f, 1f), 2.4f, 0.28f);
                ForestAudioManager.Play(GameSfx.UpgradeBurst, 0.65f, 0.08f, 0.08f);
            }
        }

        void TickHighwayGates(float dt)
        {
            for (int i = _gates.Count - 1; i >= 0; i--)
            {
                var g = _gates[i];
                if (g.hitPopTimer > 0f) g.hitPopTimer = Mathf.Max(0f, g.hitPopTimer - dt);
                if (g.flipFlashTimer > 0f) g.flipFlashTimer = Mathf.Max(0f, g.flipFlashTimer - dt);

                g.distZ -= _currentRoadSpeed * dt;
                if (g.triggered || g.distZ < -3.2f)
                {
                    DestroyGateObj(g);
                    _gates.RemoveAt(i);
                    continue;
                }

                // 战车撞过该门判定线 (distZ <= 1.25f)
                if (g.distZ <= 1.25f && g.distZ >= -1.2f)
                {
                    bool hitLane = Mathf.Abs(_truckLaneX - g.laneX) <= (g.halfLaneW + 0.12f);
                    if (hitLane || (g.isFork && g.distZ <= 0.4f && ((g.laneX < 0f && _truckLaneX <= 0f) || (g.laneX >= 0f && _truckLaneX > 0f))))
                    {
                        ApplyHighwayGateEffect(g);
                        g.triggered = true;
                        // 若是岔口门，立刻清掉同组另一侧岔口门
                        if (g.isFork)
                        {
                            IsForkActive = false;
                            for (int j = _gates.Count - 1; j >= 0; j--)
                            {
                                if (_gates[j].isFork)
                                {
                                    DestroyGateObj(_gates[j]);
                                    _gates.RemoveAt(j);
                                }
                            }
                            return;
                        }
                        DestroyGateObj(g);
                        _gates.RemoveAt(i);
                        continue;
                    }
                }
                SyncGateTransformAndColors(g);
            }
        }

        void ApplyHighwayGateEffect(HighwayGate g)
        {
            if (g.isFork)
            {
                if (g.kind == HighwayGateKind.ForkExtract)
                {
                    BeginVictoryExitRollout("成功驶入安全撤离高速口！100% 满载战利品带回营地！", fullBossClear: false);
                }
                else
                {
                    CurrentSegment = Mathf.Min(3, g.forkSegment + 1);
                    SegmentElapsedSec = 0f;
                    _forkSpawnedForSegment = false;
                    // 深入奖励：立刻补 20% 装甲 + 触发 1.5s 冲刺推进 + 第 2 段送 1 次超频 3 选 1！
                    float heal = MaxTruckHp * 0.20f;
                    TruckHp = Mathf.Min(MaxTruckHp, TruckHp + heal);
                    NitroActiveTimer = Mathf.Max(NitroActiveTimer, 1.4f);
                    _toonTruckRig?.TriggerPowerUpPulse(new Color(1f, 0.56f, 0.16f, 1f), 0.25f, 0.45f);
                    SpawnShockwaveRing(_truckPos, new Color(1f, 0.62f, 0.22f, 1f), 3.6f, 0.36f);
                    OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.25f),
                        CurrentSegment == 2 ? "深入中危 · 掉率×1.4!" : "冲向尸王 · 掉率×1.8!",
                        new Color32(255, 186, 56, 255));
                    ForestAudioManager.Play(GameSfx.TruckNitro, 0.90f, 0.04f, 0.12f);
                    if (CurrentSegment == 2)
                        TriggerOverclockModal();
                }
                return;
            }

            GetGateHudCopy(g, out _, out _, out _, out Color accent);
            if (g.value < 0 && g.shootable)
            {
                // 误撞未打正的红门：轻度受挫感，提醒“开炮打成蓝门再吃”
                DamageTruckArmor(MaxTruckHp * 0.08f, ignoreZoneDr: true);
                _toonTruckRig?.TriggerRamImpact();
                SpawnHitSparks(_truckPos + Vector2.up * 0.4f, new Color(1f, 0.28f, 0.26f, 1f), 8);
                OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f), "未解锁红门! 装甲受损", new Color32(255, 96, 96, 255));
                return;
            }

            // 正向门激活 -> 强车体弹性脉冲 + 闪光 + 冲击波 + 车顶大字弹报 + 实时外形进化！
            string callout = "战车强化!";
            switch (g.kind)
            {
                case HighwayGateKind.BulletStream:
                    BonusGateStreams = Mathf.Min(4, BonusGateStreams + 1);
                    callout = $"弹道 +1! ({1 + Stats.TurretBonusProjectiles + 1}束火网)";
                    break;
                case HighwayGateKind.FireRate:
                    BonusGateFireRatePct += Mathf.Max(0.12f, g.value / 100f);
                    callout = $"射速 +{Mathf.Max(12, g.value)}%!";
                    break;
                case HighwayGateKind.AttackPower:
                    BonusGateDamagePct += Mathf.Max(0.12f, g.value / 100f);
                    callout = $"火力 +{Mathf.Max(12, g.value)}%!";
                    break;
                case HighwayGateKind.SideSawBoost:
                    _tempSideSawTimer = Mathf.Max(_tempSideSawTimer, 14f);
                    BonusGateDamagePct += 0.10f;
                    Buffs.SetTimed(CityBuffId.SideSawBoost, _tempSideSawTimer);
                    callout = "双侧旋转电锯 激活!";
                    break;
                case HighwayGateKind.GoldDozer:
                    _goldDozerTimer = 6.0f;
                    Buffs.SetTimed(CityBuffId.GoldDozer, _goldDozerTimer);
                    callout = "黄金无敌推土铲 6s!";
                    break;
                case HighwayGateKind.TeslaField:
                    _teslaStormTimer = 7.0f;
                    _teslaZapTick = 0.02f;
                    Buffs.SetTimed(CityBuffId.TeslaStorm, _teslaStormTimer);
                    callout = "高压磁暴电网 7s!";
                    break;
                case HighwayGateKind.NanoRepair:
                {
                    float h = MaxTruckHp * Mathf.Clamp(g.value / 100f, 0.18f, 0.40f);
                    TruckHp = Mathf.Min(MaxTruckHp, TruckHp + h);
                    ShieldImmuneTimer = Mathf.Max(ShieldImmuneTimer, 2.0f);
                    Buffs.SetTimed(CityBuffId.NanoShield, ShieldImmuneTimer);
                    OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.85f), Mathf.RoundToInt(h));
                    callout = $"纳米修复 +{Mathf.RoundToInt(h)}甲!";
                    break;
                }
                case HighwayGateKind.OverclockPod:
                    callout = "接入战地超频改装!";
                    TriggerOverclockModal();
                    break;
            }

            RebuildCombatStats();
            _toonTruckRig?.TriggerPowerUpPulse(accent, 0.24f, 0.42f);
            SpawnShockwaveRing(_truckPos, accent, 3.3f, 0.36f);
            SpawnHitSparks(_truckPos + new Vector2(0f, 0.45f), accent, 10);
            AddTrauma(0.18f, Vector2.up);
            ForestAudioManager.Play(GameSfx.UpgradeBurst, 0.86f, 0.06f, 0.08f);
            OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.20f), callout, accent);
        }

        void DestroyGateObj(HighwayGate g)
        {
            if (g.panelMat != null) KillObj(g.panelMat);
            if (g.rootTr != null) KillGo(g.rootTr.gameObject);
        }

        // =====================================================================
        // 可破坏物资补给箱（打爆/撞破飞入 3D 货斗 + 压沉悬挂！）
        // =====================================================================
        void SpawnHighwayCrate(float laneX, float distZ, bool isRare)
        {
            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            SurvRes rA = isRare ? CurrentSite.mainRes : (zIdx == 0 ? SurvRes.Scrap : CurrentSite.subRes);
            SurvRes rB = isRare ? CurrentSite.subRes : SurvRes.Parts;
            int amtA = Mathf.RoundToInt((isRare ? 6 + zIdx * 2 : 4 + zIdx) * LootMultiplier);
            int amtB = Mathf.RoundToInt((isRare ? 4 + zIdx : 2) * LootMultiplier);
            int bp = (isRare && (CurrentSegment >= 2 || _rng.NextDouble() < 0.45)) ? 1 : 0;
            int chip = (isRare && CurrentSegment >= 2 && _rng.NextDouble() < 0.55) ? 1 : 0;

            string spKey = isRare
                ? (chip > 0 ? "city_crate_chip_vault" : (bp > 0 ? "city_crate_mil_case" : "city_gold_airdrop"))
                : (rA == SurvRes.Herb ? "city_crate_med" : (rA == SurvRes.Water ? "city_crate_food" : "city_crate_scrap"));

            var go = new GameObject("HighwayCrate_" + (isRare ? "Rare" : "Std"));
            go.transform.SetParent(_arenaRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(spKey, () => ForestPlaceholderArt.LogPile());
            var crateShadow = ForestCityVectorVfx.BuildSoftGlowEllipse(go.transform, "CrateShadow", 0.58f, 0.25f, new Color(0.14f, 0.22f, 0.36f, 0.36f), -9502, additive: false);
            crateShadow.transform.localPosition = new Vector3(0.05f, -0.26f, 0f);

            // 紧凑箱顶血条
            var hpRoot = new GameObject("CrateHpBg").transform;
            hpRoot.SetParent(go.transform, false);
            hpRoot.localPosition = new Vector3(0f, 0.62f, 0f);
            hpRoot.localScale = new Vector3(0.86f, 0.11f, 1f);
            var bgSr = hpRoot.gameObject.AddComponent<SpriteRenderer>();
            bgSr.sprite = _whiteQuadSprite;
            bgSr.color = new Color(0.08f, 0.10f, 0.16f, 0.88f);
            bgSr.sortingOrder = 3050;

            var fillTr = new GameObject("Fill").transform;
            fillTr.SetParent(hpRoot, false);
            var fillSr = fillTr.gameObject.AddComponent<SpriteRenderer>();
            fillSr.sprite = _whiteQuadSprite;
            fillSr.color = isRare ? new Color32(255, 202, 54, 255) : new Color32(96, 232, 168, 255);
            fillSr.sortingOrder = 3052;
            fillTr.localScale = new Vector3(0.92f, 0.62f, 1f);

            float maxHp = (isRare ? 160f : 78f) * (1f + zIdx * 0.45f) * (1f + (CurrentSegment - 1) * 0.32f);
            _crates.Add(new HighwayCrate
            {
                tr = go.transform,
                sr = sr,
                hpBarRoot = hpRoot,
                hpFillTr = fillTr,
                hpInnerW = 0.92f,
                laneX = laneX,
                distZ = distZ,
                hp = maxHp,
                maxHp = maxHp,
                resA = rA,
                amtA = amtA,
                resB = rB,
                amtB = amtB,
                blueprintAmt = bp,
                chipAmt = chip,
                cargoWeight = isRare ? 18 : 10,
                isRare = isRare,
                label = isRare ? (chip > 0 ? "芯片金库箱" : "稀有补给箱") : $"{ForestSurvivalSim.ResName(rA)}箱",
            });
        }

        void DamageHighwayCrate(HighwayCrate c, float dmg)
        {
            if (c.hp <= 0f) return;
            c.hp -= dmg;
            c.hitFlash = 0.09f;
            c.hitPop = 0.14f;
            ProjectRoad(c.laneX, c.distZ, out Vector2 wp, out _);
            SpawnHitSparks(wp + new Vector2(0f, 0.25f), c.isRare ? new Color(1f, 0.86f, 0.30f, 1f) : new Color(0.96f, 0.82f, 0.56f, 1f), 3);
            OnCityDamageNumber?.Invoke(wp + new Vector2(0f, 0.55f), Mathf.Max(1, Mathf.RoundToInt(dmg)), c.isRare);

            if (c.hp <= 0f)
                BreakHighwayCrate(c);
        }

        void BreakHighwayCrate(HighwayCrate c)
        {
            ProjectRoad(c.laneX, c.distZ, out Vector2 wp, out _);
            SpawnExplosionBurst(wp + new Vector2(0f, 0.22f), c.isRare ? new Color(1f, 0.84f, 0.28f, 1f) : new Color(1f, 0.72f, 0.38f, 1f), c.isRare ? 1.10f : 0.78f);
            AddTrauma(c.isRare ? 0.24f : 0.12f);

            bool vaultCrit = c.isRare && _rng.NextDouble() < Stats.VaultDoubleChance;
            int mult = vaultCrit ? 2 : 1;

            // 爆发 3~5 个真实物资包裹弧线飞入 3D 货斗！
            int splitA = Mathf.Max(1, c.amtA * mult / 2);
            SpawnFlyingLootParcel(wp + new Vector2(-0.22f, 0.15f), c.resA, splitA, c.cargoWeight / 2, 0.00f);
            SpawnFlyingLootParcel(wp + new Vector2( 0.22f, 0.15f), c.resA, Mathf.Max(1, c.amtA * mult - splitA), c.cargoWeight / 2, 0.06f);
            if (c.amtB > 0)
                SpawnFlyingLootParcel(wp + new Vector2(0f, 0.30f), c.resB, c.amtB * mult, 4, 0.10f);
            if (c.blueprintAmt > 0)
                SpawnFlyingLootParcel(wp + new Vector2(-0.14f, 0.40f), SurvRes.Blueprint, c.blueprintAmt * mult, 6, 0.14f);
            if (c.chipAmt > 0)
                SpawnFlyingLootParcel(wp + new Vector2( 0.14f, 0.40f), SurvRes.MutantChip, c.chipAmt * mult, 6, 0.16f);

            string bonusTag = vaultCrit ? " [双倍暴击!]" : "";
            OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f),
                $"破箱获 {ForestSurvivalSim.ResName(c.resA)}+{c.amtA * mult}{bonusTag}",
                c.isRare ? new Color32(255, 214, 62, 255) : new Color32(142, 252, 186, 255));
            ForestAudioManager.Play(GameSfx.CityLootFly, 0.85f, 0.06f, 0.08f);
            if (c.tr != null) KillGo(c.tr.gameObject);
            c.tr = null;
        }

        void TickHighwayCrates(float dt, bool nitroOn)
        {
            for (int i = _crates.Count - 1; i >= 0; i--)
            {
                var c = _crates[i];
                if (c.tr == null || c.hp <= 0f) { _crates.RemoveAt(i); continue; }
                c.distZ -= _currentRoadSpeed * dt;
                if (c.hitFlash > 0f) c.hitFlash -= dt;
                if (c.hitPop > 0f) c.hitPop -= dt;

                if (c.distZ < -3.0f)
                {
                    KillGo(c.tr.gameObject);
                    _crates.RemoveAt(i);
                    continue;
                }

                // 战车撞碎补给箱（氮气/金铲直接秒爆，普通撞击造成强力撞伤！）
                if (c.distZ <= 1.35f && c.distZ >= -0.6f && Mathf.Abs(_truckLaneX - c.laneX) <= 0.34f)
                {
                    float ram = nitroOn ? c.hp + 10f : Stats.RamDamage * 1.4f;
                    _toonTruckRig?.TriggerRamImpact();
                    DamageHighwayCrate(c, ram);
                    if (c.hp <= 0f) { _crates.RemoveAt(i); continue; }
                    // 没撞烂时给点弹开避免卡住
                    c.distZ -= 1.8f;
                }

                ProjectRoad(c.laneX, c.distZ, out Vector2 wp, out float sc);
                float pop = c.hitPop > 0f ? (1f + Mathf.Sin((c.hitPop / 0.14f) * Mathf.PI) * 0.18f) : 1f;
                c.tr.localPosition = new Vector3(wp.x, wp.y + 0.18f * sc, 0f);
                c.tr.localScale = Vector3.one * ((c.isRare ? 1.18f : 0.96f) * sc * pop);
                if (c.sr != null)
                {
                    c.sr.color = c.hitFlash > 0f ? new Color(1f, 0.92f, 0.72f, 1f) : Color.white;
                    c.sr.sortingOrder = SortOrderForDist(c.distZ, 12);
                }
                if (c.hpFillTr != null)
                {
                    float r = Mathf.Clamp01(c.hp / Mathf.Max(1f, c.maxHp));
                    c.hpFillTr.localScale = new Vector3(c.hpInnerW * r, 0.62f, 1f);
                    c.hpFillTr.localPosition = new Vector3(-0.46f + (c.hpInnerW * r) * 0.5f, 0f, 0f);
                }
            }
        }

        // =====================================================================
        // 爆破油桶、可破拆路障与机油/毒雾地形机关
        // =====================================================================
        void SpawnHighwayBarrel(float laneX, float distZ)
        {
            var go = new GameObject("HighwayBarrel");
            go.transform.SetParent(_arenaRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("city_barrel_boom", () => ForestPlaceholderArt.Stump(0));
            var sh = ForestCityVectorVfx.BuildSoftGlowEllipse(go.transform, "BarrelShadow", 0.44f, 0.20f, new Color(0.14f, 0.22f, 0.36f, 0.36f), -9502, additive: false);
            sh.transform.localPosition = new Vector3(0.04f, -0.24f, 0f);
            _barrels.Add(new HighwayBarrel { tr = go.transform, sr = sr, laneX = laneX, distZ = distZ, hp = 26f });
        }

        void SpawnHighwayBarricade(float laneX, float distZ, int reqTier)
        {
            var go = new GameObject("HighwayBarricade");
            go.transform.SetParent(_arenaRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(reqTier >= 3 ? "city_barricade_concrete" : "city_barricade_wire", () => ForestPlaceholderArt.Stump(0));
            _barricades.Add(new HighwayBarricade { tr = go.transform, sr = sr, laneX = laneX, distZ = distZ, hp = 120f * reqTier, reqRamTier = reqTier });
        }

        void SpawnHighwayHazard(float laneX, float distZ, bool isToxic)
        {
            var go = new GameObject(isToxic ? "HighwayToxicMist" : "HighwayOilSlick");
            go.transform.SetParent(_arenaRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(isToxic ? "city_hazard_toxic" : "city_hazard_oil", () => _softGlowSprite);
            sr.color = isToxic ? new Color(0.55f, 1f, 0.42f, 0.78f) : new Color(0.22f, 0.24f, 0.28f, 0.84f);
            sr.sortingOrder = -9440;
            _hazards.Add(new HighwayHazard { tr = go.transform, sr = sr, laneX = laneX, halfLaneW = 0.46f, distZ = distZ, lengthZ = 5.4f, isToxic = isToxic });
        }

        void DetonateHighwayBarrel(int idx)
        {
            if (idx < 0 || idx >= _barrels.Count) return;
            var b = _barrels[idx];
            ProjectRoad(b.laneX, b.distZ, out Vector2 wp, out float sc);
            SpawnExplosionBurst(wp + new Vector2(0f, 0.22f), new Color(1f, 0.48f, 0.14f, 1f), 1.48f * Mathf.Clamp(sc, 0.72f, 1.25f));
            AddTrauma(0.45f, Vector2.up);
            TriggerHitStop(0.032f);
            ForestAudioManager.Play(GameSfx.BarrelExplode, 0.92f, 0.05f, 0.08f);

            float radZ = 6.2f * (RunMods.barrelPowerMul > 1.2f ? 1.35f : 1f);
            float dmg = 260f * Stats.TurretDamageMul * RunMods.barrelPowerMul;
            DamageZombiesInRoadArea(b.laneX, b.distZ, 0.85f, radZ, dmg, isCrit: true);

            // Zone 0 盘山公路加油站专属彩蛋：爆油桶触发 1.8s 燃油助燃火力超载（不强制提车速，避免门一闪而过！）
            if (CurrentSite != null && CurrentSite.zoneIndex == 0)
            {
                SalvoOverdriveTimer = Mathf.Max(SalvoOverdriveTimer, 1.8f);
                Buffs.SetTimed(CityBuffId.SalvoOverdrive, SalvoOverdriveTimer);
                RebuildCombatStats();
                _toonTruckRig?.TriggerPowerUpPulse(new Color(1f, 0.72f, 0.22f, 1f), 0.16f, 0.30f);
                OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f), "燃油助燃 · 火力暴涨!", new Color32(255, 198, 66, 255));
            }
            if (b.tr != null) KillGo(b.tr.gameObject);
            _barrels.RemoveAt(idx);
        }

        void TickHighwayHazards(float dt, bool nitroOn)
        {
            InOilSlickNow = false;
            InToxicHazardNow = false;
            for (int i = _hazards.Count - 1; i >= 0; i--)
            {
                var h = _hazards[i];
                if (h.tr == null) { _hazards.RemoveAt(i); continue; }
                h.distZ -= _currentRoadSpeed * dt;
                if (h.distZ < -5.5f) { KillGo(h.tr.gameObject); _hazards.RemoveAt(i); continue; }
                ProjectRoad(h.laneX, h.distZ, out Vector2 wp, out float sc);
                h.tr.localPosition = wp;
                h.tr.localScale = new Vector3(1.85f * sc, 1.25f * sc, 1f);

                if (Mathf.Abs(h.distZ) < h.lengthZ * 0.45f && Mathf.Abs(_truckLaneX - h.laneX) <= h.halfLaneW)
                {
                    if (h.isToxic) InToxicHazardNow = true;
                    else if (!Stats.OilSlipImmune) InOilSlickNow = true;
                }
            }

            if (InToxicHazardNow && !nitroOn)
            {
                _toxicDamageTick -= dt;
                if (_toxicDamageTick <= 0f)
                {
                    _toxicDamageTick = 0.72f;
                    int resist = Stats.HazardResistPct;
                    if (resist < 100)
                        DamageTruckArmor(16f * (1f - resist / 100f), ignoreZoneDr: true);
                }
            }
        }

        void TickHighwayBarrelsAndBarricades(float dt, bool nitroOn)
        {
            for (int i = _barrels.Count - 1; i >= 0; i--)
            {
                var b = _barrels[i];
                if (b.tr == null) { _barrels.RemoveAt(i); continue; }
                b.distZ -= _currentRoadSpeed * dt;
                if (b.hitFlash > 0f) b.hitFlash -= dt;
                if (b.distZ < -3.0f) { KillGo(b.tr.gameObject); _barrels.RemoveAt(i); continue; }

                ProjectRoad(b.laneX, b.distZ, out Vector2 wp, out float sc);
                b.tr.localPosition = new Vector3(wp.x, wp.y + 0.14f * sc, 0f);
                b.tr.localScale = Vector3.one * (0.96f * sc);
                if (b.sr != null)
                {
                    b.sr.color = b.hitFlash > 0f ? new Color(1f, 0.85f, 0.55f, 1f) : Color.white;
                    b.sr.sortingOrder = SortOrderForDist(b.distZ, 10);
                }

                if (b.distZ <= 1.25f && b.distZ >= -0.6f && Mathf.Abs(_truckLaneX - b.laneX) <= 0.30f)
                {
                    DetonateHighwayBarrel(i);
                }
            }

            int ramTier = _goldDozerTimer > 0f ? 99 : _sim.TruckBreakableBarricadeTier;
            for (int i = _barricades.Count - 1; i >= 0; i--)
            {
                var bar = _barricades[i];
                if (bar.tr == null) { _barricades.RemoveAt(i); continue; }
                bar.distZ -= _currentRoadSpeed * dt;
                if (bar.distZ < -3.0f) { KillGo(bar.tr.gameObject); _barricades.RemoveAt(i); continue; }

                ProjectRoad(bar.laneX, bar.distZ, out Vector2 wp, out float sc);
                bar.tr.localPosition = new Vector3(wp.x, wp.y + 0.16f * sc, 0f);
                bar.tr.localScale = new Vector3(1.42f * sc, 1.05f * sc, 1f);
                if (bar.sr != null) bar.sr.sortingOrder = SortOrderForDist(bar.distZ, 10);

                if (bar.distZ <= 1.25f && bar.distZ >= -0.5f && Mathf.Abs(_truckLaneX - bar.laneX) <= 0.42f)
                {
                    if (ramTier >= bar.reqRamTier || nitroOn)
                    {
                        SpawnExplosionBurst(wp, new Color(1f, 0.78f, 0.32f, 1f), 0.92f);
                        SpawnFlyingLootParcel(wp, SurvRes.Scrap, 4 + bar.reqRamTier, 4);
                        _toonTruckRig?.TriggerRamImpact();
                        AddTrauma(0.26f);
                        OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.10f), "撞碎路障! 废铁+", new Color32(255, 206, 86, 255));
                    }
                    else
                    {
                        DamageTruckArmor(28f + bar.reqRamTier * 10f, ignoreZoneDr: false);
                        _toonTruckRig?.TriggerRamImpact();
                        SpawnExplosionBurst(wp, new Color(1f, 0.42f, 0.28f, 1f), 0.85f);
                        OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.10f), $"需破障铲Lv.{bar.reqRamTier}!", new Color32(255, 114, 88, 255));
                    }
                    KillGo(bar.tr.gameObject);
                    _barricades.RemoveAt(i);
                }
            }
        }

        // =====================================================================
        // 12 兵种迎面丧尸 & 区域尸王（正朝镜头冲来 + 亮红受击闪 + 击退 + 飞尸）
        // =====================================================================
        HighwayZombie SpawnHighwayZombie(float laneX, float distZ, int seqIdx, bool isBoss)
        {
            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            ZombieRoleKind role = PickHighwayZombieRole(zIdx, seqIdx, isBoss);

            var puppet = new ForestZombiePuppet(_arenaRoot.transform, role, seqIdx);
            bool isArmored = role == ZombieRoleKind.RiotArmored || role == ZombieRoleKind.HazmatElite;
            bool isRunner = role == ZombieRoleKind.Runner;
            bool isBoomer = role == ZombieRoleKind.BioBoomer;
            bool isSpitter = role == ZombieRoleKind.AcidSpitter;
            bool isCharger = role == ZombieRoleKind.FuryCharger;
            bool isPyro = role == ZombieRoleKind.PyroFirefighter;
            bool isHazmat = role == ZombieRoleKind.HazmatElite;

            float threatHpMul = ForestSurvivalSim.CityThreatStatMuls[Mathf.Clamp(CurrentThreatTier, 0, 2)];
            float hpScale = (1f + zIdx * 0.62f) * (1f + (CurrentSegment - 1) * 0.36f) * threatHpMul * Mathf.Pow(Mathf.Max(1f, _sim.MountedWeaponDamageMultiplier), 0.35f);
            float baseHp = isBoss ? 2450f
                         : (isArmored ? 225f
                         : (isCharger ? 240f
                         : (isBoomer ? 175f
                         : (isPyro ? 165f
                         : (isSpitter ? 115f
                         : (isRunner ? 98f : 122f))))));
            float maxHp = baseHp * hpScale;
            float baseScale = isBoss ? 2.02f : (isBoomer || isCharger ? 1.32f : (isArmored || isHazmat ? 1.24f : 1.14f));

            // 仅给精英怪显示纤细血条（首领已有顶栏专属大图鉴 Boss 血条，避免与顶栏重叠！）
            Transform hpRoot = null;
            Transform hpFillTr = null;
            Transform hpLagTr = null;
            float hpInnerW = 0.72f;
            if (!isBoss && (isArmored || isBoomer || isCharger || isHazmat))
            {
                var bgGo = new GameObject("ZHpBg");
                bgGo.transform.SetParent(puppet.Root, false);
                bgGo.transform.localPosition = new Vector3(0f, isBoss ? 1.65f : 1.10f, 0f);
                bgGo.transform.localScale = new Vector3(hpInnerW + 0.08f, isBoss ? 0.16f : 0.10f, 1f);
                var bgSr = bgGo.AddComponent<SpriteRenderer>();
                bgSr.sprite = _whiteQuadSprite;
                bgSr.color = new Color(0.08f, 0.10f, 0.15f, 0.86f);
                bgSr.sortingOrder = 3040;
                hpRoot = bgGo.transform;

                var lagGo = new GameObject("Lag");
                lagGo.transform.SetParent(hpRoot, false);
                var lagSr = lagGo.AddComponent<SpriteRenderer>();
                lagSr.sprite = _whiteQuadSprite;
                lagSr.color = new Color(1f, 0.85f, 0.32f, 0.90f);
                lagSr.sortingOrder = 3041;
                hpLagTr = lagGo.transform;

                var fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(hpRoot, false);
                var fillSr = fillGo.AddComponent<SpriteRenderer>();
                fillSr.sprite = _whiteQuadSprite;
                fillSr.color = isBoss ? new Color32(246, 58, 72, 255) : new Color32(252, 92, 74, 255);
                fillSr.sortingOrder = 3042;
                hpFillTr = fillGo.transform;
            }

            var z = new HighwayZombie
            {
                tr = puppet.Root,
                puppet = puppet,
                hpBarRoot = hpRoot,
                hpFillTr = hpFillTr,
                hpLagTr = hpLagTr,
                hpInnerW = hpInnerW,
                hpLagRatio = 1f,
                laneX = Mathf.Clamp(laneX, -0.86f, 0.86f),
                distZ = distZ,
                speedZ = isBoss ? 3.0f : (isRunner ? 2.9f : (isCharger ? 3.3f : (isArmored ? 1.4f : 1.8f))),
                lateralSpeed = isRunner ? 0.36f : 0.20f,
                hp = maxHp,
                maxHp = maxHp,
                baseScale = baseScale,
                phase = (float)_rng.NextDouble() * 6.28f,
                isBoss = isBoss,
                isRunner = isRunner,
                isArmored = isArmored,
                isBoomer = isBoomer,
                isSpitter = isSpitter,
                isCharger = isCharger,
                isPyro = isPyro,
                isHazmat = isHazmat,
                spitCd = 2.4f + (float)_rng.NextDouble() * 1.4f,
                bossSlamCd = 3.2f,
            };
            _zombies.Add(z);
            return z;
        }

        ZombieRoleKind PickHighwayZombieRole(int zoneIdx, int seq, bool isBoss)
        {
            if (isBoss)
            {
                if (zoneIdx == 1) return ZombieRoleKind.BossButcher;
                if (zoneIdx == 2) return ZombieRoleKind.ArmoredMechBoss;
                if (zoneIdx == 3) return ZombieRoleKind.BossBio;
                return ZombieRoleKind.MutantBoss;
            }
            int r = (seq * 7 + zoneIdx * 3) % 10;
            if (CurrentSegment == 1)
            {
                if (r <= 4) return ZombieRoleKind.Shambler;
                if (r <= 7) return ZombieRoleKind.Runner;
                return zoneIdx >= 1 ? ZombieRoleKind.PyroFirefighter : ZombieRoleKind.BioBoomer;
            }
            if (r == 0) return ZombieRoleKind.RiotArmored;
            if (r == 1) return ZombieRoleKind.BioBoomer;
            if (r == 2) return ZombieRoleKind.AcidSpitter;
            if (r == 3 && zoneIdx >= 1) return ZombieRoleKind.FuryCharger;
            if (r == 4 && zoneIdx >= 2) return ZombieRoleKind.HazmatElite;
            if (r <= 7) return ZombieRoleKind.Runner;
            return ZombieRoleKind.Shambler;
        }

        void TickHighwayZombies(float dt, bool nitroOn)
        {
            float ramDmg = Stats.RamDamage * (nitroOn ? 2.35f : 1.15f);
            bool bossSlamWarnOn = false;
            float bossSlamWarnLane = 0f;
            float bossSlamWarnProg = 0f;

            for (int i = _zombies.Count - 1; i >= 0; i--)
            {
                var z = _zombies[i];
                if (z.tr == null) { _zombies.RemoveAt(i); continue; }

                if (z.launched)
                {
                    z.launchT += dt;
                    z.ragdollPos += z.ragdollVel * dt;
                    z.ragdollVelZ -= 18.5f * dt;
                    z.ragdollHeight += z.ragdollVelZ * dt;
                    if (z.ragdollHeight < 0f)
                    {
                        z.ragdollHeight = 0f;
                        if (!z.ragdollBounced)
                        {
                            z.ragdollBounced = true;
                            z.ragdollVelZ = 2.4f;
                            z.ragdollVel *= 0.55f;
                        }
                        else z.ragdollVel *= 0.85f;
                    }
                    z.tr.localPosition = new Vector3(z.ragdollPos.x, z.ragdollPos.y, 0f);
                    float fade = 1f - Mathf.Clamp01((z.launchT - 0.36f) / 0.28f);
                    z.puppet?.TickRagdoll(dt, fade, z.ragdollHeight, z.ragdollSpinDir);
                    if (z.launchT >= 0.65f)
                    {
                        KillGo(z.tr.gameObject);
                        _zombies.RemoveAt(i);
                    }
                    continue;
                }

                if (z.hitFlash > 0f) z.hitFlash -= dt;
                if (z.squashTimer > 0f) z.squashTimer -= dt;
                if (z.frozenTimer > 0f) z.frozenTimer -= dt;
                if (z.contactCd > 0f) z.contactCd -= dt;
                if (z.attackAnimTimer > 0f) z.attackAnimTimer -= dt;

                float moveScale = z.frozenTimer > 0f ? 0.12f : 1f;
                float bossTelegraph01 = 0f;

                if (z.isBoss)
                {
                    // Boss 停稳在公路中上黄金视区 14.5m 处左右横移压阵，100% 避让顶栏 HUD 且威压拉满！
                    float holdDist = 14.5f;
                    if (z.distZ > holdDist)
                        z.distZ = Mathf.Max(holdDist, z.distZ - 6.8f * dt * moveScale);

                    if (z.bossSlamTelegraph > 0f)
                    {
                        z.bossSlamTelegraph -= dt;
                        bossTelegraph01 = 1f - Mathf.Clamp01(z.bossSlamTelegraph / 1.15f);
                        bossSlamWarnOn = true;
                        bossSlamWarnLane = z.bossSlamLaneX;
                        bossSlamWarnProg = bossTelegraph01;

                        if (z.bossSlamTelegraph <= 0f)
                        {
                            // 重砸落地震爆！躲到另一半车道即 0 伤，站红区内重伤！
                            ProjectRoad(z.bossSlamLaneX, 2.2f, out Vector2 slamPt, out _);
                            SpawnExplosionBurst(slamPt, new Color(1f, 0.24f, 0.18f, 1f), 1.65f);
                            AddTrauma(0.55f);
                            ForestAudioManager.Play(GameSfx.BarrelExplode, 0.94f, 0.02f, 0.10f);
                            bool inDanger = (z.bossSlamLaneX < 0f && _truckLaneX < 0.06f) || (z.bossSlamLaneX >= 0f && _truckLaneX > -0.06f);
                            if (inDanger)
                                DamageTruckArmor(48f + (CurrentSite != null ? CurrentSite.zoneIndex * 14f : 0f), ignoreZoneDr: false);
                            else
                                OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f), "极限闪避!", new Color32(106, 246, 255, 255));
                        }
                    }
                    else
                    {
                        z.bossStrafeTimer -= dt;
                        if (z.bossStrafeTimer <= 0f)
                        {
                            z.bossStrafeTimer = 2.0f;
                            z.bossTargetLaneX = Mathf.Clamp(_truckLaneX * 0.72f + ((float)_rng.NextDouble() - 0.5f) * 0.5f, -0.58f, 0.58f);
                        }
                        z.laneX = Mathf.MoveTowards(z.laneX, z.bossTargetLaneX, 0.45f * dt * moveScale);

                        z.bossSlamCd -= dt;
                        if (z.bossSlamCd <= 0f)
                        {
                            z.bossSlamCd = 4.6f;
                            z.bossSlamTelegraph = 1.15f;
                            z.bossSlamLaneX = _truckLaneX < 0f ? -0.49f : 0.49f;
                        }
                    }
                }
                else
                {
                    // 普通与精英丧尸沿纵深高速公路稳步正面扑来，留足清晰射击、暴击飘字与击退爽感！
                    float approachSpeed = (_currentRoadSpeed * 0.34f + z.speedZ) * moveScale;
                    z.distZ -= approachSpeed * dt;
                    if (z.distZ < 16f && z.distZ > 1.2f)
                    {
                        float steer = Mathf.Sign(_truckLaneX - z.laneX);
                        z.laneX = Mathf.Clamp(z.laneX + steer * z.lateralSpeed * dt * moveScale, -0.86f, 0.86f);
                    }

                    // 酸液喷吐者在中远距抛射强酸毒弹
                    if (z.isSpitter && z.frozenTimer <= 0f && z.distZ < 24f && z.distZ > 8f)
                    {
                        z.spitCd -= dt;
                        if (z.spitCd <= 0f)
                        {
                            z.spitCd = 3.2f;
                            z.attackAnimTimer = 0.45f;
                            SpawnEnemyAcidBolt(z.laneX, z.distZ, _truckLaneX, 16f + (CurrentSite != null ? CurrentSite.zoneIndex * 5f : 0f));
                        }
                    }

                    // 冲到战车底线：撞击判定！
                    if (z.distZ <= 1.25f && z.distZ >= -0.75f)
                    {
                        float hitSpan = (_goldDozerTimer > 0f || NitroActiveTimer > 0f) ? 0.52f : 0.34f;
                        if (Mathf.Abs(_truckLaneX - z.laneX) <= hitSpan)
                        {
                            // 战车撞击丧尸：霸体/金铲零伤瞬秒，普通状态互相碰撞
                            _toonTruckRig?.TriggerRamImpact();
                            ForestAudioManager.Play(GameSfx.TruckRam, 0.62f, 0.08f, 0.10f);
                            DamageHighwayZombie(z, ramDmg, isCrit: nitroOn);
                            if (!nitroOn && z.contactCd <= 0f)
                            {
                                z.contactCd = 0.55f;
                                float zAtk = z.isBoomer ? 28f : (z.isCharger ? 22f : 14f);
                                zAtk *= (1f + (CurrentSite != null ? CurrentSite.zoneIndex * 0.25f : 0f));
                                DamageTruckArmor(zAtk, ignoreZoneDr: false);
                                if (!z.launched) z.distZ += 1.6f; // 撞弹回前方
                            }
                            if (z.launched) continue;
                        }
                    }

                    if (z.distZ < -3.4f)
                    {
                        KillGo(z.tr.gameObject);
                        _zombies.RemoveAt(i);
                        continue;
                    }
                }

                ProjectRoad(z.laneX, z.distZ, out Vector2 wp, out float sc);
                z.tr.localPosition = new Vector3(wp.x, wp.y, 0f);
                z.tr.localScale = Vector3.one * (z.baseScale * sc);

                // 正面朝向镜头奔袭 (vel = (steer, -1))，完美调用 8 向 3D 图集正面奔跑帧！
                Vector2 animVel = new Vector2((_truckLaneX - z.laneX) * 0.35f, -1.6f);
                z.puppet?.TickVisual(
                    dt,
                    wp,
                    animVel,
                    attacking: z.attackAnimTimer > 0f || z.distZ < 2.2f,
                    bossSlamTelegraph01: bossTelegraph01,
                    hitFlashTimer: z.hitFlash,
                    frozenTimer: z.frozenTimer,
                    squashTimer: z.squashTimer,
                    overrideSortingOrder: SortOrderForDist(z.distZ, z.isBoss ? 18 : 8));

                if (z.hpBarRoot != null)
                {
                    float r = Mathf.Clamp01(z.hp / Mathf.Max(1f, z.maxHp));
                    z.hpLagRatio = Mathf.MoveTowards(z.hpLagRatio, r, dt * 1.4f);
                    bool show = z.isBoss || r < 0.99f;
                    if (z.hpBarRoot.gameObject.activeSelf != show) z.hpBarRoot.gameObject.SetActive(show);
                    if (show)
                    {
                        float fillW = z.hpInnerW * r;
                        float lagW = z.hpInnerW * z.hpLagRatio;
                        z.hpFillTr.localScale = new Vector3(fillW, 0.65f, 1f);
                        z.hpFillTr.localPosition = new Vector3(-z.hpInnerW * 0.5f + fillW * 0.5f, 0f, 0f);
                        z.hpLagTr.localScale = new Vector3(lagW, 0.65f, 1f);
                        z.hpLagTr.localPosition = new Vector3(-z.hpInnerW * 0.5f + lagW * 0.5f, 0f, 0f);
                    }
                }
            }

            UpdateBossLaneWarningVisual(bossSlamWarnOn, bossSlamWarnLane, bossSlamWarnProg);
        }

        // =====================================================================
        // 武装战车全套火力（多束进化曳光弹 / 榴弹 / 电弧 / 副驾窗炮 / 侧武 / 前抛雷）
        // =====================================================================
        void TickHighwayWeapons(float dt)
        {
            float dmgMul = Stats.TurretDamageMul;
            int tLv = Mathf.Max(1, _sim.TruckTurretLvs[(int)_sim.EquippedTurret]);

            // 1. 车顶主炮高速向前倾泻火力（自动锁正前方最近威胁/门/箱，绝不打空！）
            _turretFireCd -= dt;
            if (_turretFireCd <= 0f)
            {
                _turretFireCd = Stats.ComputeTurretFireInterval(_sim.EquippedTurret, RunMods.superGatlingEvolved);
                _turretRecoil = 1f;
                _muzzleFlashTimer = 0.065f;
                if (_muzzleFlashTr != null)
                {
                    _muzzleFlashTr.gameObject.SetActive(true);
                    float ms = 0.62f + Mathf.Min(3, ActivePowerTier) * 0.14f;
                    _muzzleFlashTr.localScale = Vector3.one * ms;
                    _muzzleFlashTr.localRotation = Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f);
                    _muzzleFlashSr.color = GetEvolutionTracerColor(out _);
                }

                bool isCrit = _rng.NextDouble() < Stats.CritChance;
                float critMul = isCrit ? Stats.CritDamageMul : 1f;
                _turretShotSeq++;
                bool cryoProc = RunMods.cryoShotLevel > 0 && (_turretShotSeq % 4 == 0);

                // 轻度智能微瞄：若车前通道内有丧尸，炮塔微微转向锁死
                HighwayZombie aimTarget = FindClosestFrontZombie(_truckLaneX, 0.52f);
                if (aimTarget != null)
                {
                    ProjectRoad(aimTarget.laneX, aimTarget.distZ, out Vector2 awp, out _);
                    _lastTurretAimWorldPos = awp;
                }
                else
                {
                    ProjectRoad(_truckLaneX, 16f, out Vector2 fwdPt, out _);
                    _lastTurretAimWorldPos = fwdPt;
                }

                int streams = Mathf.Clamp(1 + Stats.TurretBonusProjectiles, 1, 5);
                switch (_sim.EquippedTurret)
                {
                    case TruckTurretType.TwinMg:
                    {
                        float dmg = (28f + tLv * 11f) * dmgMul * critMul;
                        ForestAudioManager.Play(GameSfx.AtkArrow, 0.36f, 0.12f, 0.09f);
                        float spacing = streams <= 2 ? 0.14f : (streams == 3 ? 0.13f : 0.11f);
                        for (int s = 0; s < streams; s++)
                        {
                            float idxOff = s - (streams - 1) * 0.5f;
                            float startLane = Mathf.Clamp(_truckLaneX + idxOff * spacing, -0.92f, 0.92f);
                            float fanVx = idxOff * (streams >= 4 ? 0.10f : 0.055f);
                            SpawnHighwayProjectile(startLane, 1.35f, fanVx, 38f, dmg, 0f, isExplosive: false, isCrit: isCrit, cryoProc: cryoProc);
                        }
                        break;
                    }
                    case TruckTurretType.RotaryGrenade:
                    {
                        float dmg = (68f + tLv * 24f) * dmgMul * critMul;
                        ForestAudioManager.Play(GameSfx.AtkShotgun, 0.52f, 0.08f, 0.14f);
                        int shells = Mathf.Clamp(1 + (streams - 1) / 2, 1, 3);
                        for (int s = 0; s < shells; s++)
                        {
                            float idxOff = s - (shells - 1) * 0.5f;
                            SpawnHighwayProjectile(Mathf.Clamp(_truckLaneX + idxOff * 0.18f, -0.90f, 0.90f), 1.4f, idxOff * 0.12f, 29f, dmg, 3.8f, isExplosive: true, isCrit: isCrit, cryoProc: cryoProc);
                        }
                        break;
                    }
                    default: // TeslaCoil
                    {
                        float dmg = (44f + tLv * 16f) * dmgMul * critMul;
                        ForestAudioManager.Play(GameSfx.SkillElectric, 0.48f, 0.08f, 0.14f);
                        FireHighwayTeslaChain(3 + tLv / 2 + streams + RunMods.twinArcChainLevel, dmg, isCrit);
                        // 同时发射 1 束电浆先导弹用来打红转蓝门与补给箱！
                        SpawnHighwayProjectile(_truckLaneX, 1.4f, 0f, 40f, dmg * 0.65f, 0f, isExplosive: false, isCrit: isCrit, cryoProc: cryoProc);
                        break;
                    }
                }

                if (RunMods.twinArcChainLevel > 0 && _sim.EquippedTurret != TruckTurretType.TeslaCoil && (_turretShotSeq % 2 == 0))
                    FireHighwayTeslaChain(1 + RunMods.twinArcChainLevel, (28f + RunMods.twinArcChainLevel * 14f) * dmgMul, isCrit: false);
            }

            // 2. 副驾侧窗支援弹（纯车载副炮输出，绝不生成营地英雄角色在路上乱跑！）
            HeroSpec co = _sim.GetActiveCoDriverHero();
            if (co != null)
            {
                _coDriverFireCd -= dt;
                if (_coDriverFireCd <= 0f)
                {
                    _coDriverFireCd = Mathf.Max(0.24f, 0.62f / Mathf.Max(1f, Stats.CoDriverFireRateMul));
                    float coDmg = Mathf.Max(22f, ForestSurvivalSim.GetHeroCoDriverSubGunDps(co) * 0.85f) * dmgMul;
                    SpawnHighwayProjectile(Mathf.Clamp(_truckLaneX + 0.24f, -0.88f, 0.88f), 1.2f, 0f, 36f, coDmg, 0f, false, false, false);
                }
            }

            // 3. 侧舷圆锯 / 喷火器 / 局内临时电锯（切碎一切冲到车前 5.4m 内的尸群！）
            bool hasGarageSide = _sim.EquippedSideWeapon != TruckSideWeaponType.None && _sim.TruckSideWeaponLvs[(int)_sim.EquippedSideWeapon] > 0;
            bool hasTempSaw = _tempSideSawTimer > 0f;
            if (hasGarageSide || hasTempSaw)
            {
                _sideWeaponTickCd -= dt * Mathf.Min(2.4f, Stats.TurretFireRateMul);
                if (_sideWeaponTickCd <= 0f)
                {
                    _sideWeaponTickCd = 0.24f;
                    int sLv = hasGarageSide ? Mathf.Max(1, _sim.TruckSideWeaponLvs[(int)_sim.EquippedSideWeapon]) : 2;
                    float sDmg = (26f + sLv * 11f) * Stats.SideWeaponDamageMul * (hasTempSaw ? 1.35f : 1f);
                    bool isFlame = hasGarageSide && _sim.EquippedSideWeapon == TruckSideWeaponType.Flamethrower && !hasTempSaw;
                    float reachZ = isFlame ? 6.6f : 5.2f;
                    float reachX = isFlame ? 0.62f : 0.56f;
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        var z = _zombies[i];
                        if (z.launched || z.distZ > reachZ || z.distZ < -0.5f) continue;
                        if (Mathf.Abs(z.laneX - _truckLaneX) <= reachX)
                        {
                            DamageHighwayZombie(z, sDmg, isCrit: RunMods.superSawStormEvolved || hasTempSaw);
                            ProjectRoad(z.laneX, z.distZ, out Vector2 zp, out _);
                            SpawnHitSparks(zp + new Vector2(0f, 0.25f), isFlame ? new Color(1f, 0.48f, 0.14f, 1f) : new Color(1f, 0.88f, 0.32f, 1f), 3);
                        }
                    }
                    if (isFlame)
                    {
                        SpawnPuff(_truckPos + new Vector2(-0.62f, 0.35f), new Vector2(-0.6f, 4.2f), 0.36f, 0.82f, 0.22f, new Color(1f, 0.46f, 0.12f, 0.86f), additive: true);
                        SpawnPuff(_truckPos + new Vector2( 0.62f, 0.35f), new Vector2( 0.6f, 4.2f), 0.36f, 0.82f, 0.22f, new Color(1f, 0.46f, 0.12f, 0.86f), additive: true);
                    }
                }
            }

            // 4. 车尾地雷改装（公路模式升级为【前抛阔剑跳雷】，定时向前抛炸前方尸潮！）
            if (_sim.EquippedRearGadget == TruckRearGadgetType.ProximityMine && _sim.TruckRearMineLv > 0)
            {
                _rearMineCd -= dt;
                if (_rearMineCd <= 0f)
                {
                    _rearMineCd = Mathf.Max(2.2f, 4.6f - _sim.TruckRearMineLv * 0.4f - RunMods.autoMineLevel * 0.6f);
                    float mDmg = (135f + _sim.TruckRearMineLv * 45f) * (1f + RunMods.autoMineLevel * 0.55f) * dmgMul;
                    SpawnForwardMine(_truckLaneX, 11.5f, mDmg);
                }
            }
        }

        Color GetEvolutionTracerColor(out Color glowCol)
        {
            if (SalvoOverdriveTimer > 0f || ActivePowerTier >= 3)
            {
                glowCol = new Color(1f, 0.36f, 0.78f, 0.88f);
                return new Color(1f, 0.92f, 0.42f, 1f);
            }
            if (ActivePowerTier == 2)
            {
                glowCol = new Color(0.22f, 0.88f, 1f, 0.88f);
                return new Color(0.82f, 0.98f, 1f, 1f);
            }
            if (ActivePowerTier == 1)
            {
                glowCol = new Color(1f, 0.72f, 0.18f, 0.88f);
                return new Color(1f, 0.95f, 0.56f, 1f);
            }
            // 经典高燃亮橙金（对标《末日开炮》超清晰高亮弹道！）
            glowCol = new Color(1f, 0.46f, 0.12f, 0.86f);
            return new Color(1f, 0.86f, 0.44f, 1f);
        }

        void SpawnHighwayProjectile(float laneX, float distZ, float velLaneX, float speedZ, float dmg, float splashZ, bool isExplosive, bool isCrit, bool cryoProc)
        {
            if (_projectiles.Count >= 110) return;
            var go = new GameObject("HwyBullet");
            go.transform.SetParent(_arenaRoot.transform, false);

            Color coreCol = cryoProc ? new Color(0.62f, 0.98f, 1f, 1f) : GetEvolutionTracerColor(out _);
            GetEvolutionTracerColor(out Color glowCol);
            if (cryoProc) glowCol = new Color(0.22f, 0.82f, 1f, 0.90f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = isExplosive ? ForestArt.Get("city_barrel_boom", () => _tracerCoreSprite) : _tracerCoreSprite;
            // 晴日亮背景双通渲染：核心使用 AlphaBlend 保留深赤描边与高饱和弹体，外层辅以克制 Additive 辉光！
            sr.sharedMaterial = GetAlphaSpriteMat();
            sr.color = isExplosive ? Color.white : coreCol;
            sr.sortingOrder = 3260;

            SpriteRenderer glowSr = null;
            if (!isExplosive)
            {
                var gGo = new GameObject("Glow");
                gGo.transform.SetParent(go.transform, false);
                gGo.transform.localScale = new Vector3(1.58f, 1.24f, 1f);
                glowSr = gGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = _tracerCoreSprite;
                glowSr.sharedMaterial = GetAdditiveSpriteMat();
                glowSr.color = new Color(glowCol.r, glowCol.g, glowCol.b, 0.56f);
                glowSr.sortingOrder = 3255;
            }

            _projectiles.Add(new HighwayProjectile
            {
                tr = go.transform,
                sr = sr,
                glowSr = glowSr,
                laneX = laneX,
                distZ = distZ,
                velLaneX = velLaneX,
                speedZ = speedZ,
                dmg = dmg,
                splashRadiusZ = splashZ,
                isExplosive = isExplosive,
                isCrit = isCrit,
                cryoProc = cryoProc,
                life = 1.15f,
            });
        }

        void TickHighwayProjectiles(float dt)
        {
            float thicknessScale = 1f + Mathf.Min(3, ActivePowerTier) * 0.14f;
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                p.life -= dt;
                p.distZ += p.speedZ * dt;
                p.laneX += p.velLaneX * dt;

                if (p.life <= 0f || p.distZ > MaxBulletDistZ || Mathf.Abs(p.laneX) > 1.05f || p.tr == null)
                {
                    if (p.tr != null) KillGo(p.tr.gameObject);
                    _projectiles.RemoveAt(i);
                    continue;
                }

                ProjectRoad(p.laneX, p.distZ, out Vector2 wp, out float sc);
                p.tr.localPosition = new Vector3(wp.x, wp.y + 0.36f * sc, 0f);
                float bScale = (p.isExplosive ? 0.58f : (p.isCrit ? 0.96f : 0.80f)) * sc * thicknessScale;
                p.tr.localScale = p.isExplosive ? Vector3.one * bScale : new Vector3(bScale * 0.62f, bScale * 1.12f, 1f);
                if (p.sr != null) p.sr.sortingOrder = SortOrderForDist(p.distZ, 45);
                if (p.glowSr != null) p.glowSr.sortingOrder = SortOrderForDist(p.distZ, 42);

                bool hit = false;

                // A. 命中可射击红转蓝策略门！
                for (int g = 0; g < _gates.Count; g++)
                {
                    var gate = _gates[g];
                    if (!gate.shootable || gate.triggered) continue;
                    if (Mathf.Abs(p.distZ - gate.distZ) <= 1.25f && Mathf.Abs(p.laneX - gate.laneX) <= gate.halfLaneW)
                    {
                        OnBulletHitGate(gate);
                        hit = true;
                        break;
                    }
                }

                // B. 命中爆破红油桶！
                if (!hit)
                {
                    for (int b = _barrels.Count - 1; b >= 0; b--)
                    {
                        var bar = _barrels[b];
                        if (Mathf.Abs(p.distZ - bar.distZ) <= 1.35f && Mathf.Abs(p.laneX - bar.laneX) <= 0.24f)
                        {
                            bar.hp -= p.dmg;
                            bar.hitFlash = 0.08f;
                            if (bar.hp <= 0f) DetonateHighwayBarrel(b);
                            hit = true;
                            break;
                        }
                    }
                }

                // C. 命中可破坏补给箱！
                if (!hit)
                {
                    for (int c = _crates.Count - 1; c >= 0; c--)
                    {
                        var cr = _crates[c];
                        if (cr.hp <= 0f) continue;
                        if (Mathf.Abs(p.distZ - cr.distZ) <= 1.45f && Mathf.Abs(p.laneX - cr.laneX) <= 0.28f)
                        {
                            DamageHighwayCrate(cr, p.dmg);
                            hit = true;
                            break;
                        }
                    }
                }

                // D. 命中迎面丧尸或区域尸王！
                if (!hit)
                {
                    for (int z = 0; z < _zombies.Count; z++)
                    {
                        var zm = _zombies[z];
                        if (zm.launched || zm.distZ > MaxBulletDistZ + 1.5f) continue;
                        float radX = zm.isBoss ? 0.36f : 0.22f;
                        float radZ = zm.isBoss ? 2.2f : 1.55f;
                        if (Mathf.Abs(p.distZ - zm.distZ) <= radZ && Mathf.Abs(p.laneX - zm.laneX) <= radX)
                        {
                            if (p.isExplosive)
                            {
                                SpawnExplosionBurst(wp, new Color(1f, 0.56f, 0.18f, 1f), 1.05f * sc);
                                DamageZombiesInRoadArea(p.laneX, p.distZ, 0.62f, p.splashRadiusZ, p.dmg, p.isCrit);
                            }
                            else
                            {
                                DamageHighwayZombie(zm, p.dmg, p.isCrit);
                                if (p.cryoProc)
                                {
                                    zm.frozenTimer = 2.4f;
                                    SpawnHitSparks(wp + new Vector2(0f, 0.25f), new Color(0.42f, 0.96f, 1f, 1f), 4);
                                }
                            }
                            hit = true;
                            break;
                        }
                    }
                }

                if (hit)
                {
                    KillGo(p.tr.gameObject);
                    _projectiles.RemoveAt(i);
                }
            }
        }

        void FireHighwayTeslaChain(int maxJumps, float dmg, bool isCrit)
        {
            Vector3 prev = _truckPos + new Vector2(0f, 0.85f);
            int jumps = 0;
            for (int i = 0; i < _zombies.Count && jumps < maxJumps; i++)
            {
                var z = _zombies[i];
                if (z.launched || z.distZ < 0.5f || z.distZ > 24f) continue;
                ProjectRoad(z.laneX, z.distZ, out Vector2 zp, out _);
                Vector3 to = new Vector3(zp.x, zp.y + 0.38f, 0f);
                SpawnLightningBolt(prev, to, new Color(0.32f, 0.95f, 1f, 1f), 0.14f);
                SpawnHitSparks(to, new Color(0.45f, 0.96f, 1f, 1f), 3);
                DamageHighwayZombie(z, dmg, isCrit);
                prev = to;
                jumps++;
            }
        }

        void SpawnLobbedThermobaricGrenade(float targetLaneX, float targetDistZ, float dmg)
        {
            var go = new GameObject("ThermobaricShell");
            go.transform.SetParent(_arenaRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("city_barrel_boom", () => _muzzleStarSprite);
            sr.sortingOrder = 3450;
            go.transform.localScale = Vector3.one * 0.62f;

            var warn = ForestCityVectorVfx.BuildSoftGlowEllipse(_arenaRoot.transform, "GrenadeWarn", 1.15f, 0.58f, new Color(1f, 0.24f, 0.14f, 0.62f), -9430, additive: true);
            ProjectRoad(targetLaneX, targetDistZ, out Vector2 tp, out float sc);
            warn.transform.localPosition = tp;
            warn.transform.localScale = Vector3.one * sc;

            _lobbedGrenades.Add(new LobbedGrenadeFx
            {
                tr = go.transform,
                warnTr = warn.transform,
                startPos = _truckPos + new Vector2(0f, 0.72f),
                targetLaneX = targetLaneX,
                targetDistZ = targetDistZ,
                age = 0f,
                dur = 0.42f,
                dmg = dmg,
                radiusZ = 6.5f,
            });
        }

        void SpawnForwardMine(float laneX, float targetDistZ, float dmg)
        {
            var go = new GameObject("ForwardMine");
            go.transform.SetParent(_arenaRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("mod_rear_mine", () => _muzzleStarSprite);
            sr.sortingOrder = 3200;
            _mines.Add(new HighwayMine
            {
                tr = go.transform,
                sr = sr,
                laneX = laneX,
                distZ = 1.5f,
                targetDistZ = targetDistZ,
                flyT = 0f,
                life = 6f,
                dmg = dmg,
            });
        }

        void SpawnEnemyAcidBolt(float startLaneX, float startDistZ, float targetLaneX, float dmg)
        {
            var go = new GameObject("AcidBolt");
            go.transform.SetParent(_arenaRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _softGlowSprite;
            sr.color = new Color32(138, 255, 76, 255);
            sr.sortingOrder = 3300;
            _acidBolts.Add(new EnemyAcidBolt
            {
                tr = go.transform,
                laneX = startLaneX,
                distZ = startDistZ,
                startDistZ = startDistZ,
                targetLaneX = targetLaneX,
                age = 0f,
                dur = 1.15f,
                dmg = dmg,
            });
        }

        void TickActiveBuffPowers(float dt)
        {
            // 1. 高压磁暴电网主动劈怪
            if (_teslaStormTimer > 0f)
            {
                _teslaZapTick -= dt;
                if (_teslaZapTick <= 0f)
                {
                    _teslaZapTick = 0.24f;
                    FireHighwayTeslaChain(5, 62f * Stats.BeaconPowerMul, isCrit: true);
                }
            }

            // 2. 温压集束雷飞行与三连爆炸
            for (int i = _lobbedGrenades.Count - 1; i >= 0; i--)
            {
                var gr = _lobbedGrenades[i];
                gr.age += dt;
                float u = Mathf.Clamp01(gr.age / gr.dur);
                ProjectRoad(gr.targetLaneX, gr.targetDistZ, out Vector2 targetPos, out float sc);
                Vector2 cur = Vector2.Lerp(gr.startPos, targetPos, u);
                cur.y += Mathf.Sin(u * Mathf.PI) * 2.1f;
                if (gr.tr != null)
                {
                    gr.tr.localPosition = cur;
                    gr.tr.Rotate(0f, 0f, 520f * dt);
                }
                if (gr.warnTr != null) gr.warnTr.localPosition = targetPos;
                if (u >= 1f)
                {
                    SpawnExplosionBurst(targetPos, new Color(1f, 0.42f, 0.14f, 1f), 1.55f * sc);
                    AddTrauma(0.38f, Vector2.up);
                    ForestAudioManager.Play(GameSfx.BarrelExplode, 0.86f, 0.06f, 0.08f);
                    DamageZombiesInRoadArea(gr.targetLaneX, gr.targetDistZ, 0.72f, gr.radiusZ, gr.dmg, isCrit: true);
                    if (gr.tr != null) KillGo(gr.tr.gameObject);
                    if (gr.warnTr != null) KillGo(gr.warnTr.gameObject);
                    _lobbedGrenades.RemoveAt(i);
                }
            }

            // 3. 前抛阔剑跳雷
            for (int i = _mines.Count - 1; i >= 0; i--)
            {
                var m = _mines[i];
                if (m.tr == null) { _mines.RemoveAt(i); continue; }
                m.life -= dt;
                if (m.flyT < 1f)
                {
                    m.flyT = Mathf.Min(1f, m.flyT + dt * 2.4f);
                    m.distZ = Mathf.Lerp(1.5f, m.targetDistZ, m.flyT);
                }
                else
                {
                    m.distZ -= _currentRoadSpeed * 0.7f * dt;
                }
                ProjectRoad(m.laneX, m.distZ, out Vector2 wp, out float sc);
                float hop = m.flyT < 1f ? Mathf.Sin(m.flyT * Mathf.PI) * 1.1f : 0f;
                m.tr.localPosition = new Vector3(wp.x, wp.y + hop, 0f);
                m.tr.localScale = Vector3.one * (0.65f * sc);

                bool detonate = m.flyT >= 1f && HasZombieNear(m.laneX, m.distZ, 0.42f, 2.8f);
                if (detonate || m.life <= 0f || m.distZ < -2f)
                {
                    if (detonate)
                    {
                        SpawnExplosionBurst(wp, new Color(1f, 0.62f, 0.18f, 1f), 1.15f * sc);
                        DamageZombiesInRoadArea(m.laneX, m.distZ, 0.68f, 5.2f, m.dmg, isCrit: true);
                        ForestAudioManager.Play(GameSfx.BarrelExplode, 0.65f, 0.08f, 0.10f);
                    }
                    KillGo(m.tr.gameObject);
                    _mines.RemoveAt(i);
                }
            }

            // 4. 酸液弹飞行与躲避
            for (int i = _acidBolts.Count - 1; i >= 0; i--)
            {
                var ab = _acidBolts[i];
                ab.age += dt;
                float u = Mathf.Clamp01(ab.age / ab.dur);
                float curLane = Mathf.Lerp(ab.laneX, ab.targetLaneX, u);
                float curDist = Mathf.Lerp(ab.startDistZ, 0f, u);
                ProjectRoad(curLane, curDist, out Vector2 wp, out float sc);
                if (ab.tr != null)
                {
                    ab.tr.localPosition = new Vector3(wp.x, wp.y + Mathf.Sin(u * Mathf.PI) * 1.25f, 0f);
                    ab.tr.localScale = Vector3.one * (0.48f * sc);
                }
                if (u >= 1f)
                {
                    SpawnHitSparks(wp, new Color(0.55f, 1f, 0.36f, 1f), 5);
                    if (Mathf.Abs(_truckLaneX - ab.targetLaneX) < 0.34f)
                        DamageTruckArmor(ab.dmg, ignoreZoneDr: false);
                    if (ab.tr != null) KillGo(ab.tr.gameObject);
                    _acidBolts.RemoveAt(i);
                }
            }
        }

        // =====================================================================
        // 伤害结算、受击红闪击退、连杀大字与金库爆发
        // =====================================================================
        void DamageZombiesInRoadArea(float centerLaneX, float centerDistZ, float radLaneX, float radDistZ, float dmg, bool isCrit)
        {
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.launched) continue;
                if (Mathf.Abs(z.laneX - centerLaneX) <= radLaneX && Mathf.Abs(z.distZ - centerDistZ) <= radDistZ)
                    DamageHighwayZombie(z, dmg, isCrit);
            }
        }

        void DamageHighwayZombie(HighwayZombie z, float dmg, bool isCrit)
        {
            if (z == null || z.launched) return;
            if (z.isArmored && !isCrit) dmg *= 0.76f;
            z.hp -= dmg;
            z.hitFlash = 0.13f;
            z.squashTimer = 0.14f;
            z.puppet?.TriggerHitStagger();

            // 爽感击退：命中时丧尸肉眼可见微微后仰回弹！
            if (!z.isBoss)
                z.distZ = Mathf.Min(MaxRoadDist - 1f, z.distZ + (isCrit ? 0.55f : 0.24f));

            ProjectRoad(z.laneX, z.distZ, out Vector2 wp, out float sc);
            SpawnHitSparks(wp + new Vector2(0f, 0.34f * sc), isCrit ? new Color(1f, 0.84f, 0.24f, 1f) : new Color(1f, 0.28f, 0.24f, 1f), isCrit ? 4 : 2);

            Vector3 numPos = new Vector3(
                wp.x + ((float)_rng.NextDouble() - 0.5f) * 0.45f,
                wp.y + (z.isBoss ? 1.15f : 0.65f) * sc,
                0f);
            OnCityDamageNumber?.Invoke(numPos, Mathf.Max(1, Mathf.RoundToInt(dmg)), isCrit);

            if (z.hp <= 0f)
                KillHighwayZombie(z, wp, sc);
        }

        void KillHighwayZombie(HighwayZombie z, Vector2 worldPos, float sc)
        {
            if (z.launched) return;
            z.launched = true;
            z.launchT = 0f;
            z.ragdollPos = worldPos;
            float sideFly = (z.laneX >= _truckLaneX ? 1f : -1f) * (2.6f + (float)_rng.NextDouble() * 2.2f);
            z.ragdollVel = new Vector2(sideFly, 3.8f + (float)_rng.NextDouble() * 1.8f);
            z.ragdollHeight = 0.12f;
            z.ragdollVelZ = z.isBoss ? 4.4f : 5.6f;
            z.ragdollSpinDir = sideFly >= 0f ? -1f : 1f;
            if (z.hpBarRoot != null) z.hpBarRoot.gameObject.SetActive(false);

            TotalKillCount++;
            KillStreak++;
            KillStreakTimer = 4.8f;
            OnKillCountChanged?.Invoke(TotalKillCount, KillStreak);

            // 血雾/爆星爽感反馈
            SpawnPuff(worldPos + new Vector2(0f, 0.28f * sc), new Vector2(0f, 0.8f), 0.52f * sc, 1.15f * sc, 0.24f,
                z.isBoomer ? new Color(0.45f, 1f, 0.34f, 0.88f) : new Color(1f, 0.22f, 0.20f, 0.86f), additive: true);
            ForestAudioManager.PlayCombo(GameSfx.ZombieDeath, 0.54f, 0.04f, 8, 0.92f, 0.045f);

            // 少量散料飞入货斗，保持全程持续获得感！
            if (!z.isBoss && (TotalKillCount % 4 == 0 || z.isArmored || z.isBoomer || z.isCharger))
            {
                SurvRes dropRes = (z.isArmored || z.isCharger) ? SurvRes.Parts : SurvRes.Scrap;
                int amt = Mathf.Max(1, Mathf.RoundToInt((z.isArmored ? 2 : 1) * LootMultiplier));
                SpawnFlyingLootParcel(worldPos, dropRes, amt, 2);
            }

            if (z.isBoomer)
            {
                SpawnExplosionBurst(worldPos, new Color(0.48f, 1f, 0.32f, 1f), 1.15f * sc);
                DamageZombiesInRoadArea(z.laneX, z.distZ, 0.55f, 4.5f, 120f * Stats.TurretDamageMul, isCrit: true);
            }

            if (z.isBoss)
            {
                ClearedPoiCount = 3;
                TriggerHitStop(0.075f);
                AddTrauma(0.68f, Vector2.up);
                SpawnExplosionBurst(worldPos, new Color(1f, 0.62f, 0.16f, 1f), 2.10f);
                ForestAudioManager.Play(GameSfx.BarrelExplode, 1.0f, 0.02f, 0.08f);
                UpdateBossLaneWarningVisual(false, 0f, 0f);

                // 击毙区域尸王：爆发金库物资礼花（蓝图 + 战术芯片 + 英雄勋章 + 城区专属特产 bonusRes）全部飞入货斗！
                int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
                float threatLoot = ForestSurvivalSim.CityThreatLootMuls[Mathf.Clamp(CurrentThreatTier, 0, 2)];
                SpawnFlyingLootParcel(worldPos + new Vector2(-0.4f, 0.2f), CurrentSite.mainRes, Mathf.RoundToInt(CurrentSite.mainMax * 0.85f * threatLoot), 20, 0.00f);
                SpawnFlyingLootParcel(worldPos + new Vector2( 0.4f, 0.2f), CurrentSite.subRes, Mathf.RoundToInt(CurrentSite.subMax * 0.75f * threatLoot), 16, 0.05f);
                SpawnFlyingLootParcel(worldPos + new Vector2(-0.2f, 0.4f), SurvRes.Blueprint, Mathf.Max(1, Mathf.RoundToInt((CurrentSite.blueprintDrop + 1) * threatLoot)), 8, 0.10f);
                SpawnFlyingLootParcel(worldPos + new Vector2( 0.2f, 0.4f), SurvRes.MutantChip, Mathf.Max(1, Mathf.RoundToInt((CurrentSite.chipDrop + 1) * threatLoot)), 8, 0.14f);
                SpawnFlyingLootParcel(worldPos + new Vector2( 0.0f, 0.5f), SurvRes.HeroMedal, Mathf.Max(1, Mathf.RoundToInt((1 + zIdx / 2) * threatLoot)), 6, 0.18f);
                // 修复旧版死字段：兑现城区专属 bonusRes（如 Z3 急救箱、Z4 招募卡）！
                if (CurrentSite.bonusCount > 0 && _rng.Next(100) < CurrentSite.bonusChancePct)
                    SpawnFlyingLootParcel(worldPos + new Vector2(0.0f, 0.7f), CurrentSite.bonusRes, CurrentSite.bonusCount, 4, 0.22f);

                string tierTag = ForestSurvivalSim.CityThreatTierNames[Mathf.Clamp(CurrentThreatTier, 0, 2)];
                BeginVictoryExitRollout($"击毙[{tierTag}]【{CurrentSite.bossName}】！战略金库满载归营！", fullBossClear: true);
            }
            else if (KillStreak == 15 || KillStreak == 30 || KillStreak == 50 || KillStreak == 80 || KillStreak == 120)
            {
                OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.25f), $"{KillStreak} 连杀 · 割草无双!", new Color32(255, 212, 62, 255));
                AddTrauma(0.18f);
            }
        }

        void DamageTruckArmor(float rawDmg, bool ignoreZoneDr)
        {
            if (IsSettling || _wreckCinematicTimer > 0f || _victoryExitTimer > 0f || Stats.IsInvulnerableNow || NitroActiveTimer > 0f || _goldDozerTimer > 0f || ShieldImmuneTimer > 0f)
                return;
            float mul = ignoreZoneDr ? 1f : Stats.DamageTakenMulInOpen;
            float finalDmg = Mathf.Max(2f, rawDmg * mul);
            TruckHp = Mathf.Max(0f, TruckHp - finalDmg);
            _truckHitFlash = 0.16f;
            AddTrauma(0.24f);
            SpawnHitSparks(_truckPos + new Vector2(0f, 0.30f), new Color(1f, 0.36f, 0.24f, 1f), 5);

            if (TruckHp <= 0f && !IsSettling && _wreckCinematicTimer <= 0f)
            {
                _wreckCinematicTimer = 1.05f;
                _wreckBlastStep = 0;
                _toonTruckRig?.SetWreckedCharred(true);
                SpawnExplosionBurst(_truckPos + new Vector2(0f, 0.22f), new Color(1f, 0.40f, 0.14f, 1f), 1.40f);
                AddTrauma(0.76f);
                ForestAudioManager.Play(GameSfx.BarrelExplode, 1.0f, 0.02f, 0.10f);
                OnCityToast?.Invoke("★ 战车装甲归零损毁！紧急弃车撤离...");
            }
        }

        HighwayZombie FindClosestFrontZombie(float laneX, float maxLaneDiff)
        {
            HighwayZombie best = null;
            float bestZ = 28f;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.launched || z.distZ < 0.8f || z.distZ > bestZ) continue;
                if (Mathf.Abs(z.laneX - laneX) <= maxLaneDiff)
                {
                    bestZ = z.distZ;
                    best = z;
                }
            }
            return best;
        }

        bool HasZombieNear(float laneX, float distZ, float radX, float radZ)
        {
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.launched) continue;
                if (Mathf.Abs(z.laneX - laneX) <= radX && Mathf.Abs(z.distZ - distZ) <= radZ)
                    return true;
            }
            return false;
        }

        void RecordGain(SurvRes r, int amt)
        {
            if (amt <= 0) return;
            SessionGains[r] = (SessionGains.TryGetValue(r, out int cur) ? cur : 0) + amt;
            OnStreetPickup?.Invoke(r, amt);
        }
    }
}
