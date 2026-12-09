using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 深山开荒样板（全实体 Y-Sort 树木图集版）：
    /// 层级（sortingOrder 从低到高）：
    ///   -10000 连续地面（唯一一种荒土 + 固定河道 + 林缘赛璐璐地面投影带 + 深林林下暗底）
    ///    -9150 树根与建筑的落地接触阴影（紧贴树根中心，杜绝悬空感）
    ///    -9000 地面贴花（树桩、草丛）
    ///    -8900 平铺农田模块
    ///     0 附近 全部森林树木 + 营地建筑 + 幸存者（统一按脚底世界 Y 坐标实时排序，单张 trees_atlas 合批）
    ///    15000+ 雾、暖色调、暗角
    /// </summary>
    public sealed class ForestSliceView : MonoBehaviour
    {
        public const float CellW = 1f;
        public const float CellH = 0.5f;

        public ForestMap Map { get; private set; }
        Camera _cam;
        Transform _root, _pavingRoot, _shadowRoot, _treeRoot, _decalRoot, _moduleRoot, _fxRoot;
        Material _groundMat;
        readonly System.Random _rng = new System.Random(42);

        sealed class TreeInst
        {
            public int cellX, cellY;
            public float gx, gy;
            public Vector2 worldPos;
            public float curAlpha = 1f;
            public Color baseColor = Color.white;
            public int kind;
            public float baseScale;
            public float wobbleTimer;
            public Transform tr;
            public SpriteRenderer sr;
            public GameObject shadowGo;
        }

        sealed class AmbientMote
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 offset;
            public float speed;
            public float phase;
        }

        sealed class ChimneyPuff
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 origin;
            public float age;
            public float life;
            public float driftX;
            public bool active;
        }

        sealed class BuildBeamFx
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float age;
            public bool active;
        }

        readonly List<AmbientMote> _ambientMotes = new List<AmbientMote>(10);
        readonly List<ChimneyPuff> _smokePool = new List<ChimneyPuff>(12);
        readonly List<Vector3> _smokeAnchors = new List<Vector3>(6);
        readonly List<BuildBeamFx> _buildBeams = new List<BuildBeamFx>(4);
        readonly List<TreeInst> _wobblingTrees = new List<TreeInst>(8);
        float _smokeSpawnTimer;

        readonly Dictionary<int, List<TreeInst>> _cellTrees = new Dictionary<int, List<TreeInst>>();
        readonly List<TreeInst> _fadedTrees = new List<TreeInst>(24);
        readonly HashSet<TreeInst> _fadedTreeSet = new HashSet<TreeInst>();
        readonly List<int> _removedCellKeys = new List<int>(32);
        readonly HashSet<int> _decorated = new HashSet<int>();
        readonly HashSet<int> _occupied = new HashSet<int>();
        public readonly List<Vector2> StumpWorldCenters = new List<Vector2>();
        public System.Func<float, float, bool> CanPlaceStumpFilter;
        readonly List<Falling> _falling = new List<Falling>();
        readonly List<Particle> _particles = new List<Particle>();
        readonly List<Transform> _fog = new List<Transform>();
        readonly List<EdgeWildlifeInst> _edgeWildlife = new List<EdgeWildlifeInst>(4);

        sealed class RiverFishInst
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float gx;
            public float minGx, maxGx;
            public float laneOffset;
            public float speed;
            public float dir;
            public float phase;
            public float baseScale;
            public float curAlpha;
        }

        sealed class RiverPropInst
        {
            public Transform tr;
            public SpriteRenderer sr;
            public int cellX, cellY;
            public bool isReed;
            public float phase;
            public float baseScale;
        }

        readonly List<RiverFishInst> _riverFish = new List<RiverFishInst>(6);
        readonly List<RiverPropInst> _riverProps = new List<RiverPropInst>(8);
        Transform _riverLifeRoot;

        sealed class TapRippleFx
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float age;
            public bool active;
        }
        readonly List<TapRippleFx> _tapRipples = new List<TapRippleFx>(8);

        sealed class EdgeWildlifeInst
        {
            public bool isDeer;
            public Vector2 anchorGrid;
            public Vector2 patrolTangentWorld;
            public float offset;
            public float targetOffset;
            public float pauseTimer;
            public float respawnCooldown;
            public float phase;
            public float baseScale;
            public Transform tr;
            public SpriteRenderer sr;
            public GameObject shadowGo;
            public ForestSpriteFlipbook flipbook;
        }

        Sprite[] _litTrees, _deepTrees, _stumpSprites, _tuftSprites, _leafSprites;
        Sprite _treeShadow;
        Transform _tint, _vig;
        float _lastSyncedOrtho = -1f, _lastSyncedAspect = -1f;
        float _t;

        sealed class Falling
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Transform shadowTr;
            public SpriteRenderer shadowSr;
            public float delay;
            public float t;
            public float dir;
        }

        sealed class Particle { public Transform tr; public Vector3 v; public float life; public SpriteRenderer sr; }

        public static Vector3 Iso(float gx, float gy)
            => new Vector3((gx - gy) * CellW * 0.5f, (gx + gy) * CellH * 0.5f, 0f);

        public static Vector2 WorldToGrid(Vector3 w)
        {
            float a = w.x / (CellW * 0.5f), b = w.y / (CellH * 0.5f);
            return new Vector2((a + b) * 0.5f, (b - a) * 0.5f);
        }

        static int Key(int x, int y) => (x + 32) * 1000 + (y + 32);

        public void Build(Camera cam)
        {
            _cam = cam;
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color32(48, 118, 96, 255);
            _cam.transform.rotation = Quaternion.identity;

            Map = new ForestMap();
            _root = new GameObject("ForestSlice").transform;
            _root.SetParent(transform, false);
            _pavingRoot = Child("L1_CampPaving");
            _shadowRoot = Child("L1_Shadows");
            _decalRoot = Child("L2_GroundDecals");
            _treeRoot = Child("L3_ForestTrees");
            _moduleRoot = Child("L4_Modules");
            _fxRoot = Child("FX");

            if (!ForestArt.LoadTreeAtlas(out _litTrees, out _deepTrees, out _treeShadow))
            {
                _litTrees = ForestArt.Series("tree_", 8);
                if (_litTrees == null)
                {
                    _litTrees = new Sprite[5];
                    for (int i = 0; i < 5; i++) _litTrees[i] = ForestPlaceholderArt.EdgeTree(100 + i);
                }
                _deepTrees = _litTrees;
            }

            _stumpSprites = ForestArt.Series("stump_", 4) ?? new[] { ForestPlaceholderArt.Stump(1), ForestPlaceholderArt.Stump(2), ForestPlaceholderArt.Stump(3) };
            _tuftSprites = ForestArt.Series("tuft_", 4) ?? new[] { ForestPlaceholderArt.GrassTuft(1), ForestPlaceholderArt.GrassTuft(2), ForestPlaceholderArt.GrassTuft(3) };
            _leafSprites = new[] { ForestPlaceholderArt.Leaf(1), ForestPlaceholderArt.Leaf(2), ForestPlaceholderArt.Leaf(3) };

            BuildGround();
            BuildRiverLife();
            PopulateForest();
            BuildAtmosphere();
        }

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_root, false);
            return t;
        }

        // ---------------- L0 地面 ----------------
        void BuildGround()
        {
            Shader ground = Resources.Load<Shader>("ForestShaders/ForestGround");
            if (ground == null) ground = Shader.Find("Mori/ForestGround");

            _groundMat = new Material(ground);
            Texture2D groundTex = ForestArt.Tex("ground_tile");
            Texture2D waterTex = ForestArt.Tex("water_tile");
            _groundMat.SetTexture("_MainTex", groundTex != null ? groundTex : ForestPlaceholderArt.GroundTile());
            if (waterTex != null) _groundMat.SetTexture("_WaterTex", waterTex);
            _groundMat.SetTexture("_River", Map.RiverTex);
            _groundMat.SetTexture("_Mask", Map.MaskTex);
            _groundMat.SetFloat("_Tiling", groundTex != null ? 4f : 3f);
            // 左上方阳光投向右下方的 UV 偏移（约 0.30 世界单位）
            _groundMat.SetVector("_SunOffset", new Vector4(0.18f / ForestMap.Domain, 0.72f / ForestMap.Domain, 0f, 0f));

            float lo = -ForestMap.Margin, hi = ForestMap.N + ForestMap.Margin;
            var mesh = new Mesh { name = "L0_Ground" };
            mesh.vertices = new[] { Iso(lo, lo), Iso(hi, lo), Iso(hi, hi), Iso(lo, hi) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();

            var go = new GameObject("L0_Ground");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _groundMat;
            mr.sortingOrder = -10000;
        }

        // ---------------- L3 全实体森林 ----------------
        void PopulateForest()
        {
            int lo = -14, hi = ForestMap.N + 13;
            for (int x = lo; x <= hi; x++)
            {
                for (int y = lo; y <= hi; y++)
                {
                    Vector3 cellCenter = Iso(x + 0.5f, y + 0.5f);
                    // 覆盖大范围缩放视野矩形域，缩放到最远端也不会露出边缘空白
                    if (cellCenter.x < -16.5f || cellCenter.x > 17.5f || cellCenter.y < -9.5f || cellCenter.y > 25.5f)
                        continue;

                    bool nearPlayable = x >= -3 && x < ForestMap.N + 3 && y >= -3 && y < ForestMap.N + 3;
                    var list = new List<TreeInst>(nearPlayable ? 2 : 1);

                    if (nearPlayable)
                    {
                        // 奇偶棋盘交错排布：任意方向相邻林缘都有树恰好落在离边界 ~0.27 格处，且屏幕横纵双向高密度交错无死角
                        bool even = ((x + y) & 1) == 0;
                        float u0 = 0.27f, v0 = even ? 0.27f : 0.73f;
                        float u1 = 0.73f, v1 = even ? 0.73f : 0.27f;
                        list.Add(CreateTree(x, y, x + u0 + Jit(0.08f), y + v0 + Jit(0.08f), 0.90f + (float)_rng.NextDouble() * 0.16f, true));
                        list.Add(CreateTree(x, y, x + u1 + Jit(0.08f), y + v1 + Jit(0.08f), 0.90f + (float)_rng.NextDouble() * 0.16f, true));
                    }
                    else
                    {
                        // 外圈远景密林：每格 1 棵稍大的树即可严密铺满树海
                        list.Add(CreateTree(x, y, x + 0.5f + Jit(0.18f), y + 0.5f + Jit(0.18f), 1.24f + (float)_rng.NextDouble() * 0.20f, false));
                    }

                    _cellTrees[Key(x, y)] = list;
                }
            }
        }

        TreeInst CreateTree(int cx, int cy, float gx, float gy, float scale, bool withShadow)
        {
            int kind = _rng.Next(_litTrees.Length);
            bool flip = _rng.NextDouble() > 0.5;
            Vector3 p = Iso(gx, gy);

            var go = new GameObject("t");
            go.transform.SetParent(_treeRoot, false);
            go.transform.localPosition = p;
            go.transform.localScale = new Vector3(scale, scale, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _deepTrees[kind];
            sr.flipX = flip;
            sr.sortingOrder = Mathf.RoundToInt(-p.y * 100f);

            GameObject shGo = null;
            if (withShadow && _treeShadow != null)
            {
                shGo = new GameObject("ts");
                shGo.transform.SetParent(_shadowRoot, false);
                shGo.transform.localPosition = p;
                shGo.transform.localScale = new Vector3(scale * 0.95f, scale * 0.95f, 1f);
                var shSr = shGo.AddComponent<SpriteRenderer>();
                shSr.sprite = _treeShadow;
                shSr.sortingOrder = -9150;
                shGo.SetActive(false);
            }

            return new TreeInst
            {
                cellX = cx,
                cellY = cy,
                gx = gx,
                gy = gy,
                worldPos = new Vector2(p.x, p.y),
                curAlpha = 1f,
                kind = kind,
                baseScale = scale,
                tr = go.transform,
                sr = sr,
                shadowGo = shGo,
            };
        }

        /// <summary>同步森林状态：全量刷新（用于初始化或大范围开荒）。</summary>
        public void RefreshEdges(bool instant = true)
        {
            RefreshEdgesInRegion(-ForestMap.Margin, -ForestMap.Margin, ForestMap.N + ForestMap.Margin - 1, ForestMap.N + ForestMap.Margin - 1, instant);
        }

        /// <summary>局部区域同步林缘树木状态：砍单块 3x3 树林时仅扫描周边受影响邻域，避免遍历全图 4000 棵树造成卡顿！</summary>
        public void RefreshEdgesInRegion(int minGx, int minGy, int maxGx, int maxGy, bool instant = false)
        {
            _removedCellKeys.Clear();
            bool fullMap = (maxGx - minGx) >= ForestMap.N;

            if (fullMap)
            {
                foreach (var kv in _cellTrees)
                    RefreshSingleTreeCell(kv.Key, kv.Value, instant);
            }
            else
            {
                for (int cx = minGx; cx <= maxGx; cx++)
                {
                    for (int cy = minGy; cy <= maxGy; cy++)
                    {
                        int key = Key(cx, cy);
                        if (_cellTrees.TryGetValue(key, out List<TreeInst> list))
                            RefreshSingleTreeCell(key, list, instant);
                    }
                }
            }

            for (int i = 0; i < _removedCellKeys.Count; i++)
                _cellTrees.Remove(_removedCellKeys[i]);

            SyncEdgeWildlifeAnchors();
        }

        void RefreshSingleTreeCell(int key, List<TreeInst> list, bool instant)
        {
            if (list == null || list.Count == 0) return;
            int cx = list[0].cellX, cy = list[0].cellY;

            if (Map.IsCleared(cx, cy))
            {
                _removedCellKeys.Add(key);
                float cellDelay = Map.GetChopDelay(cx, cy);
                for (int i = 0; i < list.Count; i++)
                {
                    TreeInst t = list[i];
                    _fadedTreeSet.Remove(t);
                    if (instant)
                    {
                        if (t.shadowGo != null) Kill(t.shadowGo);
                        Kill(t.tr.gameObject);
                    }
                    else
                    {
                        _falling.Add(new Falling
                        {
                            tr = t.tr,
                            sr = t.sr,
                            shadowTr = t.shadowGo != null ? t.shadowGo.transform : null,
                            shadowSr = t.shadowGo != null ? t.shadowGo.GetComponent<SpriteRenderer>() : null,
                            delay = cellDelay + i * 0.05f,
                            t = 0f,
                            dir = _rng.NextDouble() > 0.5 ? 1f : -1f,
                        });
                    }
                }
                return;
            }

            bool dist1 = false, dist2 = false;
            bool clearedBehind = false, clearedInFront = false;
            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dy = -2; dy <= 2; dy++)
                {
                    if (!Map.IsCleared(cx + dx, cy + dy)) continue;
                    dist2 = true;
                    if (Mathf.Abs(dx) <= 1 && Mathf.Abs(dy) <= 1)
                    {
                        dist1 = true;
                        if (dx + dy > 0) clearedBehind = true;
                        if (dx + dy < 0) clearedInFront = true;
                    }
                }
            }

            float frontFactor = (dist1 && clearedBehind && !clearedInFront) ? 0.88f : 1f;

            for (int i = 0; i < list.Count; i++)
            {
                TreeInst t = list[i];
                bool sunlit = dist1 && IsNearClearedPoint(t.gx, t.gy, 0.62f);
                bool inExposedRiverChannel = dist1 && clearedInFront && ForestMap.RiverDistance(t.gx, t.gy) < 0.72f;
                if (t.tr.gameObject.activeSelf == inExposedRiverChannel)
                    t.tr.gameObject.SetActive(!inExposedRiverChannel);

                Sprite wantSp = sunlit ? _litTrees[t.kind] : _deepTrees[t.kind];
                if (t.sr.sprite != wantSp) t.sr.sprite = wantSp;

                // 方案 A 远景空气透视：前排向阳林缘 100% 鲜活，外圈深林柔和融入清透天青冷调，彻底退居安静背景
                Color wantCol = sunlit
                    ? Color.white
                    : (dist1 || dist2 ? new Color(0.95f, 0.99f, 1f, 1f) : new Color(0.86f, 0.96f, 1.0f, 1f));
                t.baseColor = wantCol;
                if (t.curAlpha >= 0.995f)
                    t.sr.color = wantCol;
                else
                    t.sr.color = new Color(wantCol.r, wantCol.g, wantCol.b, t.curAlpha);

                float sc = t.baseScale * frontFactor;
                t.tr.localScale = new Vector3(sc, sc, 1f);

                if (t.shadowGo != null)
                {
                    bool wantSh = !inExposedRiverChannel && (dist1 || dist2);
                    if (t.shadowGo.activeSelf != wantSh) t.shadowGo.SetActive(wantSh);
                }
            }
        }

        bool IsNearClearedPoint(float gx, float gy, float maxDist)
        {
            int cx = Mathf.FloorToInt(gx), cy = Mathf.FloorToInt(gy);
            float r2 = maxDist * maxDist;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = cx + dx, ny = cy + dy;
                    if (!Map.IsCleared(nx, ny)) continue;
                    // 点 (gx, gy) 到已开垦格 [nx, nx+1] x [ny, ny+1] 的最近距离
                    float px = Mathf.Clamp(gx, nx, nx + 1f);
                    float py = Mathf.Clamp(gy, ny, ny + 1f);
                    float d2 = (gx - px) * (gx - px) + (gy - py) * (gy - py);
                    if (d2 <= r2) return true;
                }
            }
            return false;
        }

        // ---------------- L2 贴花与模块 ----------------
        public void DecorateCleared()
        {
            for (int x = 0; x < ForestMap.N; x++)
            {
                for (int y = 0; y < ForestMap.N; y++)
                {
                    int k = Key(x, y);
                    if (!Map.IsCleared(x, y) || _decorated.Contains(k)) continue;
                    _decorated.Add(k);
                    if (_occupied.Contains(k) || ForestMap.IsNearRiver(x, y)) continue;

                    // 营地核心活动广场与工位走廊保留干净平整泥地，树桩仅少量点缀最外圈边缘
                    bool inCorePlaza = x >= 12 && x <= 20 && y >= 12 && y <= 20;
                    if (!inCorePlaza && _rng.NextDouble() < 0.10)
                    {
                        float sx = x + 0.5f + Jit(0.24f);
                        float sy = y + 0.5f + Jit(0.24f);
                        Vector2 sw = Iso(sx, sy);
                        bool tooClose = false;
                        for (int i = 0; i < StumpWorldCenters.Count; i++)
                        {
                            if (Vector2.Distance(StumpWorldCenters[i], sw) < 1.05f) { tooClose = true; break; }
                        }
                        if (!tooClose && (CanPlaceStumpFilter == null || CanPlaceStumpFilter(sx, sy)))
                        {
                            PlaceDecal(_stumpSprites[_rng.NextDouble() < 0.8 ? 0 : _rng.Next(_stumpSprites.Length)], sx, sy);
                            StumpWorldCenters.Add(sw);
                        }
                    }

                    if (_rng.NextDouble() < 0.42)
                    {
                        float tx = x + 0.5f + Jit(0.32f);
                        float ty = y + 0.5f + Jit(0.32f);
                        if (CanPlaceStumpFilter == null || CanPlaceStumpFilter(tx, ty))
                            PlaceDecal(_tuftSprites[_rng.Next(_tuftSprites.Length)], tx, ty);
                    }
                }
            }
        }

        float Jit(float a) => ((float)_rng.NextDouble() * 2f - 1f) * a;

        void PlaceDecal(Sprite sp, float gx, float gy)
        {
            var sr = PlaceSprite(_decalRoot, sp, gx, gy, 1f, _rng.NextDouble() > 0.5);
            sr.sortingOrder = -9000 + Mathf.RoundToInt(-Iso(gx, gy).y * 10f);
        }

        SpriteRenderer PlaceSprite(Transform parent, Sprite sp, float gx, float gy, float scale = 1f, bool flip = false)
        {
            var go = new GameObject(sp.name);
            go.transform.SetParent(parent, false);
            Vector3 p = Iso(gx, gy);
            go.transform.localPosition = p;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.flipX = flip;
            sr.sortingOrder = Mathf.RoundToInt(-p.y * 100f);
            return sr;
        }

        public Transform PavingRoot => _pavingRoot;
        public Transform ModuleRoot => _moduleRoot;
        public Transform ShadowRoot => _shadowRoot;

        public void OccupyCells(int gx, int gy, int w, int h)
        {
            for (int x = gx; x < gx + w; x++)
                for (int y = gy; y < gy + h; y++)
                    _occupied.Add(Key(x, y));
        }

        /// <summary>读档/云同步热重载/GM 重置时清空旧地标占位与地表贴花，准备按最新林地与建筑重建。</summary>
        public void ResetDecorationsAndOccupied()
        {
            _occupied.Clear();
            _decorated.Clear();
            StumpWorldCenters.Clear();
            if (_decalRoot != null)
            {
                for (int i = _decalRoot.childCount - 1; i >= 0; i--)
                {
                    var child = _decalRoot.GetChild(i).gameObject;
                    if (Application.isPlaying) Destroy(child);
                    else DestroyImmediate(child);
                }
            }
        }

        public GameObject CreateShadow(float gx, float gy, float scaleX, float scaleY)
        {
            if (_treeShadow == null) return null;
            var sh = new GameObject("prop_shadow");
            sh.transform.SetParent(_shadowRoot, false);
            sh.transform.localPosition = Iso(gx, gy);
            sh.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            var sr = sh.AddComponent<SpriteRenderer>();
            sr.sprite = _treeShadow;
            sr.sortingOrder = -9150;
            return sh;
        }

        void AddContactShadow(float gx, float gy, float scaleX, float scaleY)
        {
            CreateShadow(gx, gy, scaleX, scaleY);
        }

        public SpriteRenderer PlaceModule(Sprite sp, int gx, int gy, int w, int h, float footGx, float footGy)
        {
            for (int x = gx; x < gx + w; x++)
                for (int y = gy; y < gy + h; y++)
                    _occupied.Add(Key(x, y));
            AddContactShadow(footGx, footGy, 0.9f + w * 0.35f, 0.85f + h * 0.25f);
            return PlaceSprite(_moduleRoot, sp, footGx, footGy);
        }

        public SpriteRenderer PlaceFlat(Sprite sp, int gx, int gy, int w, int h)
        {
            for (int x = gx; x < gx + w; x++)
                for (int y = gy; y < gy + h; y++)
                    _occupied.Add(Key(x, y));
            var sr = PlaceSprite(_moduleRoot, sp, gx + w * 0.5f, gy + h * 0.5f);
            sr.sortingOrder = -8900;
            return sr;
        }

        public void PlaceProp(Sprite sp, float gx, float gy)
        {
            _occupied.Add(Key(Mathf.FloorToInt(gx), Mathf.FloorToInt(gy)));
            AddContactShadow(gx, gy, 0.55f, 0.55f);
            PlaceSprite(_moduleRoot, sp, gx, gy);
        }

        // ---------------- 砍树交互 ----------------
        /// <summary>精确检测屏幕点是否直接点中前排可砍林缘树冠精灵（解决点南侧树冠被误判为后方已开垦草地的问题）。</summary>
        public bool TryFindFrontCanopyChopAtWorld(Vector2 worldPt, out int outCx, out int outCy)
        {
            Vector2 rg = WorldToGrid(worldPt);
            int gx0 = Mathf.FloorToInt(rg.x);
            int gy0 = Mathf.FloorToInt(rg.y);
            int bestCx = -1, bestCy = -1;
            float bestDist = float.MaxValue;

            for (int dx = -2; dx <= 1; dx++)
            {
                for (int dy = -2; dy <= 1; dy++)
                {
                    int tx = gx0 + dx, ty = gy0 + dy;
                    if (!Map.InBounds(tx, ty) || Map.IsCleared(tx, ty)) continue;
                    if (!_cellTrees.TryGetValue(Key(tx, ty), out List<TreeInst> list)) continue;
                    int cx = tx / ForestMap.ChunkSize;
                    int cy = ty / ForestMap.ChunkSize;
                    if (!CanChopChunk(cx, cy)) continue;

                    for (int i = 0; i < list.Count; i++)
                    {
                        TreeInst t = list[i];
                        if (t.tr == null || !t.tr.gameObject.activeSelf) continue;
                        // 树冠覆盖区域：树根上方 0.05u ~ 0.92u，横向 ±0.34u
                        float dyW = worldPt.y - t.worldPos.y;
                        float dxW = Mathf.Abs(worldPt.x - t.worldPos.x);
                        if (dyW >= -0.06f && dyW <= 0.92f && dxW <= 0.34f)
                        {
                            float d = dxW + Mathf.Abs(dyW - 0.42f) * 0.5f;
                            if (d < bestDist)
                            {
                                bestDist = d;
                                bestCx = cx;
                                bestCy = cy;
                            }
                        }
                    }
                }
            }

            outCx = bestCx;
            outCy = bestCy;
            return bestCx >= 0;
        }

        public bool TryFindChopChunkAtScreen(Vector2 screen, out int outCx, out int outCy)
        {
            Vector3 w = _cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            if (TryFindFrontCanopyChopAtWorld(w, out outCx, out outCy))
                return true;

            Vector2 rawG = WorldToGrid(w);
            if (Map.IsCleared(Mathf.FloorToInt(rawG.x), Mathf.FloorToInt(rawG.y)) &&
                Map.IsCleared(Mathf.FloorToInt(rawG.x - 0.65f), Mathf.FloorToInt(rawG.y - 0.65f)))
            {
                outCx = outCy = -1;
                return false;
            }

            float[] lifts = { 0f, 0.24f, 0.48f, 0.72f };
            for (int i = 0; i < lifts.Length; i++)
            {
                Vector2 g = WorldToGrid(w - new Vector3(0f, lifts[i], 0f));
                if (Map.IsCleared(Mathf.FloorToInt(g.x), Mathf.FloorToInt(g.y))) continue;
                int cx = Mathf.FloorToInt(g.x / ForestMap.ChunkSize);
                int cy = Mathf.FloorToInt(g.y / ForestMap.ChunkSize);
                if (CanChopChunk(cx, cy))
                {
                    outCx = cx;
                    outCy = cy;
                    return true;
                }
            }
            outCx = outCy = -1;
            return false;
        }

        public bool CanChopChunk(int cx, int cy)
        {
            int x0 = cx * ForestMap.ChunkSize, y0 = cy * ForestMap.ChunkSize;
            bool anyForest = false, touches = false;
            for (int x = x0; x < x0 + ForestMap.ChunkSize; x++)
            {
                for (int y = y0; y < y0 + ForestMap.ChunkSize; y++)
                {
                    if (!Map.InBounds(x, y)) continue;
                    if (Map.target[x, y] > 0.5f) anyForest = true;
                    if (Map.IsCleared(x - 1, y) || Map.IsCleared(x + 1, y) || Map.IsCleared(x, y - 1) || Map.IsCleared(x, y + 1))
                        touches = true;
                }
            }
            return anyForest && touches;
        }

        public bool ExecuteChopChunk(int cx, int cy)
        {
            if (!Map.TryClearChunk(cx, cy, _rng)) return false;
            int x0 = cx * ForestMap.ChunkSize - 6;
            int y0 = cy * ForestMap.ChunkSize - 6;
            int x1 = (cx + 1) * ForestMap.ChunkSize + 5;
            int y1 = (cy + 1) * ForestMap.ChunkSize + 5;
            RefreshEdgesInRegion(x0, y0, x1, y1, instant: false);
            DecorateCleared();
            Vector3 c = Iso((cx + 0.5f) * ForestMap.ChunkSize, (cy + 0.5f) * ForestMap.ChunkSize) + new Vector3(0, 0.55f, 0);
            BurstLeaves(c, 22);
            return true;
        }

        public void BurstChips(Vector3 worldPos, int count = 10)
        {
            BurstLeaves(worldPos, count);
        }

        public bool ChopAtScreen(Vector2 screen)
        {
            if (TryFindChopChunkAtScreen(screen, out int cx, out int cy))
                return ExecuteChopChunk(cx, cy);
            return false;
        }

        void BurstLeaves(Vector3 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("leaf");
                go.transform.SetParent(_fxRoot, false);
                go.transform.position = at + new Vector3(Jit(0.9f), Jit(0.4f), 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _leafSprites[_rng.Next(_leafSprites.Length)];
                sr.sortingOrder = 14000;
                _particles.Add(new Particle { tr = go.transform, sr = sr, v = new Vector3(Jit(1.2f), 0.6f + (float)_rng.NextDouble() * 1.2f, 0f), life = 1.4f + (float)_rng.NextDouble() * 0.6f });
            }
        }

        // ---------------- L6 氛围 ----------------
        void BuildAtmosphere()
        {
            Transform camT = _cam.transform;
            Sprite fog = ForestPlaceholderArt.FogBlob();
            // 极克制的 4 团晴空轻云薄雾（替代旧版 9 团厚重灰雾），保持水世界级日光通透度
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("fog");
                go.transform.SetParent(_fxRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = fog;
                sr.sortingOrder = 15000;
                sr.color = new Color(0.90f, 0.98f, 1f, 0.025f + (float)_rng.NextDouble() * 0.02f);
                float s = 5.5f + (float)_rng.NextDouble() * 3.5f;
                go.transform.localScale = new Vector3(s, s, 1f);
                _fog.Add(go.transform);
            }

            var tint = new GameObject("L6_CoolDaylightTint").AddComponent<SpriteRenderer>();
            tint.sprite = ForestPlaceholderArt.Solid(new Color(0.96f, 0.99f, 1f, 1f));
            tint.color = new Color(1f, 1f, 1f, 0.012f);
            tint.sortingOrder = 20000;
            tint.transform.SetParent(camT, false);
            tint.transform.localPosition = new Vector3(0f, 0f, 10f);
            _tint = tint.transform;

            // 极轻边缘冷蓝呼吸暗角 (0.045)，彻底告别旧版 0.18 沉闷黑边
            var vig = new GameObject("L6_Vignette").AddComponent<SpriteRenderer>();
            vig.sprite = ForestPlaceholderArt.Vignette(new Color(0.08f, 0.18f, 0.24f), 0.045f);
            vig.sortingOrder = 20001;
            vig.transform.SetParent(camT, false);
            vig.transform.localPosition = new Vector3(0f, 0f, 10f);
            _vig = vig.transform;
            SyncCameraOverlays(force: true);
            LayoutFog();
        }

        public void SyncCameraOverlays(bool force = false)
        {
            if (_cam == null) return;
            float ortho = _cam.orthographicSize;
            float aspect = Mathf.Max(0.4f, _cam.aspect);
            if (!force && Mathf.Abs(ortho - _lastSyncedOrtho) < 0.001f && Mathf.Abs(aspect - _lastSyncedAspect) < 0.001f)
                return;

            _lastSyncedOrtho = ortho;
            _lastSyncedAspect = aspect;
            float h = ortho * 2f;
            float w = h * aspect;
            // 随镜头缩放实时同步暖色调遮罩与柔和暗角尺寸，杜绝缩小画面时屏幕中央残留固定黑框！
            if (_tint != null) _tint.localScale = new Vector3(w * 1.35f, h * 1.35f, 1f);
            if (_vig != null) _vig.localScale = new Vector3(w * 1.15f / 2f, h * 1.15f / 2f, 1f);
        }

        void LateUpdate()
        {
            SyncCameraOverlays();
        }

        void LayoutFog()
        {
            for (int i = 0; i < _fog.Count; i++)
            {
                Vector3 c = _cam.transform.position;
                float h = _cam.orthographicSize;
                _fog[i].position = new Vector3(c.x + Jit(h * 0.6f), c.y + Jit(h * 0.9f), 0f);
            }
        }

        public void FrameCamera(Vector2 centerGrid, float orthoSize)
        {
            _cam.orthographicSize = orthoSize;
            Vector3 c = Iso(centerGrid.x, centerGrid.y);
            _cam.transform.position = new Vector3(c.x, c.y, -20f);
            SyncCameraOverlays(force: true);
            LayoutFog();
        }

        /// <summary>当主角走到南侧/前排树冠后方时，仅查询主角周围 5x6 邻域哈希格将遮挡树冠半透明化（零全图遍历，帧耗时 < 0.01ms）。</summary>
        public void UpdateHeroCanopyFade(Vector2 heroWorld, float dt)
        {
            float k = Mathf.Clamp01(dt * 10f);
            Vector2 hg = WorldToGrid(heroWorld);
            int hx = Mathf.FloorToInt(hg.x);
            int hy = Mathf.FloorToInt(hg.y);

            for (int dx = -3; dx <= 2; dx++)
            {
                for (int dy = -3; dy <= 2; dy++)
                {
                    if (!_cellTrees.TryGetValue(Key(hx + dx, hy + dy), out List<TreeInst> list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        TreeInst t = list[i];
                        if (t.tr == null || t.sr == null || !t.tr.gameObject.activeSelf) continue;
                        bool occluding = t.worldPos.y < heroWorld.y - 0.02f &&
                                         (heroWorld.y - t.worldPos.y) < 1.52f &&
                                         Mathf.Abs(t.worldPos.x - heroWorld.x) < 0.58f;
                        if (occluding && _fadedTreeSet.Add(t))
                            _fadedTrees.Add(t);
                    }
                }
            }

            for (int i = _fadedTrees.Count - 1; i >= 0; i--)
            {
                TreeInst t = _fadedTrees[i];
                if (t == null || t.tr == null || t.sr == null || !t.tr.gameObject.activeSelf)
                {
                    _fadedTreeSet.Remove(t);
                    _fadedTrees.RemoveAt(i);
                    continue;
                }

                bool stillOccluding = t.worldPos.y < heroWorld.y - 0.02f &&
                                      (heroWorld.y - t.worldPos.y) < 1.52f &&
                                      Mathf.Abs(t.worldPos.x - heroWorld.x) < 0.58f;
                float targetA = stillOccluding ? 0.45f : 1f;
                t.curAlpha = Mathf.MoveTowards(t.curAlpha, targetA, k);
                t.sr.color = new Color(t.baseColor.r, t.baseColor.g, t.baseColor.b, t.curAlpha);

                if (!stillOccluding && t.curAlpha >= 0.998f)
                {
                    t.curAlpha = 1f;
                    t.sr.color = t.baseColor;
                    _fadedTreeSet.Remove(t);
                    _fadedTrees.RemoveAt(i);
                }
            }
        }

        public void Tick(float dt)
        {
            _t += dt;
            SyncCameraOverlays();
            Map.Tick(dt);

            for (int i = _falling.Count - 1; i >= 0; i--)
            {
                Falling f = _falling[i];
                if (f.delay > 0f)
                {
                    f.delay -= dt;
                    continue;
                }
                f.t += dt;
                float k = Mathf.Clamp01(f.t / 0.48f);
                f.tr.localRotation = Quaternion.Euler(0f, 0f, -f.dir * 85f * k * k);
                float alpha = 1f - Mathf.Clamp01((f.t - 0.42f) / 0.25f);
                f.sr.color = new Color(1f, 1f, 1f, alpha);
                if (f.shadowSr != null)
                    f.shadowSr.color = new Color(1f, 1f, 1f, 1f - k);
                if (f.t > 0.68f)
                {
                    if (f.shadowTr != null) Kill(f.shadowTr.gameObject);
                    Kill(f.tr.gameObject);
                    _falling.RemoveAt(i);
                }
            }

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                p.life -= dt;
                p.v += new Vector3(Mathf.Sin(_t * 3f + i) * 0.6f, -1.6f, 0f) * dt;
                p.tr.position += p.v * dt;
                p.tr.Rotate(0f, 0f, 120f * dt);
                p.sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(p.life));
                if (p.life <= 0f)
                {
                    Kill(p.tr.gameObject);
                    _particles.RemoveAt(i);
                }
            }

            for (int i = 0; i < _fog.Count; i++)
                _fog[i].position += new Vector3(0.06f * dt * (1f + i % 3 * 0.3f), 0f, 0f);

            TickTapRipples(dt);
            TickAmbientMotes(dt);
            TickChimneySmoke(dt);
            TickTreeWobbleAndSway(dt);
            TickBuildBeams(dt);
            TickEdgeWildlife(dt);
            TickRiverLife(dt);
        }

        // ---------------- L0b 《疯狂水世界》级活水游鱼剪影与手绘岸石/芦苇 ----------------
        void BuildRiverLife()
        {
            _riverLifeRoot = Child("L0b_RiverLife");

            Sprite fishSp = ForestArt.Get("river_fish_shadow", () => null);
            if (fishSp != null)
            {
                // 5 条不同水层泳道与巡游范围的水下深蓝游鱼剪影（贴在水面上方、所有建筑/木栈道下方）
                float[,] specs =
                {
                    { 6.8f,  4.8f, 10.6f,  0.10f, 0.34f,  1f, 0.60f },
                    { 9.6f,  7.4f, 13.4f, -0.18f, 0.28f, -1f, 0.52f },
                    { 11.2f, 8.2f, 14.8f,  0.14f, 0.31f,  1f, 0.56f },
                    { 13.8f, 10.8f, 16.8f, -0.06f, 0.26f, -1f, 0.48f },
                    { 8.2f,  5.6f, 12.2f, -0.24f, 0.24f,  1f, 0.44f },
                };
                for (int i = 0; i < specs.GetLength(0); i++)
                {
                    var go = new GameObject("RiverFish_" + i);
                    go.transform.SetParent(_riverLifeRoot, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = fishSp;
                    sr.sortingOrder = -9950;
                    sr.color = new Color(1f, 1f, 1f, 0f);
                    float sc = specs[i, 6];
                    go.transform.localScale = new Vector3(sc, sc, 1f);
                    _riverFish.Add(new RiverFishInst
                    {
                        tr = go.transform,
                        sr = sr,
                        gx = specs[i, 0],
                        minGx = specs[i, 1],
                        maxGx = specs[i, 2],
                        laneOffset = specs[i, 3],
                        speed = specs[i, 4],
                        dir = specs[i, 5],
                        phase = i * 1.45f,
                        baseScale = sc,
                        curAlpha = 0f,
                    });
                }
            }

            Sprite rockSp = ForestArt.Get("river_rock_0", () => null);
            Sprite reedSp = ForestArt.Get("river_reed_0", () => null);
            if (rockSp != null || reedSp != null)
            {
                // 7 处错落手绘苔藓河石与水边香蒲芦苇（严避 13.2,4.6 钓鱼台与畜牧栈道口，随砍林自动露出）
                // 格式: (gx, signedOffsetGrid: +靠近北岸/-靠近南岸, isReed, scale, flipX)
                float[,] props =
                {
                    { 7.2f,  -0.66f, 1f, 0.62f, 0f },
                    { 9.2f,   0.52f, 0f, 0.58f, 0f },
                    { 10.2f, -0.66f, 1f, 0.58f, 0f },
                    { 10.8f, -0.62f, 0f, 0.52f, 1f },
                    { 11.7f,  0.54f, 1f, 0.60f, 1f },
                    { 15.1f, -0.66f, 1f, 0.60f, 0f },
                    { 16.0f,  0.50f, 0f, 0.54f, 0f },
                };
                for (int i = 0; i < props.GetLength(0); i++)
                {
                    bool isReed = props[i, 2] > 0.5f;
                    Sprite sp = isReed ? reedSp : rockSp;
                    if (sp == null) continue;
                    float gx = props[i, 0];
                    float off = props[i, 1];
                    float gy = ForestMap.RiverCenterSum(gx) - gx + off;
                    Vector3 wp = Iso(gx, gy);
                    var go = new GameObject((isReed ? "RiverReed_" : "RiverRock_") + i);
                    go.transform.SetParent(_riverLifeRoot, false);
                    go.transform.localPosition = wp;
                    float sc = props[i, 3];
                    go.transform.localScale = new Vector3(sc, sc, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sp;
                    sr.flipX = props[i, 4] > 0.5f;
                    sr.sortingOrder = isReed ? Mathf.RoundToInt(-wp.y * 100f) : -9080;
                    go.SetActive(false);
                    _riverProps.Add(new RiverPropInst
                    {
                        tr = go.transform,
                        sr = sr,
                        cellX = Mathf.FloorToInt(gx),
                        cellY = Mathf.FloorToInt(gy),
                        isReed = isReed,
                        phase = i * 1.17f,
                        baseScale = sc,
                    });
                }
            }
        }

        void TickRiverLife(float dt)
        {
            if (Map == null) return;
            for (int i = 0; i < _riverFish.Count; i++)
            {
                RiverFishInst f = _riverFish[i];
                if (f.tr == null || f.sr == null) continue;
                f.gx += f.dir * f.speed * dt;
                if (f.gx >= f.maxGx) { f.gx = f.maxGx; f.dir = -1f; }
                else if (f.gx <= f.minGx) { f.gx = f.minGx; f.dir = 1f; }

                float cNow = ForestMap.RiverCenterSum(f.gx);
                float sway = Mathf.Sin(_t * 1.8f + f.phase) * 0.08f;
                float gy = cNow - f.gx + f.laneOffset + sway;
                Vector3 wp = Iso(f.gx, gy);
                f.tr.localPosition = wp;

                // 计算游动切线朝向 + 轻柔摆尾角度
                float nextGx = f.gx + f.dir * 0.12f;
                float nextGy = ForestMap.RiverCenterSum(nextGx) - nextGx + f.laneOffset + sway;
                Vector3 dwp = Iso(nextGx, nextGy) - wp;
                float ang = Mathf.Atan2(dwp.y, dwp.x) * Mathf.Rad2Deg;
                float tailWag = Mathf.Sin(_t * 5.2f + f.phase) * 4.5f;
                f.tr.localRotation = Quaternion.Euler(0f, 0f, ang + tailWag);

                // 仅在已开垦的敞亮河段自然浮现，游入林荫区自动淡出不穿帮
                float forestCover = Map.At(Mathf.FloorToInt(f.gx), Mathf.FloorToInt(gy));
                float targetA = forestCover < 0.35f ? 0.82f : 0f;
                f.curAlpha = Mathf.MoveTowards(f.curAlpha, targetA, dt * 1.6f);
                f.sr.color = new Color(1f, 1f, 1f, f.curAlpha);
            }

            for (int i = 0; i < _riverProps.Count; i++)
            {
                RiverPropInst p = _riverProps[i];
                if (p.tr == null) continue;
                bool vis = Map.At(p.cellX, p.cellY) < 0.35f;
                if (p.tr.gameObject.activeSelf != vis) p.tr.gameObject.SetActive(vis);
                if (vis && p.isReed)
                {
                    float swayDeg = Mathf.Sin(_t * 1.9f + p.phase) * 2.8f;
                    p.tr.localRotation = Quaternion.Euler(0f, 0f, swayDeg);
                }
            }
        }

        public void SetChimneySmokeAnchors(List<Vector3> worldAnchors)
        {
            _smokeAnchors.Clear();
            if (worldAnchors == null) return;
            for (int i = 0; i < worldAnchors.Count && i < 6; i++)
                _smokeAnchors.Add(worldAnchors[i]);
        }

        public void PlayTreeHitWobble(float gx, float gy)
        {
            int cx = Mathf.FloorToInt(gx);
            int cy = Mathf.FloorToInt(gy);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (!_cellTrees.TryGetValue(Key(cx + dx, cy + dy), out List<TreeInst> list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        TreeInst t = list[i];
                        if (t == null || t.tr == null || !t.tr.gameObject.activeSelf) continue;
                        float d2 = (t.gx - gx) * (t.gx - gx) + (t.gy - gy) * (t.gy - gy);
                        if (d2 <= 1.25f)
                        {
                            t.wobbleTimer = 0.16f;
                            if (!_wobblingTrees.Contains(t)) _wobblingTrees.Add(t);
                        }
                    }
                }
            }
        }

        public void PlayBuildCompleteFx(float gx, float gy)
        {
            if (_fxRoot == null) return;
            Vector3 worldPos = Iso(gx, gy);
            BuildBeamFx fx = null;
            for (int i = 0; i < _buildBeams.Count; i++)
                if (!_buildBeams[i].active) { fx = _buildBeams[i]; break; }
            if (fx == null)
            {
                var go = new GameObject("BuildGoldHalo");
                go.transform.SetParent(_fxRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                // 使用柔和径向羽化光晕替代实心纯色矩形，彻底杜绝建筑落成时一闪而过的硬边黄框！
                sr.sprite = ForestPlaceholderArt.FogBlob();
                sr.sortingOrder = 16200;
                fx = new BuildBeamFx { tr = go.transform, sr = sr };
                _buildBeams.Add(fx);
            }
            fx.active = true;
            fx.age = 0f;
            fx.tr.position = worldPos + new Vector3(0f, 0.52f, 0f);
            fx.tr.localScale = new Vector3(0.85f, 0.65f, 1f);
            fx.sr.color = new Color(1f, 0.93f, 0.62f, 0.52f);
            fx.tr.gameObject.SetActive(true);
            BurstChips(worldPos + new Vector3(0f, 0.55f, 0f), 14);
            ForestAudioManager.Play(GameSfx.BuildComplete, 0.88f, 0.03f, 0.08f);
        }

        void TickAmbientMotes(float dt)
        {
            if (_fxRoot == null || _cam == null) return;
            if (_ambientMotes.Count == 0)
            {
                Sprite sp = (_leafSprites != null && _leafSprites.Length > 0) ? _leafSprites[0] : (ForestComicUiSkin.WhiteSoftCircle ?? ForestPlaceholderArt.FogBlob());
                for (int i = 0; i < 8; i++)
                {
                    var go = new GameObject("AmbientMote_" + i);
                    go.transform.SetParent(_fxRoot, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sp;
                    sr.sortingOrder = 15200;
                    bool isGlow = i % 2 == 0;
                    sr.color = isGlow ? new Color(0.95f, 0.98f, 0.84f, 0.52f) : new Color(0.66f, 0.86f, 0.62f, 0.62f);
                    float sc = isGlow ? 0.16f + (i % 3) * 0.04f : 0.24f + (i % 2) * 0.06f;
                    go.transform.localScale = new Vector3(sc, sc, 1f);
                    _ambientMotes.Add(new AmbientMote
                    {
                        tr = go.transform,
                        sr = sr,
                        offset = new Vector2(Jit(4.2f), Jit(6.4f)),
                        speed = 0.28f + (i % 4) * 0.09f,
                        phase = i * 1.13f,
                    });
                }
            }
            Vector3 c = _cam.transform.position;
            float spanX = Mathf.Max(3.5f, _cam.orthographicSize * _cam.aspect * 1.15f);
            float spanY = Mathf.Max(4.5f, _cam.orthographicSize * 1.15f);
            for (int i = 0; i < _ambientMotes.Count; i++)
            {
                AmbientMote m = _ambientMotes[i];
                if (m.tr == null) continue;
                m.offset.x += Mathf.Sin(_t * 0.7f + m.phase) * 0.24f * dt + 0.14f * dt;
                m.offset.y -= m.speed * dt;
                if (m.offset.y < -spanY) m.offset.y = spanY;
                if (m.offset.x > spanX) m.offset.x = -spanX;
                m.tr.position = new Vector3(c.x + m.offset.x, c.y + m.offset.y, 0f);
                m.tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_t * 1.5f + m.phase) * 28f);
            }
        }

        void TickChimneySmoke(float dt)
        {
            if (_fxRoot == null) return;
            if (_smokeAnchors.Count > 0)
            {
                _smokeSpawnTimer -= dt;
                if (_smokeSpawnTimer <= 0f)
                {
                    _smokeSpawnTimer = 0.48f;
                    Vector3 anchor = _smokeAnchors[_rng.Next(_smokeAnchors.Count)];
                    ChimneyPuff puff = null;
                    for (int i = 0; i < _smokePool.Count; i++)
                        if (!_smokePool[i].active) { puff = _smokePool[i]; break; }
                    if (puff == null && _smokePool.Count < 12)
                    {
                        var go = new GameObject("ChimneySmoke");
                        go.transform.SetParent(_fxRoot, false);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = ForestComicUiSkin.WhiteSoftCircle ?? ForestPlaceholderArt.FogBlob();
                        sr.sortingOrder = 14800;
                        puff = new ChimneyPuff { tr = go.transform, sr = sr };
                        _smokePool.Add(puff);
                    }
                    if (puff != null)
                    {
                        puff.active = true;
                        puff.age = 0f;
                        puff.life = 1.65f + (float)_rng.NextDouble() * 0.45f;
                        puff.origin = anchor + new Vector3(Jit(0.06f), 0f, 0f);
                        puff.driftX = 0.16f + (float)_rng.NextDouble() * 0.14f;
                        puff.tr.position = puff.origin;
                        puff.tr.localScale = new Vector3(0.16f, 0.16f, 1f);
                        puff.sr.color = new Color(0.95f, 0.97f, 1f, 0.56f);
                        puff.tr.gameObject.SetActive(true);
                    }
                }
            }
            for (int i = 0; i < _smokePool.Count; i++)
            {
                ChimneyPuff p = _smokePool[i];
                if (!p.active || p.tr == null) continue;
                p.age += dt;
                float u = Mathf.Clamp01(p.age / p.life);
                float rise = u * 0.92f;
                float sway = Mathf.Sin(u * 5.2f + i) * 0.08f + u * p.driftX;
                p.tr.position = p.origin + new Vector3(sway, rise, 0f);
                float sc = Mathf.Lerp(0.16f, 0.46f, u);
                p.tr.localScale = new Vector3(sc, sc * 0.85f, 1f);
                float a = u < 0.2f ? (u / 0.2f) * 0.52f : (1f - (u - 0.2f) / 0.8f) * 0.52f;
                p.sr.color = new Color(0.96f, 0.98f, 1f, Mathf.Max(0f, a));
                if (u >= 1f)
                {
                    p.active = false;
                    p.tr.gameObject.SetActive(false);
                }
            }
        }

        void TickTreeWobbleAndSway(float dt)
        {
            for (int i = _wobblingTrees.Count - 1; i >= 0; i--)
            {
                TreeInst t = _wobblingTrees[i];
                if (t == null || t.tr == null || !t.tr.gameObject.activeSelf)
                {
                    _wobblingTrees.RemoveAt(i);
                    continue;
                }
                t.wobbleTimer -= dt;
                if (t.wobbleTimer <= 0f)
                {
                    t.wobbleTimer = 0f;
                    t.tr.localRotation = Quaternion.identity;
                    _wobblingTrees.RemoveAt(i);
                }
                else
                {
                    float u = t.wobbleTimer / 0.16f;
                    float deg = Mathf.Sin((1f - u) * Mathf.PI * 3.5f) * 9.5f * u;
                    t.tr.localRotation = Quaternion.Euler(0f, 0f, deg);
                }
            }

            if (_cam == null) return;
            Vector2 centerGrid = WorldToGrid(_cam.transform.position);
            int cgx = Mathf.RoundToInt(centerGrid.x);
            int cgy = Mathf.RoundToInt(centerGrid.y);
            for (int dx = -7; dx <= 7; dx++)
            {
                for (int dy = -7; dy <= 7; dy++)
                {
                    if (!_cellTrees.TryGetValue(Key(cgx + dx, cgy + dy), out List<TreeInst> list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        TreeInst t = list[i];
                        if (t == null || t.tr == null || t.wobbleTimer > 0f || !t.tr.gameObject.activeSelf) continue;
                        float deg = Mathf.Sin(_t * 1.45f + t.gx * 0.7f + t.gy * 0.5f) * 1.85f;
                        t.tr.localRotation = Quaternion.Euler(0f, 0f, deg);
                    }
                }
            }
        }

        void TickBuildBeams(float dt)
        {
            for (int i = 0; i < _buildBeams.Count; i++)
            {
                BuildBeamFx fx = _buildBeams[i];
                if (!fx.active || fx.tr == null) continue;
                fx.age += dt;
                float u = Mathf.Clamp01(fx.age / 0.52f);
                float ease = 1f - (1f - u) * (1f - u);
                float w = Mathf.Lerp(0.85f, 2.05f, ease);
                float h = Mathf.Lerp(0.65f, 1.48f, ease);
                fx.tr.localScale = new Vector3(w, h, 1f);
                float fade = (1f - u) * (1f - u);
                fx.sr.color = new Color(1f, 0.94f, 0.64f, fade * 0.48f);
                if (u >= 1f)
                {
                    fx.active = false;
                    fx.tr.gameObject.SetActive(false);
                }
            }
        }

        public void SpawnTapRipple(Vector3 worldPos)
        {
            if (_fxRoot == null) return;
            TapRippleFx fx = null;
            for (int i = 0; i < _tapRipples.Count; i++)
            {
                if (!_tapRipples[i].active) { fx = _tapRipples[i]; break; }
            }
            if (fx == null)
            {
                var go = new GameObject("TapRipple");
                go.transform.SetParent(_fxRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ForestComicUiSkin.WhiteSoftCircle ?? ForestPlaceholderArt.FogBlob();
                sr.sortingOrder = 14500;
                fx = new TapRippleFx { tr = go.transform, sr = sr };
                _tapRipples.Add(fx);
            }
            fx.active = true;
            fx.age = 0f;
            fx.tr.position = new Vector3(worldPos.x, worldPos.y, 0f);
            fx.tr.localScale = new Vector3(0.18f, 0.12f, 1f);
            fx.sr.color = new Color(0.75f, 0.98f, 0.90f, 0.92f);
            fx.tr.gameObject.SetActive(true);
        }

        void TickTapRipples(float dt)
        {
            for (int i = 0; i < _tapRipples.Count; i++)
            {
                TapRippleFx fx = _tapRipples[i];
                if (!fx.active || fx.tr == null) continue;
                fx.age += dt;
                float u = Mathf.Clamp01(fx.age / 0.32f);
                float sc = Mathf.Lerp(0.22f, 0.85f, 1f - (1f - u) * (1f - u));
                fx.tr.localScale = new Vector3(sc, sc * 0.65f, 1f);
                fx.sr.color = new Color(0.75f, 0.98f, 0.90f, (1f - u) * 0.88f);
                if (u >= 1f)
                {
                    fx.active = false;
                    fx.tr.gameObject.SetActive(false);
                }
            }
        }

        // ---------------- L4 林缘动态野生鹿猪巡游与啃草 ----------------
        void SyncEdgeWildlifeAnchors()
        {
            if (Map == null || _moduleRoot == null) return;

            const int desiredCount = 2;
            while (_edgeWildlife.Count < desiredCount)
            {
                int idx = _edgeWildlife.Count;
                bool isDeer = idx % 2 == 0;
                Sprite fallback = ForestArt.Get(isDeer ? "deer" : "boar", () => ForestPlaceholderArt.Survivor(9));
                string stripKey = isDeer ? "anim_deer" : "anim_boar";
                var fb = new ForestSpriteFlipbook(
                    stripKey,
                    frameCount: 3,
                    mode: FlipbookPlayMode.PingPongAll,
                    fps: 5.5f,
                    fallbackSprite: fallback,
                    ppu: 256f,
                    pivotY: 0.08f,
                    phaseOffset: idx * 1.35f);

                var go = new GameObject(isDeer ? "EdgeWildDeer_" + idx : "EdgeWildBoar_" + idx);
                go.transform.SetParent(_moduleRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                fb.ApplyTo(sr, 0f, moving: true);

                float baseSc = isDeer ? 0.92f : 0.88f;
                go.transform.localScale = new Vector3(baseSc, baseSc, 1f);
                GameObject sh = CreateShadow(0f, 0f, isDeer ? 0.54f : 0.56f, 0.48f);

                var inst = new EdgeWildlifeInst
                {
                    isDeer = isDeer,
                    anchorGrid = Vector2.zero,
                    patrolTangentWorld = new Vector2(0.88f, 0.44f).normalized,
                    offset = 0f,
                    targetOffset = idx % 2 == 0 ? 0.45f : -0.45f,
                    pauseTimer = 0.8f + idx * 1.1f,
                    respawnCooldown = 0f,
                    phase = idx * 2.1f,
                    baseScale = baseSc,
                    tr = go.transform,
                    sr = sr,
                    shadowGo = sh,
                    flipbook = fb,
                };

                if (!TryAssignEdgeWildlifeSpot(inst, idx))
                {
                    go.SetActive(false);
                    if (sh != null) sh.SetActive(false);
                }
                _edgeWildlife.Add(inst);
            }

            for (int i = 0; i < _edgeWildlife.Count; i++)
            {
                EdgeWildlifeInst inst = _edgeWildlife[i];
                if (inst.respawnCooldown > 0f) continue;
                bool valid = inst.anchorGrid.sqrMagnitude > 0.1f && IsValidEdgeWildlifeCell(
                    Mathf.FloorToInt(inst.anchorGrid.x),
                    Mathf.FloorToInt(inst.anchorGrid.y));
                if (!valid)
                {
                    bool placed = TryAssignEdgeWildlifeSpot(inst, i);
                    if (inst.tr != null) inst.tr.gameObject.SetActive(placed);
                    if (inst.shadowGo != null) inst.shadowGo.SetActive(placed);
                }
            }
        }

        bool IsValidEdgeWildlifeCell(int x, int y)
        {
            if (x < 1 || y < 1 || x >= ForestMap.N - 1 || y >= ForestMap.N - 1) return false;
            if (!Map.IsCleared(x, y) || ForestMap.IsNearRiver(x, y)) return false;
            if (_occupied.Contains(Key(x, y))) return false;
            // 避开核心起步建筑广场，专驻林缘草坡自然觅食
            if (x >= 13 && x <= 20 && y >= 17 && y <= 21) return false;
            bool touchesForest = !Map.IsCleared(x - 1, y) || !Map.IsCleared(x + 1, y) ||
                                 !Map.IsCleared(x, y - 1) || !Map.IsCleared(x, y + 1);
            return touchesForest;
        }

        bool TryAssignEdgeWildlifeSpot(EdgeWildlifeInst inst, int slotIndex)
        {
            var candidates = new List<Vector2Int>(32);
            for (int x = 2; x < ForestMap.N - 2; x++)
            {
                for (int y = 2; y < ForestMap.N - 2; y++)
                {
                    if (IsValidEdgeWildlifeCell(x, y))
                        candidates.Add(new Vector2Int(x, y));
                }
            }
            if (candidates.Count == 0) return false;

            // 让多只林缘野生动物自然分散在不同方位林缘
            int pickIdx = ((slotIndex * 11) + _rng.Next(candidates.Count)) % candidates.Count;
            for (int attempt = 0; attempt < candidates.Count; attempt++)
            {
                Vector2Int c = candidates[(pickIdx + attempt) % candidates.Count];
                Vector2 g = new Vector2(c.x + 0.5f, c.y + 0.5f);
                bool tooClose = false;
                for (int k = 0; k < _edgeWildlife.Count; k++)
                {
                    if (_edgeWildlife[k] == inst || _edgeWildlife[k].tr == null || !_edgeWildlife[k].tr.gameObject.activeSelf)
                        continue;
                    if (Vector2.Distance(_edgeWildlife[k].anchorGrid, g) < 4.2f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                inst.anchorGrid = g;
                // 选取两端都在已开垦草地内的巡游切线方向（±0.45 世界单位往返）
                Vector2 baseW = Iso(g.x, g.y);
                Vector2[] dirs =
                {
                    new Vector2(0.894f, 0.447f),
                    new Vector2(0.894f, -0.447f),
                    new Vector2(1f, 0f),
                };
                inst.patrolTangentWorld = dirs[slotIndex % dirs.Length];
                for (int d = 0; d < dirs.Length; d++)
                {
                    Vector2 td = dirs[(slotIndex + d) % dirs.Length];
                    Vector2 gA = WorldToGrid(baseW + td * 0.45f);
                    Vector2 gB = WorldToGrid(baseW - td * 0.45f);
                    if (Map.IsCleared(Mathf.FloorToInt(gA.x), Mathf.FloorToInt(gA.y)) &&
                        Map.IsCleared(Mathf.FloorToInt(gB.x), Mathf.FloorToInt(gB.y)))
                    {
                        inst.patrolTangentWorld = td;
                        break;
                    }
                }
                inst.offset = 0f;
                inst.targetOffset = slotIndex % 2 == 0 ? 0.45f : -0.45f;
                Vector3 wp = Iso(g.x, g.y);
                if (inst.tr != null)
                {
                    inst.tr.gameObject.SetActive(true);
                    inst.tr.localPosition = wp;
                    inst.sr.sortingOrder = Mathf.RoundToInt(-wp.y * 100f) + 2;
                }
                if (inst.shadowGo != null)
                {
                    inst.shadowGo.SetActive(true);
                    inst.shadowGo.transform.localPosition = wp;
                }
                return true;
            }
            return false;
        }

        void TickEdgeWildlife(float dt)
        {
            for (int i = 0; i < _edgeWildlife.Count; i++)
            {
                EdgeWildlifeInst a = _edgeWildlife[i];
                if (a.respawnCooldown > 0f)
                {
                    a.respawnCooldown -= dt;
                    if (a.respawnCooldown <= 0f)
                    {
                        bool placed = TryAssignEdgeWildlifeSpot(a, i);
                        if (a.tr != null) a.tr.gameObject.SetActive(placed);
                        if (a.shadowGo != null) a.shadowGo.SetActive(placed);
                    }
                    continue;
                }

                if (a.tr == null || !a.tr.gameObject.activeSelf) continue;
                a.phase += dt;

                Vector2 baseW = Iso(a.anchorGrid.x, a.anchorGrid.y);
                bool movingNow = false;

                if (a.pauseTimer > 0f)
                {
                    a.pauseTimer -= dt;
                    a.flipbook?.ApplyTo(a.sr, dt, moving: true, speedMul: 0.48f);
                    float br = Mathf.Sin(a.phase * 3.1f) * 0.014f;
                    a.tr.localScale = new Vector3(a.baseScale * (1f - br * 0.6f), a.baseScale * (1f + br), 1f);
                    if (a.pauseTimer <= 0f)
                        a.targetOffset = a.offset >= 0f ? -0.45f : 0.45f;
                }
                else
                {
                    float prevOff = a.offset;
                    a.offset = Mathf.MoveTowards(a.offset, a.targetOffset, 0.34f * dt);
                    Vector2 candW = baseW + a.patrolTangentWorld * a.offset;
                    Vector2 cg = WorldToGrid(candW);
                    if (!Map.IsCleared(Mathf.FloorToInt(cg.x), Mathf.FloorToInt(cg.y)) ||
                        ForestMap.RiverDistance(cg.x, cg.y) < 1.35f)
                    {
                        a.offset = prevOff;
                        a.pauseTimer = 1.8f + (float)_rng.NextDouble() * 1.4f;
                    }
                    else
                    {
                        float deltaX = (a.patrolTangentWorld.x * (a.targetOffset - prevOff));
                        if (Mathf.Abs(deltaX) > 0.0001f)
                            a.sr.flipX = deltaX > 0f;
                        movingNow = Mathf.Abs(a.offset - prevOff) > 0.00005f;
                        if (Mathf.Abs(a.offset - a.targetOffset) < 0.01f)
                            a.pauseTimer = 1.9f + (float)_rng.NextDouble() * 1.8f;
                    }

                    a.flipbook?.ApplyTo(a.sr, dt, moving: true, speedMul: movingNow ? 1.08f : 0.48f);
                    a.tr.localScale = new Vector3(a.baseScale, a.baseScale, 1f);
                }

                Vector2 curW = baseW + a.patrolTangentWorld * a.offset;
                float hop = movingNow ? Mathf.Abs(Mathf.Sin(a.phase * 7.8f)) * 0.024f : 0f;
                a.tr.localPosition = new Vector3(curW.x, curW.y + hop, 0f);
                a.sr.sortingOrder = Mathf.RoundToInt(-curW.y * 100f) + 2;
                if (a.shadowGo != null)
                    a.shadowGo.transform.localPosition = new Vector3(curW.x, curW.y, 0f);
            }
        }

        public bool TryHuntEdgeWildlifeAtWorld(Vector2 worldClick, float hitRadius, out Vector2 huntedGrid)
        {
            for (int i = 0; i < _edgeWildlife.Count; i++)
            {
                EdgeWildlifeInst a = _edgeWildlife[i];
                if (a.respawnCooldown > 0f || a.tr == null || !a.tr.gameObject.activeSelf) continue;
                Vector2 center = (Vector2)a.tr.localPosition + new Vector2(0f, 0.24f);
                if (Vector2.Distance(worldClick, center) <= hitRadius)
                {
                    huntedGrid = WorldToGrid(a.tr.localPosition);
                    BurstLeaves(a.tr.localPosition + new Vector3(0f, 0.28f, 0f), 10);
                    a.tr.gameObject.SetActive(false);
                    if (a.shadowGo != null) a.shadowGo.SetActive(false);
                    a.respawnCooldown = 18f + (float)_rng.NextDouble() * 8f;
                    return true;
                }
            }
            huntedGrid = Vector2.zero;
            return false;
        }

        static void Kill(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }
    }
}
