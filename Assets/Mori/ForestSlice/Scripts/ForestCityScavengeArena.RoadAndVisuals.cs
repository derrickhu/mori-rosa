using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    public sealed partial class ForestCityScavengeArena
    {
        static Texture2D _highwayStripesTex;
        static Material _additiveSpriteMat;
        static Material _alphaSpriteMat;

        float TruckScreenY => -_currentCamOrtho * 0.54f;
        float HorizonScreenY => _currentCamOrtho * 0.94f;

        float GetSafeCamAspect()
        {
            float a = _cam != null ? _cam.aspect : (9f / 16f);
            if (float.IsNaN(a) || float.IsInfinity(a) || a < 0.35f) a = 9f / 16f;
            return Mathf.Clamp(a, 0.42f, 1.0f);
        }

        float ComputeHighwayOrthoSize()
        {
            float aspect = GetSafeCamAspect();
            return Mathf.Clamp(TargetVisibleWorldWidth / (2f * aspect), 5.6f, 8.2f);
        }

        public Vector2 GetCameraHalfExtentsWorld()
        {
            float ortho = _cam != null ? _cam.orthographicSize : _currentCamOrtho;
            return new Vector2(ortho * GetSafeCamAspect(), ortho);
        }

        /// <summary>
        /// 统一 2.5D 透视公路投影：将逻辑车道坐标 (laneX ∈ [-1,+1], distZ ∈ [-6..MaxRoadDist])
        /// 精确映射为带近大远小透视汇聚的屏幕世界坐标与实体缩放。
        /// </summary>
        void ProjectRoad(float laneX, float distZ, out Vector2 worldPos, out float scale)
        {
            float u = Mathf.Clamp(distZ / MaxRoadDist, -0.38f, 1.32f);
            float persp = 1f / (1f + PerspFocalK * Mathf.Max(-0.44f, u));
            float perspFar = 1f / (1f + PerspFocalK);
            float t = (1f - persp) / (1f - perspFar);

            float y = Mathf.LerpUnclamped(TruckScreenY, HorizonScreenY, t);
            float halfW = Mathf.LerpUnclamped(RoadNearHalfW, RoadFarHalfW, t);
            worldPos = new Vector2(laneX * halfW, y);
            scale = Mathf.Lerp(1.16f, 0.52f, Mathf.Clamp01(t));
        }

        int SortOrderForDist(float distZ, int bias = 0)
        {
            return Mathf.RoundToInt((MaxRoadDist - distZ) * 80f) + bias;
        }

        void UpdateHighwayCamera(float dt)
        {
            if (_cam == null) return;
            float wantOrtho = ComputeHighwayOrthoSize();
            if (Mathf.Abs(wantOrtho - _currentCamOrtho) > 0.01f)
            {
                _currentCamOrtho = wantOrtho;
                _cam.orthographicSize = _currentCamOrtho;
                RebuildRoadStripGeometry();
            }

            _camTrauma = Mathf.Max(0f, _camTrauma - dt * 2.1f);
            _camKickOffset = Vector2.Lerp(_camKickOffset, Vector2.zero, Mathf.Min(1f, dt * 15f));
            float shakePow = _camTrauma * _camTrauma;
            float nx = (Mathf.PerlinNoise(Time.time * 32f, 1.7f) * 2f - 1f) * 0.40f * shakePow;
            float ny = (Mathf.PerlinNoise(5.3f, Time.time * 32f) * 2f - 1f) * 0.40f * shakePow;
            _cam.transform.position = new Vector3(nx + _camKickOffset.x, ny + _camKickOffset.y, -20f);

            // 氮气速度线与残血红警联动
            if (_nitroSpeedLinesMr != null)
            {
                bool showLines = NitroActiveTimer > 0f || _goldDozerTimer > 0f || _victoryExitTimer > 0f;
                if (_nitroSpeedLinesMr.gameObject.activeSelf != showLines)
                    _nitroSpeedLinesMr.gameObject.SetActive(showLines);
                if (showLines)
                {
                    float s = (_currentCamOrtho / 6.0f) * (0.98f + Mathf.Abs(Mathf.Sin(Time.time * 28f)) * 0.08f);
                    _nitroSpeedLinesMr.transform.localScale = new Vector3(s, s, 1f);
                    if (_nitroSpeedLinesMr.sharedMaterial != null)
                        _nitroSpeedLinesMr.sharedMaterial.color = new Color(1f, 0.95f, 0.80f, 0.58f);
                }
            }
        }

        void AddTrauma(float amount, Vector2 kickDir = default)
        {
            _camTrauma = Mathf.Clamp01(_camTrauma + amount);
            if (kickDir.sqrMagnitude > 0.001f)
                _camKickOffset += kickDir.normalized * (amount * 0.24f);
        }

        void TriggerHitStop(float seconds)
        {
            if (seconds > _hitStopTimer) _hitStopTimer = seconds;
        }

        // =====================================================================
        // 构建 5 大城区差异化 2.5D 透视高架公路 + 两侧护栏 + 疾驰废土街景 + 3D 追尾战车
        // =====================================================================
        void BuildHighwayWorld()
        {
            EnsureHelperSprites();
            if (_arenaRoot == null)
                _arenaRoot = new GameObject("ZombieCityScavengeArena");
            _arenaRoot.SetActive(true);
            ClearArenaObjects();

            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            BuildHighwayDeckAndBorders(zIdx);
            BuildRoadsideSceneryPool(zIdx);
            BuildBossWarningStrip();
            BuildModularPlayerTruck();
        }

        static void GetZoneRoadPalette(
            int zoneIdx,
            out Color abyssNear,
            out Color abyssFar,
            out Color roadNear,
            out Color roadFar,
            out Color curbCol,
            out Color stripeCol)
        {
            switch (zoneIdx)
            {
                case 0: // 盘山公路加油站：晴朗暖岩崖谷 + 冷灰清透柏油 + 醒目公路黄线
                    abyssNear = new Color32(62, 58, 56, 255);
                    abyssFar = new Color32(34, 38, 46, 255);
                    roadNear = new Color32(126, 134, 146, 255);
                    roadFar = new Color32(66, 74, 88, 255);
                    curbCol = new Color32(212, 184, 132, 255);
                    stripeCol = new Color32(255, 218, 92, 242);
                    break;
                case 1: // 旧城霓虹商业大道：深城暮青背景 + 干练都市柏油 + 亮白快车道线
                    abyssNear = new Color32(46, 56, 74, 255);
                    abyssFar = new Color32(28, 36, 54, 255);
                    roadNear = new Color32(98, 108, 124, 255);
                    roadFar = new Color32(50, 58, 76, 255);
                    curbCol = new Color32(158, 170, 186, 255);
                    stripeCol = new Color32(236, 244, 255, 232);
                    break;
                case 2: // 重工高架立交桥：工业峡谷 + 深蓝钢桥面 + 警戒橙黄护栏
                    abyssNear = new Color32(54, 58, 68, 255);
                    abyssFar = new Color32(34, 38, 48, 255);
                    roadNear = new Color32(94, 102, 116, 255);
                    roadFar = new Color32(48, 54, 66, 255);
                    curbCol = new Color32(226, 152, 68, 255);
                    stripeCol = new Color32(255, 198, 72, 236);
                    break;
                case 3: // 生化封锁高架：防疫幽绿远雾 + 深青柏油 + 警示柠檬黄线
                    abyssNear = new Color32(38, 62, 60, 255);
                    abyssFar = new Color32(22, 42, 44, 255);
                    roadNear = new Color32(90, 110, 114, 255);
                    roadFar = new Color32(44, 62, 68, 255);
                    curbCol = new Color32(196, 198, 92, 255);
                    stripeCol = new Color32(228, 248, 106, 236);
                    break;
                default: // 军方防卫大道：焦土要塞深灰 + 装甲混凝土道面 + 高对比红白战备线
                    abyssNear = new Color32(60, 52, 52, 255);
                    abyssFar = new Color32(36, 30, 34, 255);
                    roadNear = new Color32(102, 104, 112, 255);
                    roadFar = new Color32(52, 54, 64, 255);
                    curbCol = new Color32(174, 166, 154, 255);
                    stripeCol = new Color32(255, 236, 214, 236);
                    break;
            }
        }

        void BuildHighwayDeckAndBorders(int zoneIdx)
        {
            GetZoneRoadPalette(zoneIdx, out Color abyssNear, out Color abyssFar, out Color roadNear, out Color roadFar, out Color curbCol, out Color stripeCol);

            // 1. 桥外两侧深谷/废城底色（衬托高架桥立体纵深，绝不空泛！）
            var bgGo = new GameObject("HighwayAbyssBackdrop");
            bgGo.transform.SetParent(_arenaRoot.transform, false);
            var bgMf = bgGo.AddComponent<MeshFilter>();
            var bgMr = bgGo.AddComponent<MeshRenderer>();
            bgMr.sharedMaterial = ForestCityVectorVfx.GetSolidMaterial();
            bgMr.sortingOrder = -10000;
            var bgMesh = new Mesh { name = "HighwayAbyssMesh" };
            bgMesh.vertices = new[]
            {
                new Vector3(-10f, -12f, 0f),
                new Vector3(-10f,  12f, 0f),
                new Vector3( 10f,  12f, 0f),
                new Vector3( 10f, -12f, 0f),
            };
            bgMesh.colors = new[] { abyssNear, abyssFar, abyssFar, abyssNear };
            bgMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            bgMf.sharedMesh = bgMesh;

            // 2. 24 段细分 2.5D 透视柏油桥面（UV 按线性 distZ 排布，自带真透视近快远慢！）
            var deckGo = new GameObject("PerspectiveHighwayDeck");
            deckGo.transform.SetParent(_arenaRoot.transform, false);
            var deckMf = deckGo.AddComponent<MeshFilter>();
            _roadDeckMr = deckGo.AddComponent<MeshRenderer>();
            Texture2D asphaltTex = Resources.Load<Texture2D>("ForestArt/city_asphalt_tile") ?? Texture2D.whiteTexture;
            if (asphaltTex != null) asphaltTex.wrapMode = TextureWrapMode.Repeat;
            _roadDeckMat = new Material(Shader.Find("Sprites/Default"))
            {
                name = "HighwayAsphaltMat",
                mainTexture = asphaltTex,
            };
            _roadDeckMr.sharedMaterial = _roadDeckMat;
            _roadDeckMr.sortingOrder = -9600;
            _roadDeckMesh = new Mesh { name = "HighwayDeckMesh" };
            deckMf.sharedMesh = _roadDeckMesh;

            // 3. 道路中央虚线 + 两侧边缘标线 + 立体护栏护墙细分带
            EnsureHighwayStripesTexture();
            var dashGo = new GameObject("PerspectiveHighwayStripes");
            dashGo.transform.SetParent(_arenaRoot.transform, false);
            var dashMf = dashGo.AddComponent<MeshFilter>();
            _laneDashMr = dashGo.AddComponent<MeshRenderer>();
            _laneDashMat = new Material(Shader.Find("Sprites/Default"))
            {
                name = "HighwayStripesMat",
                mainTexture = _highwayStripesTex,
            };
            _laneDashMr.sharedMaterial = _laneDashMat;
            _laneDashMr.sortingOrder = -9540;
            _laneDashMesh = new Mesh { name = "HighwayStripesMesh" };
            dashMf.sharedMesh = _laneDashMesh;

            // 4. 桥边立体护栏条（固定左右粗墨线护栏带 + 滚动立柱）
            BuildBridgeGuardrailsAndCurbs(curbCol);

            RebuildRoadStripGeometry();

            // 5. 相机大气柔光雾层 + 氮气速度线 + 低血量警戒遮罩
            if (_cam != null)
            {
                _atmosphereOverlayGo = ForestCityVectorVfx.BuildCameraAtmosphereOverlay(_cam.transform, zoneIdx).gameObject;
                _nitroSpeedLinesMr = ForestCityVectorVfx.BuildNitroSpeedLines(_cam.transform);
                if (_nitroSpeedLinesMr != null) _nitroSpeedLinesMr.gameObject.SetActive(false);
                _lowHpVignetteMr = ForestCityVectorVfx.BuildLowHpDangerOverlay(_cam.transform);
                if (_lowHpVignetteMr != null) _lowHpVignetteMr.gameObject.SetActive(false);
            }
        }

        void BuildBridgeGuardrailsAndCurbs(Color curbCol)
        {
            // 左右各 14 根高速疾驰的深钢护栏立柱（紧贴黄线外缘，干净利落制造 60km/h 速度感！）
            _guardrailPosts.Clear();
            Sprite postSp = _whiteQuadSprite;
            Color postSteel = new Color32(42, 50, 64, 245);
            Color postRim = new Color(curbCol.r * 0.72f, curbCol.g * 0.72f, curbCol.b * 0.72f, 240f / 255f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 14; i++)
                {
                    var go = new GameObject("RailPost_" + (side < 0 ? "L_" : "R_") + i);
                    go.transform.SetParent(_arenaRoot.transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = postSp;
                    sr.color = i % 2 == 0 ? postSteel : postRim;
                    sr.sortingOrder = -9525;
                    _guardrailPosts.Add(go.transform);
                }
            }
        }

        void RebuildRoadStripGeometry()
        {
            if (_roadDeckMesh == null || _laneDashMesh == null) return;
            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            GetZoneRoadPalette(zIdx, out _, out _, out Color roadNear, out Color roadFar, out Color curbCol, out Color stripeCol);

            const int segs = 28;
            // A. 主桥面（从屏底外一直贯通到屏顶外，16:9 与 19.5:9 全面屏 100% 无断边！）
            var dVerts = new Vector3[(segs + 1) * 2];
            var dUvs = new Vector2[(segs + 1) * 2];
            var dCols = new Color[(segs + 1) * 2];
            var dTris = new int[segs * 6];

            // B. 标线与双边护栏带（中央虚线 + 左/右肩线）
            var sVerts = new Vector3[(segs + 1) * 2];
            var sUvs = new Vector2[(segs + 1) * 2];
            var sCols = new Color[(segs + 1) * 2];
            var sTris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float frac = i / (float)segs;
                float distZ = Mathf.Lerp(-12.5f, MaxRoadDist + 10.5f, frac);
                ProjectRoad(-1.08f, distZ, out Vector2 leftW, out _);
                ProjectRoad( 1.08f, distZ, out Vector2 rightW, out _);
                float fogT = Mathf.Clamp01(distZ / MaxRoadDist);
                float fogCurve = Mathf.Pow(fogT, 1.35f);
                Color rc = Color.Lerp(roadNear, roadFar, fogCurve);

                int vi = i * 2;
                dVerts[vi] = new Vector3(leftW.x, leftW.y, 0f);
                dVerts[vi + 1] = new Vector3(rightW.x, rightW.y, 0f);
                float vCoord = distZ * 0.22f;
                dUvs[vi] = new Vector2(0f, vCoord);
                dUvs[vi + 1] = new Vector2(2.4f, vCoord);
                dCols[vi] = rc;
                dCols[vi + 1] = rc;

                ProjectRoad(-1.05f, distZ, out Vector2 sL, out _);
                ProjectRoad( 1.05f, distZ, out Vector2 sR, out _);
                sVerts[vi] = new Vector3(sL.x, sL.y, 0f);
                sVerts[vi + 1] = new Vector3(sR.x, sR.y, 0f);
                sUvs[vi] = new Vector2(0f, distZ * 0.26f);
                sUvs[vi + 1] = new Vector2(1f, distZ * 0.26f);
                Color sc = Color.Lerp(stripeCol, new Color(stripeCol.r, stripeCol.g, stripeCol.b, stripeCol.a * 0.42f), fogCurve);
                sCols[vi] = sc;
                sCols[vi + 1] = sc;

                if (i < segs)
                {
                    int ti = i * 6;
                    dTris[ti] = vi; dTris[ti + 1] = vi + 2; dTris[ti + 2] = vi + 3;
                    dTris[ti + 3] = vi; dTris[ti + 4] = vi + 3; dTris[ti + 5] = vi + 1;
                    sTris[ti] = vi; sTris[ti + 1] = vi + 2; sTris[ti + 2] = vi + 3;
                    sTris[ti + 3] = vi; sTris[ti + 4] = vi + 3; sTris[ti + 5] = vi + 1;
                }
            }

            _roadDeckMesh.Clear();
            _roadDeckMesh.vertices = dVerts;
            _roadDeckMesh.uv = dUvs;
            _roadDeckMesh.colors = dCols;
            _roadDeckMesh.triangles = dTris;
            _roadDeckMesh.RecalculateBounds();

            _laneDashMesh.Clear();
            _laneDashMesh.vertices = sVerts;
            _laneDashMesh.uv = sUvs;
            _laneDashMesh.colors = sCols;
            _laneDashMesh.triangles = sTris;
            _laneDashMesh.RecalculateBounds();
        }

        void BuildRoadsideSceneryPool(int zoneIdx)
        {
            _roadsideProps.Clear();
            string[] propKeys = zoneIdx == 0
                ? new[] { "city_prop_streetlight", "city_prop_ruin_wall", "city_prop_taxi_wreck", "city_prop_dumpster_barrier" }
                : (zoneIdx == 1
                    ? new[] { "city_prop_streetlight", "city_prop_ruin_wall", "city_prop_police_wreck", "city_prop_neon_fountain" }
                    : (zoneIdx == 2
                        ? new[] { "city_prop_cargo_container", "city_prop_streetlight", "city_prop_tanker_wreck", "city_prop_ruin_wall" }
                        : (zoneIdx == 3
                            ? new[] { "city_prop_med_tent", "city_prop_streetlight", "city_prop_cargo_container", "city_prop_ruin_wall" }
                            : new[] { "city_prop_mil_radar", "city_prop_cargo_container", "city_prop_police_wreck", "city_prop_ruin_wall" })));

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 8; i++)
                {
                    string key = propKeys[(i + (side > 0 ? 1 : 0)) % propKeys.Length];
                    var go = new GameObject("SideProp_" + (side < 0 ? "L_" : "R_") + i);
                    go.transform.SetParent(_arenaRoot.transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ForestArt.Get(key, () => ForestPlaceholderArt.Stump(0));
                    sr.flipX = (side > 0 && key.Contains("streetlight"));
                    float z = (i / 8f) * (MaxRoadDist + 5f) - 2f;
                    bool isLamp = key.Contains("streetlight");
                    _roadsideProps.Add(new RoadsidePropSlot
                    {
                        tr = go.transform,
                        sr = sr,
                        side = side,
                        laneOff = isLamp ? 1.09f : 1.18f,
                        distZ = z,
                        baseScale = isLamp ? 0.96f : 1.12f,
                    });
                }
            }
        }

        void BuildBossWarningStrip()
        {
            var go = new GameObject("BossLaneSlamWarning");
            go.transform.SetParent(_arenaRoot.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            _bossWarnStripMr = go.AddComponent<MeshRenderer>();
            _bossWarnStripMat = new Material(ForestCityVectorVfx.GetSolidMaterial()) { name = "BossLaneWarnMat" };
            _bossWarnStripMr.sharedMaterial = _bossWarnStripMat;
            _bossWarnStripMr.sortingOrder = -9460;
            mf.sharedMesh = new Mesh { name = "BossLaneWarnMesh" };
            go.SetActive(false);
        }

        void UpdateBossLaneWarningVisual(bool active, float laneCenterX, float progress01)
        {
            if (_bossWarnStripMr == null) return;
            if (!active)
            {
                if (_bossWarnStripMr.gameObject.activeSelf) _bossWarnStripMr.gameObject.SetActive(false);
                return;
            }
            if (!_bossWarnStripMr.gameObject.activeSelf) _bossWarnStripMr.gameObject.SetActive(true);
            var mf = _bossWarnStripMr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            float l0 = laneCenterX - 0.48f;
            float l1 = laneCenterX + 0.48f;
            ProjectRoad(l0, -1.5f, out Vector2 bl, out _);
            ProjectRoad(l1, -1.5f, out Vector2 br, out _);
            ProjectRoad(l0, 22.0f, out Vector2 tl, out _);
            ProjectRoad(l1, 22.0f, out Vector2 tr, out _);

            float blink = 0.42f + 0.36f * Mathf.Abs(Mathf.Sin(Time.time * 18f)) + progress01 * 0.18f;
            Color cNear = new Color(1f, 0.18f, 0.16f, Mathf.Clamp01(blink));
            Color cFar = new Color(1f, 0.24f, 0.14f, Mathf.Clamp01(blink * 0.45f));

            Mesh m = mf.sharedMesh;
            m.vertices = new[] { (Vector3)bl, (Vector3)tl, (Vector3)tr, (Vector3)br };
            m.colors = new[] { cNear, cFar, cFar, cNear };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
        }

        void UpdateRoadScrollingVisuals(float dt)
        {
            // 1. 滚动透视公路 UV
            if (_roadDeckMat != null)
                _roadDeckMat.mainTextureOffset = new Vector2(0f, _roadScrollDist * 0.22f);
            if (_laneDashMat != null)
                _laneDashMat.mainTextureOffset = new Vector2(0f, _roadScrollDist * 0.26f);

            // 2. 滚动左右钢护栏立柱
            const float postSpan = 42f;
            int perSide = _guardrailPosts.Count / 2;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                for (int i = 0; i < perSide; i++)
                {
                    Transform tr = _guardrailPosts[sideIdx * perSide + i];
                    if (tr == null) continue;
                    float baseZ = (i / (float)perSide) * postSpan;
                    float z = Mathf.Repeat(baseZ - _roadScrollDist, postSpan) - 4.5f;
                    ProjectRoad(side * 1.09f, z, out Vector2 wp, out float sc);
                    tr.localPosition = new Vector3(wp.x, wp.y + 0.14f * sc, 0f);
                    tr.localScale = new Vector3(0.09f * sc, 0.36f * sc, 1f);
                }
            }

            // 3. 滚动路边废土残垣与路灯剪影（营造高速飞驰纵深感）
            for (int i = 0; i < _roadsideProps.Count; i++)
            {
                var p = _roadsideProps[i];
                if (p.tr == null) continue;
                p.distZ -= _currentRoadSpeed * dt;
                if (p.distZ < -5.5f)
                    p.distZ += MaxRoadDist + 7.5f;
                ProjectRoad(p.side * p.laneOff, p.distZ, out Vector2 wp, out float sc);
                p.tr.localPosition = new Vector3(wp.x, wp.y, 0f);
                p.tr.localScale = Vector3.one * (p.baseScale * sc);
                if (p.sr != null)
                {
                    float fade = Mathf.Clamp01((MaxRoadDist + 0.5f - p.distZ) / 6f);
                    float dim = Mathf.Lerp(0.86f, 0.42f, Mathf.Clamp01(p.distZ / MaxRoadDist));
                    p.sr.color = new Color(dim, dim * 1.02f, dim * 1.08f, fade * 0.92f);
                    p.sr.sortingOrder = SortOrderForDist(p.distZ, -40);
                }
            }
        }

        // =====================================================================
        // 3D 追尾武装战车构建与帧同步
        // =====================================================================
        void BuildModularPlayerTruck()
        {
            _truckRoot = new GameObject("PlayerWarTruck").transform;
            _truckRoot.SetParent(_arenaRoot.transform, false);

            _toonTruckRig?.Cleanup();
            _toonTruckRig = new ForestCityToonTruckRig();
            _toonTruckRig.ApplyPaintSkin(_sim.SelectedTruckPaint);
            int truckVisTier = _sim.TotalTruckModLevel >= 24 ? 3 : (_sim.TotalTruckModLevel >= 16 ? 2 : (_sim.TotalTruckModLevel >= 8 ? 1 : 0));
            _toonTruckRig.Build(
                _arenaRoot.transform,
                truckVisTier,
                _sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam],
                _sim.EquippedTurret,
                _sim.EquippedSideWeapon);
            // 激活 41° 公路追尾英雄大特写视角！
            _toonTruckRig.SetHighwayChaseMode(true, displayScale: 1.24f);
            RecomputeTruckPowerTierVisuals();

            // 枪口高燃十字火光（挂在战车前方枪口位）
            var mfGo = new GameObject("TruckMuzzleFlash");
            mfGo.transform.SetParent(_arenaRoot.transform, false);
            _muzzleFlashTr = mfGo.transform;
            _muzzleFlashSr = mfGo.AddComponent<SpriteRenderer>();
            _muzzleFlashSr.sprite = _muzzleStarSprite;
            _muzzleFlashSr.sharedMaterial = GetAdditiveSpriteMat();
            _muzzleFlashSr.color = new Color(1f, 0.88f, 0.36f, 1f);
            mfGo.SetActive(false);

            // 车头氮气/金铲破风流线
            var nwGo = new GameObject("TruckNitroWind");
            nwGo.transform.SetParent(_arenaRoot.transform, false);
            _nitroWindPivotTr = nwGo.transform;
            _nitroWindSr = nwGo.AddComponent<SpriteRenderer>();
            _nitroWindSr.sprite = ForestArt.Get("vfx_nitro_wind", () => _muzzleStarSprite);
            _nitroWindSr.sharedMaterial = GetAdditiveSpriteMat();
            nwGo.SetActive(false);

            // 车尾双喷氮气烈焰
            var nfGo = new GameObject("TruckNitroFlame");
            nfGo.transform.SetParent(_arenaRoot.transform, false);
            _nitroFlamePivotTr = nfGo.transform;
            _nitroFlameSr = nfGo.AddComponent<SpriteRenderer>();
            _nitroFlameSr.sprite = ForestArt.Get("vfx_nitro_flame", () => _muzzleStarSprite);
            _nitroFlameSr.sharedMaterial = GetAdditiveSpriteMat();
            nfGo.SetActive(false);

            // 车底紧凑实景装甲血条（受损时立即显示在车尾正下方）
            var hpRoot = new GameObject("TruckWorldHpBar");
            hpRoot.transform.SetParent(_arenaRoot.transform, false);
            _truckWorldHpRoot = hpRoot.transform;
            var bgSr = hpRoot.AddComponent<SpriteRenderer>();
            bgSr.sprite = _whiteQuadSprite;
            bgSr.color = new Color(0.08f, 0.11f, 0.18f, 0.90f);
            bgSr.sortingOrder = 3200;
            hpRoot.transform.localScale = new Vector3(1.34f, 0.16f, 1f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(hpRoot.transform, false);
            _truckWorldHpFillTr = fillGo.transform;
            _truckWorldHpFillTr.localPosition = new Vector3(-0.47f, 0f, 0f);
            _truckWorldHpFillSr = fillGo.AddComponent<SpriteRenderer>();
            _truckWorldHpFillSr.sprite = _whiteQuadSprite;
            _truckWorldHpFillSr.color = new Color32(72, 232, 118, 255);
            _truckWorldHpFillSr.sortingOrder = 3202;
            _truckWorldHpInnerW = 0.94f;
            hpRoot.SetActive(false);
        }

        int ActiveCargoLayerCount()
        {
            float ratio = MaxCargo > 0 ? CurrentCargo / (float)MaxCargo : 0f;
            return Mathf.Clamp(Mathf.CeilToInt(ratio * 7f - 0.02f), 0, 7);
        }

        void SyncTruckVisual(float dt)
        {
            if (_truckRoot == null) return;
            if (_turretRecoil > 0f) _turretRecoil = Mathf.Max(0f, _turretRecoil - dt * 10f);
            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= dt;
                if (_muzzleFlashTimer <= 0f && _muzzleFlashTr != null)
                    _muzzleFlashTr.gameObject.SetActive(false);
            }
            if (_truckHitFlash > 0f) _truckHitFlash = Mathf.Max(0f, _truckHitFlash - dt);

            _truckRoot.localPosition = new Vector3(_truckPos.x, _truckPos.y, 0f);
            int baseSort = SortOrderForDist(0f, 30);

            _toonTruckRig?.SyncHighwayFrame(
                dt,
                _truckPos,
                _truckLateralVel * 3.8f,
                _currentRoadSpeed * 0.42f,
                _lastTurretAimWorldPos,
                _turretRecoil,
                ActiveCargoLayerCount(),
                baseSort,
                hitFlash: _truckHitFlash > 0f,
                goldDozer: _goldDozerTimer > 0f,
                shieldOn: ShieldImmuneTimer > 0f,
                nitroOn: NitroActiveTimer > 0f || SalvoOverdriveTimer > 0f,
                teslaOn: _teslaStormTimer > 0f);

            if (_muzzleFlashTr != null && _muzzleFlashTr.gameObject.activeSelf)
            {
                _muzzleFlashTr.localPosition = new Vector3(_truckPos.x, _truckPos.y + 0.94f, 0f);
                _muzzleFlashSr.sortingOrder = baseSort + 22;
            }

            bool boostVis = NitroActiveTimer > 0f || _goldDozerTimer > 0f;
            if (_nitroWindPivotTr != null)
            {
                _nitroWindPivotTr.gameObject.SetActive(boostVis);
                if (boostVis)
                {
                    _nitroWindPivotTr.localPosition = new Vector3(_truckPos.x, _truckPos.y + 1.02f, 0f);
                    _nitroWindPivotTr.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    float wp = 0.88f + Mathf.Abs(Mathf.Sin(Time.time * 28f)) * 0.16f;
                    _nitroWindPivotTr.localScale = new Vector3(wp * 0.92f, wp * 0.78f, 1f);
                    _nitroWindSr.color = _goldDozerTimer > 0f
                        ? new Color(1f, 0.86f, 0.24f, 0.88f)
                        : new Color(0.76f, 0.96f, 1f, 0.82f);
                    _nitroWindSr.sortingOrder = baseSort + 24;
                }
            }

            if (_nitroFlamePivotTr != null)
            {
                bool showFlame = NitroActiveTimer > 0f || _victoryExitTimer > 0f;
                _nitroFlamePivotTr.gameObject.SetActive(showFlame);
                if (showFlame)
                {
                    _nitroFlamePivotTr.localPosition = new Vector3(_truckPos.x, _truckPos.y - 0.92f, 0f);
                    _nitroFlamePivotTr.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    float fp = 0.82f + Mathf.Abs(Mathf.Sin(Time.time * 34f)) * 0.26f;
                    _nitroFlamePivotTr.localScale = new Vector3(fp * 1.15f, 0.72f, 1f);
                    _nitroFlameSr.sortingOrder = baseSort + 12;
                }
            }

            // 轮胎高速尘烟
            _dustTick -= dt;
            if (_dustTick <= 0f)
            {
                _dustTick = boostVis ? 0.055f : 0.11f;
                float sideOff = (_rng.Next(0, 2) == 0 ? -0.46f : 0.46f);
                Color dustCol = boostVis ? new Color(1f, 0.68f, 0.28f, 0.56f) : new Color(0.84f, 0.86f, 0.90f, 0.34f);
                SpawnPuff(_truckPos + new Vector2(sideOff, -0.78f), new Vector2(sideOff * 0.4f, -3.2f), 0.22f, 0.52f, 0.26f, dustCol);
            }

            // 车底紧凑装甲血条 + 危急低血量红警
            float hpRatio = MaxTruckHp > 0f ? Mathf.Clamp01(TruckHp / MaxTruckHp) : 0f;
            if (_truckWorldHpRoot != null)
            {
                bool showHp = hpRatio < 0.985f && _wreckCinematicTimer <= 0f;
                if (_truckWorldHpRoot.gameObject.activeSelf != showHp)
                    _truckWorldHpRoot.gameObject.SetActive(showHp);
                if (showHp)
                {
                    _truckWorldHpRoot.localPosition = new Vector3(_truckPos.x, _truckPos.y - 0.96f, 0f);
                    _truckWorldHpFillTr.localScale = new Vector3(_truckWorldHpInnerW * hpRatio, 0.62f, 1f);
                    _truckWorldHpFillTr.localPosition = new Vector3(-0.47f + (_truckWorldHpInnerW * hpRatio) * 0.5f, 0f, 0f);
                    _truckWorldHpFillSr.color = hpRatio > 0.55f ? new Color32(72, 232, 118, 255)
                        : (hpRatio > 0.30f ? new Color32(252, 186, 48, 255) : new Color32(246, 68, 72, 255));
                }
            }

            if (_lowHpVignetteMr != null)
            {
                bool lowHp = hpRatio < 0.35f && _wreckCinematicTimer <= 0f;
                if (_lowHpVignetteMr.gameObject.activeSelf != lowHp)
                    _lowHpVignetteMr.gameObject.SetActive(lowHp);
                if (lowHp && _lowHpVignetteMr.sharedMaterial != null)
                {
                    float pulse = 0.26f + Mathf.Abs(Mathf.Sin(Time.time * 7.5f)) * 0.34f;
                    _lowHpVignetteMr.sharedMaterial.color = new Color(1f, 0.16f, 0.14f, pulse);
                }
            }
        }

        // =====================================================================
        // 双通高亮特效池（爆星、火球、电弧、冲击波、飞入货斗包裹）
        // =====================================================================
        void SpawnExplosionBurst(Vector2 pos, Color tint, float scale)
        {
            var frames = new[]
            {
                ForestArt.Get("vfx_comic_boom_0", () => _muzzleStarSprite),
                ForestArt.Get("vfx_comic_boom_1", () => _muzzleStarSprite),
                ForestArt.Get("vfx_comic_boom_2", () => _muzzleStarSprite),
                ForestArt.Get("vfx_comic_boom_3", () => _muzzleStarSprite),
            };
            var go = new GameObject("ComicBoomFx");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = Vector3.one * (scale * 0.68f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.color = tint;
            sr.sortingOrder = 3400;
            _flipbookFx.Add(new ComicFlipbookFx
            {
                tr = go.transform,
                sr = sr,
                frames = frames,
                age = 0f,
                dur = 0.32f,
                startScale = scale * 0.72f,
                endScale = scale * 1.48f,
            });
            SpawnShockwaveRing(pos, tint, scale * 1.85f, 0.26f);
        }

        void SpawnHitSparks(Vector2 pos, Color col, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float spd = 1.6f + (float)_rng.NextDouble() * 3.4f;
                SpawnPuff(pos, new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd), 0.18f, 0.04f, 0.18f, col, additive: true);
            }
        }

        void SpawnPuff(Vector2 pos, Vector2 vel, float startScale, float endScale, float dur, Color col, bool additive = false)
        {
            if (_puffs.Count >= 68) return;
            var go = new GameObject("FxPuff");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * startScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = additive ? _muzzleStarSprite : _softGlowSprite;
            sr.sharedMaterial = additive ? GetAdditiveSpriteMat() : GetAlphaSpriteMat();
            sr.color = col;
            sr.sortingOrder = additive ? 3350 : 2850;
            _puffs.Add(new PuffFx
            {
                tr = go.transform,
                sr = sr,
                vel = vel,
                age = 0f,
                dur = dur,
                startScale = startScale,
                endScale = endScale,
                col = col,
            });
        }

        void SpawnShockwaveRing(Vector2 pos, Color col, float maxScale, float dur)
        {
            if (_shockRings.Count >= 14) return;
            var mr = ForestCityVectorVfx.BuildSoftGlowEllipse(_arenaRoot.transform, "ShockRing", 0.55f, 0.32f, col, 3150, additive: true);
            mr.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            mr.transform.localScale = Vector3.one * 0.25f;
            _shockRings.Add(new ShockwaveRingFx
            {
                tr = mr.transform,
                mr = mr,
                age = 0f,
                dur = dur,
                maxScale = maxScale,
                col = col,
            });
        }

        void SpawnLightningBolt(Vector3 from, Vector3 to, Color col, float dur)
        {
            if (_lightningBolts.Count >= 14) return;
            var go = new GameObject("TeslaBolt");
            go.transform.SetParent(_arenaRoot.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 6;
            lr.startWidth = 0.14f;
            lr.endWidth = 0.06f;
            lr.sharedMaterial = GetAdditiveSpriteMat();
            lr.startColor = Color.white;
            lr.endColor = col;
            lr.sortingOrder = 3420;
            for (int i = 0; i < 6; i++)
            {
                float f = i / 5f;
                Vector3 pt = Vector3.Lerp(from, to, f);
                if (i > 0 && i < 5)
                    pt += new Vector3(((float)_rng.NextDouble() - 0.5f) * 0.42f, ((float)_rng.NextDouble() - 0.5f) * 0.24f, 0f);
                lr.SetPosition(i, pt);
            }
            _lightningBolts.Add(new LightningBoltFx { lr = lr, age = 0f, dur = dur });
        }

        void SpawnFlyingLootParcel(Vector2 fromPos, SurvRes res, int amount, int cargoWeight, float delayArc = 0f)
        {
            if (_flyingParcels.Count >= 24)
            {
                DeliverLootToTruckBed(res, amount, cargoWeight);
                return;
            }
            var go = new GameObject("LootParcel_" + res);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = fromPos;
            go.transform.localScale = Vector3.one * 0.54f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestComicUiSkin.ResIcon(res) ?? ForestArt.Get("vfx_flying_parcel", () => _softGlowSprite);
            sr.sortingOrder = 3500;
            _flyingParcels.Add(new FlyingParcelFx
            {
                tr = go.transform,
                startPos = fromPos,
                t = -delayArc,
                dur = 0.46f + (float)_rng.NextDouble() * 0.14f,
                arcH = 1.05f + (float)_rng.NextDouble() * 0.55f,
                res = res,
                amount = amount,
                cargoWeight = cargoWeight,
            });
        }

        void DeliverLootToTruckBed(SurvRes res, int amount, int cargoWeight)
        {
            RecordGain(res, amount);
            CurrentCargo = Mathf.Min(MaxCargo, CurrentCargo + cargoWeight);
            // 物资砸进车斗瞬间：车尾弹簧真实下压 + 车体金光微闪！
            _toonTruckRig?.TriggerCargoSlamDip(0.26f);
            _toonTruckRig?.TriggerPowerUpPulse(new Color(1f, 0.84f, 0.28f, 1f), 0.10f, 0.22f);
            SpawnHitSparks(_truckPos + new Vector2(0f, -0.18f), new Color(1f, 0.86f, 0.34f, 1f), 4);
        }

        void TickFlyingParcels(float dt)
        {
            for (int i = _flyingParcels.Count - 1; i >= 0; i--)
            {
                var p = _flyingParcels[i];
                if (p.tr == null) { _flyingParcels.RemoveAt(i); continue; }
                p.t += dt / Mathf.Max(0.15f, p.dur);
                if (p.t < 0f) continue;
                float u = Mathf.Clamp01(p.t);
                Vector2 target = _truckPos + new Vector2(0f, -0.14f);
                Vector2 pos = Vector2.Lerp(p.startPos, target, u * u * (3f - 2f * u));
                pos.y += Mathf.Sin(u * Mathf.PI) * p.arcH;
                p.tr.localPosition = pos;
                p.tr.localScale = Vector3.one * Mathf.Lerp(0.56f, 0.28f, u);
                p.tr.Rotate(0f, 0f, 380f * dt);
                if (u >= 1f)
                {
                    DeliverLootToTruckBed(p.res, p.amount, p.cargoWeight);
                    KillGo(p.tr.gameObject);
                    _flyingParcels.RemoveAt(i);
                }
            }
        }

        void TickVisualFxOnly(float dt)
        {
            for (int i = _flipbookFx.Count - 1; i >= 0; i--)
            {
                var f = _flipbookFx[i];
                f.age += dt;
                if (f.age >= f.dur || f.tr == null)
                {
                    if (f.tr != null) KillGo(f.tr.gameObject);
                    _flipbookFx.RemoveAt(i);
                    continue;
                }
                float u = f.age / f.dur;
                int idx = Mathf.Clamp(Mathf.FloorToInt(u * f.frames.Length), 0, f.frames.Length - 1);
                if (f.sr != null)
                {
                    f.sr.sprite = f.frames[idx];
                    Color c = f.sr.color;
                    c.a = 1f - Mathf.Clamp01((u - 0.65f) / 0.35f);
                    f.sr.color = c;
                }
                f.tr.localScale = Vector3.one * Mathf.Lerp(f.startScale, f.endScale, u);
            }

            for (int i = _shockRings.Count - 1; i >= 0; i--)
            {
                var r = _shockRings[i];
                r.age += dt;
                if (r.age >= r.dur || r.tr == null)
                {
                    if (r.tr != null) KillGo(r.tr.gameObject);
                    _shockRings.RemoveAt(i);
                    continue;
                }
                float u = r.age / r.dur;
                float sc = Mathf.Lerp(0.30f, r.maxScale, 1f - (1f - u) * (1f - u));
                r.tr.localScale = Vector3.one * sc;
                if (r.mr != null && r.mr.sharedMaterial != null)
                    r.mr.sharedMaterial.color = new Color(r.col.r, r.col.g, r.col.b, (1f - u) * r.col.a);
            }

            for (int i = _lightningBolts.Count - 1; i >= 0; i--)
            {
                var b = _lightningBolts[i];
                b.age += dt;
                if (b.age >= b.dur || b.lr == null)
                {
                    if (b.lr != null) KillGo(b.lr.gameObject);
                    _lightningBolts.RemoveAt(i);
                }
            }

            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i];
                p.age += dt;
                if (p.age >= p.dur || p.tr == null)
                {
                    if (p.tr != null) KillGo(p.tr.gameObject);
                    _puffs.RemoveAt(i);
                    continue;
                }
                float u = p.age / p.dur;
                p.tr.localPosition += (Vector3)(p.vel * dt);
                p.tr.localScale = Vector3.one * Mathf.Lerp(p.startScale, p.endScale, u);
                if (p.sr != null)
                    p.sr.color = new Color(p.col.r, p.col.g, p.col.b, p.col.a * (1f - u));
            }
        }

        // =====================================================================
        // 轻量程序化高亮贴图与清理
        // =====================================================================
        static Material GetAdditiveSpriteMat()
        {
            if (_additiveSpriteMat == null)
            {
                Shader sh = Shader.Find("Legacy Shaders/Particles/Additive")
                    ?? Shader.Find("Mobile/Particles/Additive")
                    ?? Shader.Find("Sprites/Default");
                _additiveSpriteMat = new Material(sh) { name = "HighwayAdditiveVfxMat" };
            }
            return _additiveSpriteMat;
        }

        static Material GetAlphaSpriteMat()
        {
            if (_alphaSpriteMat == null)
                _alphaSpriteMat = new Material(Shader.Find("Sprites/Default")) { name = "HighwayAlphaVfxMat" };
            return _alphaSpriteMat;
        }

        static void EnsureHighwayStripesTexture()
        {
            if (_highwayStripesTex != null) return;
            const int W = 128;
            const int H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "HighwayRoadStripesTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                bool dashOn = (y % 64) < 34;
                for (int x = 0; x < W; x++)
                {
                    float nx = x / (float)(W - 1); // 0..1 across full road
                    // 两侧厚实黑墨护栏外沿 + 内侧高亮路肩线 + 中央清晰粗虚线
                    if (nx < 0.025f || nx > 0.975f)
                        px[y * W + x] = new Color32(18, 22, 30, 245);
                    else if (nx < 0.055f || nx > 0.945f)
                        px[y * W + x] = new Color32(255, 255, 255, 225);
                    else if (dashOn && Mathf.Abs(nx - 0.5f) < 0.018f)
                        px[y * W + x] = new Color32(255, 255, 255, 238);
                    else if (dashOn && Mathf.Abs(nx - 0.5f) < 0.026f)
                        px[y * W + x] = new Color32(22, 26, 36, 150);
                    else
                        px[y * W + x] = new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _highwayStripesTex = tex;
        }

        static void EnsureHelperSprites()
        {
            if (_whiteQuadSprite == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var c = new Color32[16];
                for (int i = 0; i < 16; i++) c[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(c);
                tex.Apply(false, true);
                _whiteQuadSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            }

            if (_softGlowSprite == null)
            {
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                {
                    float ny = (y - S * 0.5f) / (S * 0.48f);
                    for (int x = 0; x < S; x++)
                    {
                        float nx = (x - S * 0.5f) / (S * 0.48f);
                        float d = Mathf.Sqrt(nx * nx + ny * ny);
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a;
                        px[y * S + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _softGlowSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            }

            if (_tracerCoreSprite == null)
            {
                // 高燃竖向尖锥形曳光弹（上尖亮白炽核 + 拖尾渐隐，对标《末日开炮》超亮弹幕质感！）
                const int W = 32;
                const int H = 96;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                {
                    float v = y / (float)(H - 1); // 0=tail, 1=tip
                    float halfWidth = Mathf.Lerp(0.08f, 0.44f, Mathf.Sin(Mathf.Pow(v, 0.72f) * Mathf.PI));
                    for (int x = 0; x < W; x++)
                    {
                        float u = Mathf.Abs((x / (float)(W - 1)) * 2f - 1f);
                        float radial = Mathf.Clamp01(1f - u / Mathf.Max(0.05f, halfWidth));
                        float alpha = Mathf.Pow(radial, 1.35f) * Mathf.Lerp(0.10f, 1.0f, Mathf.Pow(v, 0.65f));
                        float whiteCore = Mathf.Pow(radial, 3.2f) * Mathf.Clamp01(v * 1.4f);
                        byte r = 255;
                        byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(210f, 255f, whiteCore));
                        byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(150f, 255f, whiteCore));
                        px[y * W + x] = new Color32(r, g, b, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _tracerCoreSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 64f);
            }

            if (_muzzleStarSprite == null)
            {
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                {
                    float ny = (y - S * 0.5f) / (S * 0.46f);
                    for (int x = 0; x < S; x++)
                    {
                        float nx = (x - S * 0.5f) / (S * 0.46f);
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float core = Mathf.Clamp01(1f - r * 1.45f);
                        float cross = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(nx) * 4.5f) * Mathf.Clamp01(1f - Mathf.Abs(ny)),
                                                Mathf.Clamp01(1f - Mathf.Abs(ny) * 4.5f) * Mathf.Clamp01(1f - Mathf.Abs(nx)));
                        float a = Mathf.Clamp01(core * core + cross * 0.85f);
                        px[y * S + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _muzzleStarSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            }
        }

        void ClearArenaObjects()
        {
            _toonTruckRig?.Cleanup();
            _toonTruckRig = null;

            for (int i = 0; i < _gates.Count; i++)
            {
                if (_gates[i].panelMat != null) KillObj(_gates[i].panelMat);
                if (_gates[i].barMat != null) KillObj(_gates[i].barMat);
            }
            _gates.Clear();
            _crates.Clear();
            _barrels.Clear();
            _barricades.Clear();
            _hazards.Clear();
            _zombies.Clear();
            _projectiles.Clear();
            _acidBolts.Clear();
            _lobbedGrenades.Clear();
            _mines.Clear();
            _flipbookFx.Clear();
            _flyingParcels.Clear();
            _shockRings.Clear();
            _lightningBolts.Clear();
            _puffs.Clear();
            _roadsideProps.Clear();
            _guardrailPosts.Clear();
            _pois.Clear();
            _bossZombie = null;

            if (_roadDeckMat != null) { KillObj(_roadDeckMat); _roadDeckMat = null; }
            if (_roadDeckMesh != null) { KillObj(_roadDeckMesh); _roadDeckMesh = null; }
            if (_laneDashMat != null) { KillObj(_laneDashMat); _laneDashMat = null; }
            if (_laneDashMesh != null) { KillObj(_laneDashMesh); _laneDashMesh = null; }
            if (_bossWarnStripMat != null) { KillObj(_bossWarnStripMat); _bossWarnStripMat = null; }
            _bossWarnStripMr = null;
            if (_atmosphereOverlayGo != null) { KillGo(_atmosphereOverlayGo); _atmosphereOverlayGo = null; }
            if (_nitroSpeedLinesMr != null) { KillGo(_nitroSpeedLinesMr.gameObject); _nitroSpeedLinesMr = null; }
            if (_lowHpVignetteMr != null) { KillGo(_lowHpVignetteMr.gameObject); _lowHpVignetteMr = null; }

            if (_arenaRoot != null)
            {
                for (int i = _arenaRoot.transform.childCount - 1; i >= 0; i--)
                    KillGo(_arenaRoot.transform.GetChild(i).gameObject);
            }
        }

        static void KillGo(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        static void KillObj(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
