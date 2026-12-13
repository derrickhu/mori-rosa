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
        // 构建 5 大城区「晴日破败」美漫 2.5D 透视公路 + 抬高龟裂人行道 + 3D路沿石 + 街景贴花 + 3D战车
        // =====================================================================
        void BuildHighwayWorld()
        {
            EnsureHelperSprites();
            EnsureGateGlassTexture();
            if (_arenaRoot == null)
                _arenaRoot = new GameObject("ZombieCityScavengeArena");
            _arenaRoot.SetActive(true);
            ClearArenaObjects();

            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            BuildHighwayDeckAndBorders(zIdx);
            BuildRoadDecalsPool(zIdx);
            BuildRoadsideSceneryPool(zIdx);
            BuildBossWarningStrip();
            BuildModularPlayerTruck();
        }

        static void GetZoneRoadPalette(
            int zoneIdx,
            out Color sidewalkNear,
            out Color sidewalkFar,
            out Color roadNear,
            out Color roadFar,
            out Color curbTint,
            out Color stripeCol,
            out Color skyMistCol)
        {
            // 严格对齐《末日囤货狂》「晴日破败」美漫明度基线：
            // city_asphalt_tile 自然 L=0.541 -> 乘 0.88~0.96 落地清透晴日冷灰蓝 L≈0.49~0.52；
            // city_concrete_tile 自然 L=0.771 -> 乘 0.90~0.98 落地晴日晒白暖沙石 L≈0.68~0.73；
            // 远景仅叠加轻盈晴日天蓝大气透视，严禁压黑发脏！
            switch (zoneIdx)
            {
                case 0: // 盘山公路加油站：晴朗晒白暖沙石人行道 + 清透冷蓝灰柏油 + 复古风化公路黄线
                    sidewalkNear = new Color(0.98f, 0.96f, 0.88f, 1f);
                    sidewalkFar = new Color(0.91f, 0.93f, 0.89f, 1f);
                    roadNear = new Color(0.93f, 0.97f, 0.98f, 1f);
                    roadFar = new Color(0.86f, 0.92f, 0.97f, 1f);
                    curbTint = new Color(0.96f, 0.94f, 0.88f, 1f);
                    stripeCol = new Color32(238, 198, 76, 228);
                    skyMistCol = new Color(0.84f, 0.91f, 0.96f, 1f);
                    break;
                case 1: // 旧城商业大道：清冷浅灰石板人行道 + 晴朗蓝灰柏油 + 爽洁白车道线
                    sidewalkNear = new Color(0.92f, 0.95f, 0.98f, 1f);
                    sidewalkFar = new Color(0.87f, 0.91f, 0.96f, 1f);
                    roadNear = new Color(0.88f, 0.93f, 0.99f, 1f);
                    roadFar = new Color(0.83f, 0.89f, 0.97f, 1f);
                    curbTint = new Color(0.92f, 0.94f, 0.97f, 1f);
                    stripeCol = new Color32(246, 248, 244, 232);
                    skyMistCol = new Color(0.83f, 0.89f, 0.96f, 1f);
                    break;
                case 2: // 重工高架立交桥：工业浅灰混凝土货台 + 晴日钢蓝柏油 + 工业警戒黄线
                    sidewalkNear = new Color(0.90f, 0.93f, 0.96f, 1f);
                    sidewalkFar = new Color(0.85f, 0.89f, 0.94f, 1f);
                    roadNear = new Color(0.85f, 0.91f, 0.98f, 1f);
                    roadFar = new Color(0.81f, 0.87f, 0.95f, 1f);
                    curbTint = new Color(0.95f, 0.88f, 0.78f, 1f);
                    stripeCol = new Color32(244, 192, 68, 230);
                    skyMistCol = new Color(0.82f, 0.89f, 0.96f, 1f);
                    break;
                case 3: // 生化封锁高架：清透淡薄荷检疫水泥广场 + 海沫青灰柏油 + 警示柠檬黄线
                    sidewalkNear = new Color(0.90f, 0.98f, 0.93f, 1f);
                    sidewalkFar = new Color(0.85f, 0.94f, 0.91f, 1f);
                    roadNear = new Color(0.86f, 0.97f, 0.93f, 1f);
                    roadFar = new Color(0.82f, 0.93f, 0.91f, 1f);
                    curbTint = new Color(0.91f, 0.96f, 0.88f, 1f);
                    stripeCol = new Color32(236, 224, 88, 228);
                    skyMistCol = new Color(0.82f, 0.94f, 0.92f, 1f);
                    break;
                default: // 军方防卫大道：晴日风化沙石防线台 + 亮岩灰装甲公路 + 高对比战备暖白线
                    sidewalkNear = new Color(0.96f, 0.92f, 0.85f, 1f);
                    sidewalkFar = new Color(0.90f, 0.89f, 0.86f, 1f);
                    roadNear = new Color(0.91f, 0.90f, 0.93f, 1f);
                    roadFar = new Color(0.85f, 0.87f, 0.92f, 1f);
                    curbTint = new Color(0.94f, 0.90f, 0.84f, 1f);
                    stripeCol = new Color32(246, 236, 212, 230);
                    skyMistCol = new Color(0.88f, 0.89f, 0.92f, 1f);
                    break;
            }
        }

        void BuildHighwayDeckAndBorders(int zoneIdx)
        {
            GetZoneRoadPalette(zoneIdx, out Color sidewalkNear, out Color sidewalkFar, out _, out _, out Color curbTint, out _, out _);

            // 1. 晴日底衬（防止极端超宽屏在侧边人行道外露黑边，与人行道无缝顺色！）
            var bgGo = new GameObject("HighwayDaylightBackdrop");
            bgGo.transform.SetParent(_arenaRoot.transform, false);
            var bgMf = bgGo.AddComponent<MeshFilter>();
            var bgMr = bgGo.AddComponent<MeshRenderer>();
            bgMr.sharedMaterial = ForestCityVectorVfx.GetSolidMaterial();
            bgMr.sortingOrder = -10000;
            var bgMesh = new Mesh { name = "HighwayDaylightBackdropMesh" };
            bgMesh.vertices = new[]
            {
                new Vector3(-12f, -14f, 0f),
                new Vector3(-12f,  14f, 0f),
                new Vector3( 12f,  14f, 0f),
                new Vector3( 12f, -14f, 0f),
            };
            Color bgBot = sidewalkNear * 0.78f; bgBot.a = 1f;
            Color bgTop = sidewalkFar * 0.82f; bgTop.a = 1f;
            bgMesh.colors = new[] { bgBot, bgTop, bgTop, bgBot };
            bgMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            bgMf.sharedMesh = bgMesh;

            // 2. 两侧抬高晴日龟裂混凝土人行道（使用游戏原生 city_concrete_tile，100% 统一美漫街区质感！）
            Texture2D concreteTex = ForestArt.Tex("city_concrete_tile") ?? Resources.Load<Texture2D>("ForestArt/city_concrete_tile") ?? Texture2D.whiteTexture;
            if (concreteTex != null) concreteTex.wrapMode = TextureWrapMode.Repeat;
            _sidewalkMat = new Material(Shader.Find("Sprites/Default"))
            {
                name = "HighwaySidewalkMat",
                mainTexture = concreteTex,
            };

            var swLGo = new GameObject("PerspectiveSidewalk_L");
            swLGo.transform.SetParent(_arenaRoot.transform, false);
            _sidewalkLeftMesh = new Mesh { name = "SidewalkLeftMesh" };
            swLGo.AddComponent<MeshFilter>().sharedMesh = _sidewalkLeftMesh;
            _sidewalkLeftMr = swLGo.AddComponent<MeshRenderer>();
            _sidewalkLeftMr.sharedMaterial = _sidewalkMat;
            _sidewalkLeftMr.sortingOrder = -9700;

            var swRGo = new GameObject("PerspectiveSidewalk_R");
            swRGo.transform.SetParent(_arenaRoot.transform, false);
            _sidewalkRightMesh = new Mesh { name = "SidewalkRightMesh" };
            swRGo.AddComponent<MeshFilter>().sharedMesh = _sidewalkRightMesh;
            _sidewalkRightMr = swRGo.AddComponent<MeshRenderer>();
            _sidewalkRightMr.sharedMaterial = _sidewalkMat;
            _sidewalkRightMr.sortingOrder = -9700;

            // 3. 28 段细分 2.5D 透视晴日柏油主干道（原生 city_asphalt_tile，清透蓝灰绝不压黑！）
            var deckGo = new GameObject("PerspectiveHighwayDeck");
            deckGo.transform.SetParent(_arenaRoot.transform, false);
            var deckMf = deckGo.AddComponent<MeshFilter>();
            _roadDeckMr = deckGo.AddComponent<MeshRenderer>();
            Texture2D asphaltTex = ForestArt.Tex("city_asphalt_tile") ?? Resources.Load<Texture2D>("ForestArt/city_asphalt_tile") ?? Texture2D.whiteTexture;
            if (asphaltTex != null) asphaltTex.wrapMode = TextureWrapMode.Repeat;
            _roadDeckMat = new Material(Shader.Find("Sprites/Default"))
            {
                name = "HighwayAsphaltMat",
                mainTexture = asphaltTex,
            };
            _roadDeckMr.sharedMaterial = _roadDeckMat;
            _roadDeckMr.sortingOrder = -9620;
            _roadDeckMesh = new Mesh { name = "HighwayDeckMesh" };
            deckMf.sharedMesh = _roadDeckMesh;

            // 4. 左上阳光投射至柏油沟槽的清透冷蓝紫赛璐璐路沿投影带（同原版城建配方，立体感一步到位！）
            var gsGo = new GameObject("PerspectiveGutterShadow");
            gsGo.transform.SetParent(_arenaRoot.transform, false);
            _gutterShadowMesh = new Mesh { name = "GutterShadowMesh" };
            gsGo.AddComponent<MeshFilter>().sharedMesh = _gutterShadowMesh;
            _gutterShadowMr = gsGo.AddComponent<MeshRenderer>();
            _gutterShadowMr.sharedMaterial = ForestCityVectorVfx.GetSolidMaterial();
            _gutterShadowMr.sortingOrder = -9590;

            // 5. 左右 3D 阶梯手绘漫画路沿石带（原生 city_curb_trim 贴图，告别廉价纯色长方体护栏！）
            Texture2D curbTex = ForestArt.Tex("city_curb_trim") ?? Resources.Load<Texture2D>("ForestArt/city_curb_trim") ?? Texture2D.whiteTexture;
            if (curbTex != null) curbTex.wrapMode = TextureWrapMode.Repeat;
            _curbMat = new Material(Shader.Find("Sprites/Default"))
            {
                name = "HighwayCurbMat",
                mainTexture = curbTex,
                color = curbTint,
            };

            var cbLGo = new GameObject("PerspectiveCurb_L");
            cbLGo.transform.SetParent(_arenaRoot.transform, false);
            _curbLeftMesh = new Mesh { name = "CurbLeftMesh" };
            cbLGo.AddComponent<MeshFilter>().sharedMesh = _curbLeftMesh;
            _curbLeftMr = cbLGo.AddComponent<MeshRenderer>();
            _curbLeftMr.sharedMaterial = _curbMat;
            _curbLeftMr.sortingOrder = -9560;

            var cbRGo = new GameObject("PerspectiveCurb_R");
            cbRGo.transform.SetParent(_arenaRoot.transform, false);
            _curbRightMesh = new Mesh { name = "CurbRightMesh" };
            cbRGo.AddComponent<MeshFilter>().sharedMesh = _curbRightMesh;
            _curbRightMr = cbRGo.AddComponent<MeshRenderer>();
            _curbRightMr.sharedMaterial = _curbMat;
            _curbRightMr.sortingOrder = -9560;

            // 6. 高清手绘做旧漫画车道标线（中央柔和风化双黄/白虚线 + 路肩细线 + 粗黑漫画描边）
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
            _laneDashMr.sortingOrder = -9545;
            _laneDashMesh = new Mesh { name = "HighwayStripesMesh" };
            dashMf.sharedMesh = _laneDashMesh;

            // 7. 远端地平线晴日浅天蓝柔和空气透视薄雾（仅柔化顶部 15% 刷怪边缘，明快通透绝不发黑！）
            var mistGo = new GameObject("HorizonDaylightMist");
            mistGo.transform.SetParent(_arenaRoot.transform, false);
            _horizonMistMesh = new Mesh { name = "HorizonDaylightMistMesh" };
            mistGo.AddComponent<MeshFilter>().sharedMesh = _horizonMistMesh;
            _horizonMistMr = mistGo.AddComponent<MeshRenderer>();
            _horizonMistMr.sharedMaterial = ForestCityVectorVfx.GetSolidMaterial();
            _horizonMistMr.sortingOrder = -9405;

            RebuildRoadStripGeometry();

            // 8. 极克制晴日氛围呼吸层 + 氮气速度线 + 低血量警戒遮罩
            if (_cam != null)
            {
                _atmosphereOverlayGo = ForestCityVectorVfx.BuildCameraAtmosphereOverlay(_cam.transform, zoneIdx).gameObject;
                _nitroSpeedLinesMr = ForestCityVectorVfx.BuildNitroSpeedLines(_cam.transform);
                if (_nitroSpeedLinesMr != null) _nitroSpeedLinesMr.gameObject.SetActive(false);
                _lowHpVignetteMr = ForestCityVectorVfx.BuildLowHpDangerOverlay(_cam.transform);
                if (_lowHpVignetteMr != null) _lowHpVignetteMr.gameObject.SetActive(false);
            }
        }

        void RebuildRoadStripGeometry()
        {
            if (_roadDeckMesh == null || _laneDashMesh == null) return;
            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            GetZoneRoadPalette(zIdx, out Color sidewalkNear, out Color sidewalkFar, out Color roadNear, out Color roadFar, out Color curbTint, out Color stripeCol, out Color skyMistCol);

            const int segs = 28;
            int vCount = (segs + 1) * 2;
            int tCount = segs * 6;

            var dVerts = new Vector3[vCount]; var dUvs = new Vector2[vCount]; var dCols = new Color[vCount]; var dTris = new int[tCount];
            var sVerts = new Vector3[vCount]; var sUvs = new Vector2[vCount]; var sCols = new Color[vCount]; var sTris = new int[tCount];
            var swLVerts = new Vector3[vCount]; var swLUvs = new Vector2[vCount]; var swLCols = new Color[vCount]; var swLTris = new int[tCount];
            var swRVerts = new Vector3[vCount]; var swRUvs = new Vector2[vCount]; var swRCols = new Color[vCount]; var swRTris = new int[tCount];
            var cbLVerts = new Vector3[vCount]; var cbLUvs = new Vector2[vCount]; var cbLCols = new Color[vCount]; var cbLTris = new int[tCount];
            var cbRVerts = new Vector3[vCount]; var cbRUvs = new Vector2[vCount]; var cbRCols = new Color[vCount]; var cbRTris = new int[tCount];

            // 路沿冷蓝投影带（左右各一条带，合并到单个 Mesh 仅 1 DrawCall！）
            var gsVerts = new Vector3[vCount * 2]; var gsCols = new Color[vCount * 2]; var gsTris = new int[tCount * 2];
            Color shadowDeep = new Color(0.14f, 0.22f, 0.36f, 0.34f);
            Color shadowRight = new Color(0.14f, 0.22f, 0.36f, 0.20f);
            Color shadowZero = new Color(0.14f, 0.22f, 0.36f, 0.00f);

            for (int i = 0; i <= segs; i++)
            {
                float frac = i / (float)segs;
                float distZ = Mathf.Lerp(-12.5f, MaxRoadDist + 10.5f, frac);
                float fogT = Mathf.Clamp01(distZ / MaxRoadDist);
                float fogCurve = Mathf.Pow(fogT, 1.30f);

                ProjectRoad(-1.00f, distZ, out Vector2 roadL, out float sc);
                ProjectRoad( 1.00f, distZ, out Vector2 roadR, out _);
                ProjectRoad(-1.08f, distZ, out Vector2 curbOuterL, out _);
                ProjectRoad( 1.08f, distZ, out Vector2 curbOuterR, out _);
                ProjectRoad(-3.25f, distZ, out Vector2 swFarL, out _);
                ProjectRoad( 3.25f, distZ, out Vector2 swFarR, out _);

                // 抬高路沿视觉高度（与原版 3D 阶梯人行道一致！）
                float curbLiftY = 0.08f * sc;
                int vi = i * 2;
                float vAsphalt = distZ * 0.24f;
                float vConcrete = distZ * 0.32f;
                float vCurb = distZ * 0.36f;

                // A. 晴日冷灰柏油主干道
                Color rc = Color.Lerp(roadNear, roadFar, fogCurve);
                dVerts[vi] = new Vector3(roadL.x, roadL.y, 0f);
                dVerts[vi + 1] = new Vector3(roadR.x, roadR.y, 0f);
                dUvs[vi] = new Vector2(0f, vAsphalt);
                dUvs[vi + 1] = new Vector2(2.2f, vAsphalt);
                dCols[vi] = rc; dCols[vi + 1] = rc;

                // B. 做旧手绘漫画车道标线
                sVerts[vi] = new Vector3(roadL.x, roadL.y, 0f);
                sVerts[vi + 1] = new Vector3(roadR.x, roadR.y, 0f);
                sUvs[vi] = new Vector2(0f, distZ * 0.25f);
                sUvs[vi + 1] = new Vector2(1f, distZ * 0.25f);
                Color scCol = Color.Lerp(stripeCol, new Color(stripeCol.r, stripeCol.g, stripeCol.b, stripeCol.a * 0.65f), fogCurve);
                sCols[vi] = scCol; sCols[vi + 1] = scCol;

                // C. 左右抬高晴日龟裂混凝土人行道（与原版城建完全一致的晒白暖沙石水泥砖！）
                Color swc = Color.Lerp(sidewalkNear, sidewalkFar, fogCurve);
                swLVerts[vi] = new Vector3(swFarL.x, swFarL.y + curbLiftY, 0f);
                swLVerts[vi + 1] = new Vector3(curbOuterL.x, curbOuterL.y + curbLiftY, 0f);
                swLUvs[vi] = new Vector2(0f, vConcrete);
                swLUvs[vi + 1] = new Vector2(2.6f, vConcrete);
                swLCols[vi] = swc; swLCols[vi + 1] = swc;

                swRVerts[vi] = new Vector3(curbOuterR.x, curbOuterR.y + curbLiftY, 0f);
                swRVerts[vi + 1] = new Vector3(swFarR.x, swFarR.y + curbLiftY, 0f);
                swRUvs[vi] = new Vector2(0f, vConcrete);
                swRUvs[vi + 1] = new Vector2(2.6f, vConcrete);
                swRCols[vi] = swc; swRCols[vi + 1] = swc;

                // D. 左右 3D 阶梯手绘路沿石立面（city_curb_trim 纵向铺砖，UV 旋转 90° 使路沿石块沿公路前进！）
                Color cbc = Color.Lerp(curbTint, new Color(curbTint.r * 0.94f, curbTint.g * 0.95f, curbTint.b * 0.98f, 1f), fogCurve);
                cbLVerts[vi] = new Vector3(curbOuterL.x, curbOuterL.y + curbLiftY, 0f);
                cbLVerts[vi + 1] = new Vector3(roadL.x, roadL.y, 0f);
                cbLUvs[vi] = new Vector2(vCurb, 1f);
                cbLUvs[vi + 1] = new Vector2(vCurb, 0f);
                cbLCols[vi] = cbc; cbLCols[vi + 1] = cbc;

                cbRVerts[vi] = new Vector3(roadR.x, roadR.y, 0f);
                cbRVerts[vi + 1] = new Vector3(curbOuterR.x, curbOuterR.y + curbLiftY, 0f);
                cbRUvs[vi] = new Vector2(vCurb, 0f);
                cbRUvs[vi + 1] = new Vector2(vCurb, 1f);
                cbRCols[vi] = cbc; cbRCols[vi + 1] = cbc;

                // E. 左右路沿冷蓝紫赛璐璐投影带（左上太阳 -> 左路沿投下更宽冷影，右路沿轻柔收边）
                ProjectRoad(-0.87f, distZ, out Vector2 gsLIn, out _);
                ProjectRoad( 0.93f, distZ, out Vector2 gsRIn, out _);
                int gL = vi;
                int gR = vCount + vi;
                gsVerts[gL] = new Vector3(roadL.x, roadL.y, 0f);
                gsVerts[gL + 1] = new Vector3(gsLIn.x, gsLIn.y, 0f);
                gsCols[gL] = shadowDeep; gsCols[gL + 1] = shadowZero;

                gsVerts[gR] = new Vector3(gsRIn.x, gsRIn.y, 0f);
                gsVerts[gR + 1] = new Vector3(roadR.x, roadR.y, 0f);
                gsCols[gR] = shadowZero; gsCols[gR + 1] = shadowRight;

                if (i < segs)
                {
                    int ti = i * 6;
                    WriteQuadTris(dTris, ti, vi);
                    WriteQuadTris(sTris, ti, vi);
                    WriteQuadTris(swLTris, ti, vi);
                    WriteQuadTris(swRTris, ti, vi);
                    WriteQuadTris(cbLTris, ti, vi);
                    WriteQuadTris(cbRTris, ti, vi);
                    WriteQuadTris(gsTris, ti, gL);
                    WriteQuadTris(gsTris, tCount + ti, gR);
                }
            }

            AssignStripMesh(_roadDeckMesh, dVerts, dUvs, dCols, dTris);
            AssignStripMesh(_laneDashMesh, sVerts, sUvs, sCols, sTris);
            AssignStripMesh(_sidewalkLeftMesh, swLVerts, swLUvs, swLCols, swLTris);
            AssignStripMesh(_sidewalkRightMesh, swRVerts, swRUvs, swRCols, swRTris);
            AssignStripMesh(_curbLeftMesh, cbLVerts, cbLUvs, cbLCols, cbLTris);
            AssignStripMesh(_curbRightMesh, cbRVerts, cbRUvs, cbRCols, cbRTris);

            if (_gutterShadowMesh != null)
            {
                _gutterShadowMesh.Clear();
                _gutterShadowMesh.vertices = gsVerts;
                _gutterShadowMesh.colors = gsCols;
                _gutterShadowMesh.triangles = gsTris;
                _gutterShadowMesh.RecalculateBounds();
            }

            // F. 顶部地平线晴朗天蓝柔雾（仅盖住最顶部 16% 远景边缘，保持 100% 晴朗明媚！）
            if (_horizonMistMesh != null)
            {
                ProjectRoad(0f, 24.5f, out Vector2 mistBot, out _);
                float topY = _currentCamOrtho * 1.15f;
                Color mBot = new Color(skyMistCol.r, skyMistCol.g, skyMistCol.b, 0f);
                Color mTop = new Color(skyMistCol.r, skyMistCol.g, skyMistCol.b, 0.56f);
                _horizonMistMesh.Clear();
                _horizonMistMesh.vertices = new[]
                {
                    new Vector3(-10f, mistBot.y, 0f),
                    new Vector3(-10f, topY, 0f),
                    new Vector3( 10f, topY, 0f),
                    new Vector3( 10f, mistBot.y, 0f),
                };
                _horizonMistMesh.colors = new[] { mBot, mTop, mTop, mBot };
                _horizonMistMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _horizonMistMesh.RecalculateBounds();
            }
        }

        static void WriteQuadTris(int[] tris, int ti, int vi)
        {
            tris[ti] = vi; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 3;
            tris[ti + 3] = vi; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 1;
        }

        static void AssignStripMesh(Mesh mesh, Vector3[] verts, Vector2[] uvs, Color[] cols, int[] tris)
        {
            if (mesh == null) return;
            mesh.Clear();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        void BuildRoadDecalsPool(int zoneIdx)
        {
            _roadDecals.Clear();

            // 1. 标志性手绘漫画白色斑马线（复用原版 city_road_paint_strip，每 ~28m 呼啸而过，既还原原画风又倍增速度感！）
            Sprite paintStrip = ForestArt.Get("city_road_paint_strip", () => _whiteQuadSprite);
            float[] zebraXs = { -0.76f, -0.46f, -0.15f, 0.15f, 0.46f, 0.76f };
            for (int k = 0; k < zebraXs.Length; k++)
            {
                var go = new GameObject("HwyZebra_" + k);
                go.transform.SetParent(_arenaRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = paintStrip;
                sr.color = new Color32(246, 248, 244, 224);
                _roadDecals.Add(new RoadDecalSlot
                {
                    tr = go.transform,
                    sr = sr,
                    laneX = zebraXs[k],
                    distZ = 15.5f,
                    baseScaleX = 0.56f,
                    baseScaleY = 0.92f,
                    baseAlpha = 0.86f,
                    sortBias = -9530,
                });
            }

            // 2. 紧贴左右路沿沟槽的手绘碎石与边角风化裂纹（100% 贴合直道透视，绝不出现斜角错位！）
            Sprite crackEdgeSp = ForestArt.Get("city_decal_crack_web", () => _whiteQuadSprite);
            Sprite rubbleEdgeSp = ForestArt.Get("city_decal_rubble_apron", () => _whiteQuadSprite);
            for (int i = 0; i < 6; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                bool useRubble = (i % 3 == 0);
                var go = new GameObject("HwyGutterDecal_" + i);
                go.transform.SetParent(_arenaRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = useRubble ? rubbleEdgeSp : crackEdgeSp;
                sr.flipX = side > 0f;
                _roadDecals.Add(new RoadDecalSlot
                {
                    tr = go.transform,
                    sr = sr,
                    laneX = side * 0.86f,
                    distZ = 3.5f + i * 6.4f,
                    baseScaleX = useRubble ? 0.52f : 0.48f,
                    baseScaleY = useRubble ? 0.34f : 0.36f,
                    baseAlpha = useRubble ? 0.78f : 0.72f,
                    sortBias = -9525,
                });
            }

            // 3. 手绘漫画路面坑洞、生锈落叶井盖、蛛网裂纹（打破平铺重复，营造真实晴日废城破败质感！）
            string[] roadDecalKeys = { "city_decal_pothole", "city_decal_manhole", "city_decal_crack_web", "city_decal_pothole", "city_decal_crack_web", "city_decal_manhole" };
            float[] roadDecalXs = { -0.58f, 0.34f, -0.22f, 0.62f, -0.44f, 0.18f };
            for (int i = 0; i < roadDecalKeys.Length; i++)
            {
                var go = new GameObject("HwyRoadDecal_" + i);
                go.transform.SetParent(_arenaRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ForestArt.Get(roadDecalKeys[i], () => _whiteQuadSprite);
                sr.flipX = (i % 2 == 1);
                bool isManhole = roadDecalKeys[i] == "city_decal_manhole";
                _roadDecals.Add(new RoadDecalSlot
                {
                    tr = go.transform,
                    sr = sr,
                    laneX = roadDecalXs[i],
                    distZ = 1.5f + i * 6.2f,
                    baseScaleX = isManhole ? 0.56f : 0.72f,
                    baseScaleY = isManhole ? 0.42f : 0.52f,
                    baseAlpha = isManhole ? 0.94f : 0.86f,
                    sortBias = -9520,
                });
            }

            // 4. 人行道砖缝探出的嫩绿野草丛与碎石边角（给暖色混凝土人行道注入生机与层次！）
            Sprite weedSp = ForestArt.Get("city_decal_weeds", () => _whiteQuadSprite);
            Sprite rubbleSp = ForestArt.Get("city_decal_rubble_apron", () => _whiteQuadSprite);
            for (int i = 0; i < 8; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                bool useWeed = (zoneIdx == 0 || i % 3 != 2);
                var go = new GameObject("HwySidewalkDecal_" + i);
                go.transform.SetParent(_arenaRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = useWeed ? weedSp : rubbleSp;
                sr.flipX = (i % 4 >= 2);
                _roadDecals.Add(new RoadDecalSlot
                {
                    tr = go.transform,
                    sr = sr,
                    laneX = side * (1.16f + (i % 3) * 0.08f),
                    distZ = 0.5f + i * 4.8f,
                    baseScaleX = useWeed ? 0.54f : 0.72f,
                    baseScaleY = useWeed ? 0.50f : 0.48f,
                    baseAlpha = 0.94f,
                    sortBias = -9510,
                });
            }
        }

        void BuildRoadsideSceneryPool(int zoneIdx)
        {
            _roadsideProps.Clear();
            // 五大城区晴日实景人行道街景（与营地及原版 2:1 城建完全同一批手绘美漫资产！）
            string[] propKeys = zoneIdx == 0
                ? new[] { "city_prop_streetlight", "city_poi_kiosk", "city_prop_taxi_wreck", "tree_0", "city_prop_ruin_wall", "city_poi_gas", "city_prop_dumpster_barrier", "tree_2" }
                : (zoneIdx == 1
                    ? new[] { "city_prop_streetlight", "city_market", "city_prop_police_wreck", "city_poi_kiosk", "city_prop_ruin_wall", "city_prop_neon_fountain", "city_prop_taxi_wreck", "city_prop_dumpster_barrier" }
                    : (zoneIdx == 2
                        ? new[] { "city_prop_streetlight", "city_garage", "city_prop_cargo_container", "city_prop_tanker_wreck", "city_prop_ruin_wall", "city_prop_dumpster_barrier", "city_prop_cargo_container", "city_prop_taxi_wreck" }
                        : (zoneIdx == 3
                            ? new[] { "city_prop_streetlight", "city_pharmacy", "city_prop_med_tent", "city_prop_cargo_container", "city_prop_ruin_wall", "city_prop_police_wreck", "city_prop_med_tent", "city_prop_dumpster_barrier" }
                            : new[] { "city_prop_streetlight", "city_depot", "city_prop_mil_radar", "city_prop_cargo_container", "city_prop_ruin_wall", "city_prop_police_wreck", "city_prop_dumpster_barrier", "city_prop_mil_radar" })));

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 8; i++)
                {
                    string key = propKeys[(i + (side > 0 ? 3 : 0)) % propKeys.Length];
                    var go = new GameObject("SideProp_" + (side < 0 ? "L_" : "R_") + i);
                    go.transform.SetParent(_arenaRoot.transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ForestArt.Get(key, () => ForestPlaceholderArt.Stump(0));
                    bool isLamp = key.Contains("streetlight");
                    bool isTree = key.StartsWith("tree_");
                    bool isBuilding = key.StartsWith("city_poi_") || key == "city_market" || key == "city_garage" || key == "city_pharmacy" || key == "city_depot" || key == "city_prop_ruin_wall";
                    sr.flipX = (side > 0 && (isLamp || key.Contains("wreck")));

                    // 每个路边建筑/残车/松树配清透冷蓝紫赛璐璐落地影，彻底根治“悬浮贴纸感”！
                    float shW = isBuilding ? 0.92f : (isTree ? 0.68f : (isLamp ? 0.32f : 0.64f));
                    var shadowMr = ForestCityVectorVfx.BuildSoftGlowEllipse(
                        go.transform, "PropShadow", shW, shW * 0.44f,
                        new Color(0.14f, 0.22f, 0.36f, 0.34f), -9515, additive: false);
                    shadowMr.transform.localPosition = new Vector3(0.08f, isTree ? 0.02f : -0.34f, 0f);

                    float z = (i / 8f) * (MaxRoadDist + 6.5f) - 2.5f;
                    _roadsideProps.Add(new RoadsidePropSlot
                    {
                        tr = go.transform,
                        sr = sr,
                        shadowMr = shadowMr,
                        side = side,
                        laneOff = isLamp ? 1.15f : (isBuilding ? 1.56f : (isTree ? 1.46f : 1.32f)),
                        distZ = z,
                        baseScale = isLamp ? 0.88f : (isBuilding ? 1.06f : (isTree ? 0.74f : 0.94f)),
                        yLift = isTree ? 0.04f : (isBuilding ? 0.48f : (isLamp ? 0.40f : 0.28f)),
                        shadowW = shW,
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
            // 1. 同步滚动透视柏油路面、两侧人行道水泥砖、3D 路沿石与车道标线 UV（近快远慢无缝锁步！）
            if (_roadDeckMat != null)
                _roadDeckMat.mainTextureOffset = new Vector2(0f, _roadScrollDist * 0.24f);
            if (_sidewalkMat != null)
                _sidewalkMat.mainTextureOffset = new Vector2(0f, _roadScrollDist * 0.32f);
            if (_curbMat != null)
                _curbMat.mainTextureOffset = new Vector2(_roadScrollDist * 0.36f, 0f);
            if (_laneDashMat != null)
                _laneDashMat.mainTextureOffset = new Vector2(0f, _roadScrollDist * 0.25f);

            // 2. 滚动手绘路面贴花（斑马线、排水篦子、坑洞、井盖、蛛网裂纹、人行道野草）
            for (int i = 0; i < _roadDecals.Count; i++)
            {
                var d = _roadDecals[i];
                if (d.tr == null) continue;
                d.distZ -= _currentRoadSpeed * dt;
                if (d.distZ < -5.2f)
                    d.distZ += MaxRoadDist + 6.8f;
                ProjectRoad(d.laneX, d.distZ, out Vector2 wp, out float sc);
                float lift = Mathf.Abs(d.laneX) > 1.02f ? 0.08f * sc : 0f;
                d.tr.localPosition = new Vector3(wp.x, wp.y + lift, 0f);
                d.tr.localScale = new Vector3(d.baseScaleX * sc, d.baseScaleY * sc, 1f);
                if (d.sr != null)
                {
                    float fade = Mathf.Clamp01((MaxRoadDist + 0.4f - d.distZ) / 5.5f);
                    Color c = d.sr.color;
                    c.a = d.baseAlpha * fade;
                    d.sr.color = c;
                    d.sr.sortingOrder = d.sortBias;
                }
            }

            // 3. 滚动晴日人行道实景建筑/残车/松树/路灯（全亮晴日光影 + 轻柔天蓝远雾，绝不压黑！）
            for (int i = 0; i < _roadsideProps.Count; i++)
            {
                var p = _roadsideProps[i];
                if (p.tr == null) continue;
                p.distZ -= _currentRoadSpeed * dt;
                if (p.distZ < -5.8f)
                    p.distZ += MaxRoadDist + 7.8f;
                ProjectRoad(p.side * p.laneOff, p.distZ, out Vector2 wp, out float sc);
                p.tr.localPosition = new Vector3(wp.x, wp.y + (0.08f + p.yLift) * sc, 0f);
                p.tr.localScale = Vector3.one * (p.baseScale * sc);
                if (p.sr != null)
                {
                    float fade = Mathf.Clamp01((MaxRoadDist + 0.6f - p.distZ) / 5.5f);
                    float fogT = Mathf.Clamp01(p.distZ / MaxRoadDist);
                    Color sunlit = Color.Lerp(Color.white, new Color(0.90f, 0.94f, 0.98f, 1f), fogT * 0.28f);
                    sunlit.a = fade;
                    p.sr.color = sunlit;
                    p.sr.sortingOrder = SortOrderForDist(p.distZ, -30);
                }
                if (p.shadowMr != null)
                    p.shadowMr.sortingOrder = -9515;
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
                _currentRoadSpeed * 0.80f,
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
            // 清晰手绘空心漫画冲击光环（彻底取代模糊实心光团，在晴日亮路面上爽利通透！）
            var go = new GameObject("ComicShockRing");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(0.32f, 0.19f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _hollowRingSprite ?? _softGlowSprite;
            sr.sharedMaterial = GetAlphaSpriteMat();
            sr.color = new Color(col.r, col.g, col.b, Mathf.Min(0.88f, col.a));
            sr.sortingOrder = 3150;
            _shockRings.Add(new ShockwaveRingFx
            {
                tr = go.transform,
                mr = null,
                age = 0f,
                dur = dur,
                maxScale = maxScale * 0.72f,
                col = new Color(col.r, col.g, col.b, Mathf.Min(0.88f, col.a)),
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
            bool isStrategic = res == SurvRes.Blueprint || res == SurvRes.MutantChip || res == SurvRes.HeroMedal || res == SurvRes.RecruitTicket;
            if (!isStrategic && CurrentCargo >= MaxCargo)
            {
                // 货斗真载重生效：超重常规大宗物资按 50% 拆解折算铜币，凸显升级【大货斗】的带货价值！
                int salvageCoins = Mathf.Max(4, amount * 4);
                SessionOverflowCoins += salvageCoins;
                if (Time.unscaledTime - _cargoFullToastCd > 2.5f)
                {
                    _cargoFullToastCd = Time.unscaledTime;
                    OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f), $"货斗满载! 自动折算+{salvageCoins}币", new Color32(255, 214, 72, 255));
                }
            }
            else
            {
                RecordGain(res, amount);
                if (!isStrategic)
                    CurrentCargo = Mathf.Min(MaxCargo, CurrentCargo + cargoWeight);
            }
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
                float sc = Mathf.Lerp(0.34f, r.maxScale, 1f - (1f - u) * (1f - u));
                r.tr.localScale = new Vector3(sc, sc * 0.58f, 1f);
                var sr = r.tr.GetComponent<SpriteRenderer>();
                if (sr != null)
                    sr.color = new Color(r.col.r, r.col.g, r.col.b, (1f - u) * r.col.a);
                else if (r.mr != null && r.mr.sharedMaterial != null)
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
            // 512×512 高清手绘做旧漫画车道标线：自然手抖墨线边 + 磨损漆面颗粒 + 柔和中央双黄虚线 + 路沿细白肩线
            const int W = 512;
            const int H = 512;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "HighwayComicRoadStripesTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float fy = y / (float)H;
                int segY = y % 256;
                float wobbleL = Mathf.Sin(fy * Mathf.PI * 10f) * 0.0018f + Mathf.Sin(fy * Mathf.PI * 22f) * 0.0009f;
                float wobbleC = Mathf.Sin(fy * Mathf.PI * 8f + 1.4f) * 0.0020f + Mathf.Cos(fy * Mathf.PI * 18f) * 0.0010f;
                bool inDash = segY >= 24 && segY <= 164;
                bool dashCapInk = (segY >= 20 && segY < 24) || (segY > 164 && segY <= 168);

                for (int x = 0; x < W; x++)
                {
                    float nx = x / (float)(W - 1);
                    // 确定性做旧风化噪点（模拟真实手绘剥落沥青漆！）
                    float grit = Mathf.PerlinNoise(nx * 42f + 3.1f, fy * 34f + 7.7f);
                    float chip = Mathf.PerlinNoise(nx * 18f + 11.4f, fy * 16f + 2.3f);

                    Color32 col = new Color32(0, 0, 0, 0);

                    // 1. 中央复古双实/虚线带（类似原版城建清爽手绘黄线！）
                    float dc = Mathf.Abs(nx - (0.5f + wobbleC));
                    if (inDash)
                    {
                        if (dc < 0.0155f)
                        {
                            float wear = (chip < 0.22f && grit < 0.44f) ? 0.48f : (0.84f + grit * 0.16f);
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(wear) * 238f);
                            col = new Color32(252, 248, 236, a);
                        }
                        else if (dc < 0.0205f)
                        {
                            col = new Color32(42, 48, 56, 178);
                        }
                    }
                    else if (dashCapInk && dc < 0.020f)
                    {
                        col = new Color32(42, 48, 56, 165);
                    }

                    // 2. 两侧精致手绘路沿内侧细肩线（距离 3D 路沿石留出干净沟槽空间，与原版完全统一！）
                    float dl = Mathf.Abs(nx - (0.044f + wobbleL));
                    float dr = Mathf.Abs(nx - (0.956f - wobbleL));
                    float dEdge = Mathf.Min(dl, dr);
                    if (dEdge < 0.0075f)
                    {
                        float wear = (chip < 0.26f && grit < 0.45f) ? 0.42f : (0.76f + grit * 0.20f);
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(wear) * 196f);
                        col = new Color32(246, 246, 238, a);
                    }
                    else if (dEdge < 0.0110f)
                    {
                        col = new Color32(44, 52, 62, 132);
                    }

                    px[y * W + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _highwayStripesTex = tex;
        }

        static void EnsureGateGlassTexture()
        {
            if (_gateGlassTex != null) return;
            // 美漫赛璐璐斜纹反光力场玻璃（干净透亮 + 对角手绘高光斜带 + 清晰亮描边，彻底告别廉价纯色半透块！）
            const int W = 128;
            const int H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "HighwayComicGateGlassTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)(W - 1);
                    bool edgeFrame = x < 4 || x >= W - 4 || y < 4 || y >= H - 4;
                    bool innerRim = !edgeFrame && (x < 7 || x >= W - 7 || y < 7 || y >= H - 7);
                    float diag = (u * 0.85f + v * 0.65f);
                    bool sheen1 = Mathf.Abs(diag - 0.56f) < 0.055f;
                    bool sheen2 = Mathf.Abs(diag - 0.72f) < 0.022f;
                    bool scan = (y % 8) == 0;

                    if (edgeFrame)
                    {
                        // 深色漫画描边紧贴钢门框内槽
                        px[y * W + x] = new Color32(34, 42, 54, 218);
                    }
                    else if (innerRim)
                    {
                        // 高亮内折光边
                        px[y * W + x] = new Color32(255, 255, 255, 232);
                    }
                    else
                    {
                        float grad = Mathf.Lerp(0.76f, 0.96f, v);
                        float hi = sheen1 ? 0.34f : (sheen2 ? 0.24f : (scan ? 0.06f : 0f));
                        byte rgb = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.84f + hi) * 255f);
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(grad * (0.72f + hi * 0.6f)) * 255f);
                        px[y * W + x] = new Color32(rgb, rgb, rgb, a);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _gateGlassTex = tex;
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

            if (_hollowRingSprite == null)
            {
                // 清晰美漫空心冲击波环（带纤细暗外沿 + 亮环体 + 完全透明内芯，在亮路面上绝不糊成雾团！）
                const int S = 128;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                {
                    float ny = (y - S * 0.5f) / (S * 0.46f);
                    for (int x = 0; x < S; x++)
                    {
                        float nx = (x - S * 0.5f) / (S * 0.46f);
                        float d = Mathf.Sqrt(nx * nx + ny * ny);
                        float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.80f) / 0.14f);
                        float crisp = Mathf.Pow(ring, 1.25f);
                        byte a = (byte)Mathf.RoundToInt(crisp * 245f);
                        px[y * S + x] = new Color32(255, 255, 255, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _hollowRingSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            }

            if (_tracerCoreSprite == null)
            {
                // 晴日亮背景双通高反差美漫曳光弹：深赤暗描边轮廓 + 高饱和亮金橙主体 + 炽白弹尖核心，在 L=0.50 晴日蓝灰路面上颗颗清晰！
                const int W = 40;
                const int H = 104;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                {
                    float v = y / (float)(H - 1); // 0=tail, 1=tip
                    float halfWidth = Mathf.Lerp(0.10f, 0.46f, Mathf.Sin(Mathf.Pow(v, 0.68f) * Mathf.PI));
                    for (int x = 0; x < W; x++)
                    {
                        float u = Mathf.Abs((x / (float)(W - 1)) * 2f - 1f);
                        float edgeRatio = u / Mathf.Max(0.05f, halfWidth);
                        if (edgeRatio >= 1.18f)
                        {
                            px[y * W + x] = new Color32(0, 0, 0, 0);
                            continue;
                        }
                        float tailFade = Mathf.Lerp(0.14f, 1.0f, Mathf.Pow(v, 0.58f));
                        if (edgeRatio > 0.78f)
                        {
                            // 漫画高反差深赤棕外描边，彻底防止在晴日亮路面上发白失焦！
                            float oa = Mathf.Clamp01(1f - (edgeRatio - 0.78f) / 0.40f) * tailFade;
                            px[y * W + x] = new Color32(84, 34, 18, (byte)Mathf.RoundToInt(oa * 235f));
                        }
                        else
                        {
                            float radial = Mathf.Clamp01(1f - edgeRatio / 0.78f);
                            float whiteCore = Mathf.Pow(radial, 2.0f) * Mathf.Clamp01(v * 1.35f);
                            byte r = 255;
                            byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(196f, 255f, whiteCore));
                            byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(112f, 255f, whiteCore));
                            px[y * W + x] = new Color32(r, g, b, (byte)Mathf.RoundToInt(tailFade * 255f));
                        }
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
            _roadDecals.Clear();
            _guardrailPosts.Clear();
            _pois.Clear();
            _bossZombie = null;

            if (_roadDeckMat != null) { KillObj(_roadDeckMat); _roadDeckMat = null; }
            if (_roadDeckMesh != null) { KillObj(_roadDeckMesh); _roadDeckMesh = null; }
            if (_sidewalkMat != null) { KillObj(_sidewalkMat); _sidewalkMat = null; }
            if (_sidewalkLeftMesh != null) { KillObj(_sidewalkLeftMesh); _sidewalkLeftMesh = null; }
            if (_sidewalkRightMesh != null) { KillObj(_sidewalkRightMesh); _sidewalkRightMesh = null; }
            if (_curbMat != null) { KillObj(_curbMat); _curbMat = null; }
            if (_curbLeftMesh != null) { KillObj(_curbLeftMesh); _curbLeftMesh = null; }
            if (_curbRightMesh != null) { KillObj(_curbRightMesh); _curbRightMesh = null; }
            if (_gutterShadowMesh != null) { KillObj(_gutterShadowMesh); _gutterShadowMesh = null; }
            if (_horizonMistMesh != null) { KillObj(_horizonMistMesh); _horizonMistMesh = null; }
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
