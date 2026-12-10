using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 真 360° 丝滑转向 · 美漫厚黑描边三阶赛璐璐 3D 武装战车（RenderTexture 离屏 4x MSAA 合成）：
    /// - 置于离屏灯光舞台 (420, 420, 0)，经 Euler(-30°, 0, 0) 严格映射为 2:1 等距俯视透视 (sin30° = 0.5)，
    ///   任意摇杆方向 (dx, dy) 对应 3D 航向 Atan2(dx, dy * 2f)，车头与行驶轨迹 360° 100% 严丝合缝零溜冰！
    /// - 包含：四轮独立越野花纹滚动、前双轮 Ackermann 随动转向偏转、弹簧悬挂加减速俯仰与过弯侧倾、
    ///   三阶装甲涂装进化、镂空皮卡车斗内真实遮挡的 7 层物资木箱/蓝桶、前置破障尖刺铲、
    ///   贴合 3D 水平面旋转的双侧圆锯/喷火罐、以及 360° 独立旋转后坐力车顶炮塔。
    /// - 输出至 512x512 ARGB32 4xMSAA RenderTexture 并挂在主场景预乘 Alpha 面片上，完美参与建筑与尸潮 Y-Sort！
    /// </summary>
    public sealed class ForestCityToonTruckRig
    {
        sealed class ComicMeshBuilder
        {
            readonly List<Vector3> _verts = new List<Vector3>(512);
            readonly List<Vector3> _norms = new List<Vector3>(512);
            readonly List<Vector2> _uvs = new List<Vector2>(512);
            readonly List<Vector2> _uv2s = new List<Vector2>(512);
            readonly List<Color> _cols = new List<Color>(512);
            readonly List<int> _tris = new List<int>(1024);

            // UV quadrant rects in our 2x2 procedural comic trim sheet:
            // (0,0) = Brushed Metal + Rivet Seam, (1,0) = Hazard Stripes, (0,1) = Crate Wood, (1,1) = Tire Tread
            public static readonly Rect UvMetal = new Rect(0.03f, 0.03f, 0.44f, 0.44f);
            public static readonly Rect UvHazard = new Rect(0.53f, 0.03f, 0.44f, 0.44f);
            public static readonly Rect UvWood = new Rect(0.03f, 0.53f, 0.44f, 0.44f);
            public static readonly Rect UvTread = new Rect(0.52f, 0.52f, 0.46f, 0.46f);
            public static readonly Rect UvPlain = new Rect(0.18f, 0.18f, 0.12f, 0.12f);

            public void Clear()
            {
                _verts.Clear(); _norms.Clear(); _uvs.Clear(); _uv2s.Clear(); _cols.Clear(); _tris.Clear();
            }

            public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color col, Rect uvRect, float emission = 0f, float rimBoost = 0.35f)
            {
                Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                if (n.sqrMagnitude < 0.001f) n = Vector3.up;
                int b = _verts.Count;
                _verts.Add(p0); _verts.Add(p1); _verts.Add(p2); _verts.Add(p3);
                _norms.Add(n); _norms.Add(n); _norms.Add(n); _norms.Add(n);
                _uvs.Add(new Vector2(uvRect.xMin, uvRect.yMin));
                _uvs.Add(new Vector2(uvRect.xMin, uvRect.yMax));
                _uvs.Add(new Vector2(uvRect.xMax, uvRect.yMax));
                _uvs.Add(new Vector2(uvRect.xMax, uvRect.yMin));
                Vector2 u2 = new Vector2(emission, rimBoost);
                _uv2s.Add(u2); _uv2s.Add(u2); _uv2s.Add(u2); _uv2s.Add(u2);
                _cols.Add(col); _cols.Add(col); _cols.Add(col); _cols.Add(col);
                _tris.Add(b); _tris.Add(b + 1); _tris.Add(b + 2);
                _tris.Add(b); _tris.Add(b + 2); _tris.Add(b + 3);
            }

            /// <summary>构建带上下不等宽梯形斜切（塑造流线引擎盖、斜挡风驾驶室、外扩轮眉）的 6 面体。</summary>
            public void AddTaperedBox(
                Vector3 center, Vector3 bottomSize, Vector3 topSize, Vector3 topOffset,
                Color col, Rect sideUv, Rect topUv, float outlineWeight = 0.85f, float emission = 0f, float rim = 0.4f)
            {
                Color c = new Color(col.r, col.g, col.b, outlineWeight);
                float bx = bottomSize.x * 0.5f, bz = bottomSize.z * 0.5f, hy = bottomSize.y * 0.5f;
                float tx = topSize.x * 0.5f, tz = topSize.z * 0.5f;

                Vector3 b0 = center + new Vector3(-bx, -hy, -bz);
                Vector3 b1 = center + new Vector3(bx, -hy, -bz);
                Vector3 b2 = center + new Vector3(bx, -hy, bz);
                Vector3 b3 = center + new Vector3(-bx, -hy, bz);

                Vector3 tc = center + new Vector3(topOffset.x, hy + topOffset.y, topOffset.z);
                Vector3 t0 = tc + new Vector3(-tx, 0f, -tz);
                Vector3 t1 = tc + new Vector3(tx, 0f, -tz);
                Vector3 t2 = tc + new Vector3(tx, 0f, tz);
                Vector3 t3 = tc + new Vector3(-tx, 0f, tz);

                // Top (+Y), Bottom (-Y), Front (+Z), Back (-Z), Right (+X), Left (-X)
                AddQuad(t0, t3, t2, t1, c, topUv, emission, rim);
                AddQuad(b1, b2, b3, b0, c, UvPlain, 0f, 0f);
                AddQuad(b3, b2, t2, t3, c, sideUv, emission, rim);
                AddQuad(b1, b0, t0, t1, c, sideUv, emission, rim);
                AddQuad(b2, b1, t1, t2, c, sideUv, emission, rim);
                AddQuad(b0, b3, t3, t0, c, sideUv, emission, rim);
            }

            public void AddBox(Vector3 center, Vector3 size, Color col, Rect uvRect, float outlineWeight = 0.8f, float emission = 0f, float rim = 0.35f)
            {
                AddTaperedBox(center, size, size, Vector3.zero, col, uvRect, uvRect, outlineWeight, emission, rim);
            }

            /// <summary>沿 X 轴（车轮旋转轴）或 Z 轴（炮管轴）或 Y 轴构建多棱圆柱。</summary>
            public void AddCylinderAlongX(Vector3 center, float radius, float width, int segs, Color sideCol, Color capCol, Rect sideUv, float outlineWeight = 0.75f, float emission = 0f)
            {
                Color sc = new Color(sideCol.r, sideCol.g, sideCol.b, outlineWeight);
                Color cc = new Color(capCol.r, capCol.g, capCol.b, outlineWeight * 0.8f);
                float hx = width * 0.5f;
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                    Vector3 r0 = new Vector3(0f, Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius);
                    Vector3 r1 = new Vector3(0f, Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius);

                    Vector3 L0 = center + new Vector3(-hx, r0.y, r0.z);
                    Vector3 L1 = center + new Vector3(-hx, r1.y, r1.z);
                    Vector3 R0 = center + new Vector3(hx, r0.y, r0.z);
                    Vector3 R1 = center + new Vector3(hx, r1.y, r1.z);

                    AddQuad(L0, L1, R1, R0, sc, sideUv, emission, 0.25f);

                    // Left & Right Caps
                    int bL = _verts.Count;
                    Vector3 cL = center + new Vector3(-hx, 0f, 0f);
                    _verts.Add(cL); _verts.Add(L1); _verts.Add(L0);
                    _norms.Add(Vector3.left); _norms.Add(Vector3.left); _norms.Add(Vector3.left);
                    _uvs.Add(UvPlain.center); _uvs.Add(UvPlain.min); _uvs.Add(UvPlain.max);
                    Vector2 u2 = new Vector2(emission, 0.3f);
                    _uv2s.Add(u2); _uv2s.Add(u2); _uv2s.Add(u2);
                    _cols.Add(cc); _cols.Add(cc); _cols.Add(cc);
                    _tris.Add(bL); _tris.Add(bL + 1); _tris.Add(bL + 2);

                    int bR = _verts.Count;
                    Vector3 cR = center + new Vector3(hx, 0f, 0f);
                    _verts.Add(cR); _verts.Add(R0); _verts.Add(R1);
                    _norms.Add(Vector3.right); _norms.Add(Vector3.right); _norms.Add(Vector3.right);
                    _uvs.Add(UvPlain.center); _uvs.Add(UvPlain.min); _uvs.Add(UvPlain.max);
                    _uv2s.Add(u2); _uv2s.Add(u2); _uv2s.Add(u2);
                    _cols.Add(cc); _cols.Add(cc); _cols.Add(cc);
                    _tris.Add(bR); _tris.Add(bR + 1); _tris.Add(bR + 2);
                }
            }

            public void AddCylinderAlongZ(Vector3 center, float radius, float length, int segs, Color col, float outlineWeight = 0.65f, float emission = 0f)
            {
                Color c = new Color(col.r, col.g, col.b, outlineWeight);
                float hz = length * 0.5f;
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                    Vector3 r0 = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0f);
                    Vector3 r1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                    Vector3 B0 = center + r0 + new Vector3(0f, 0f, -hz);
                    Vector3 B1 = center + r1 + new Vector3(0f, 0f, -hz);
                    Vector3 F0 = center + r0 + new Vector3(0f, 0f, hz);
                    Vector3 F1 = center + r1 + new Vector3(0f, 0f, hz);
                    AddQuad(B0, B1, F1, F0, c, UvPlain, emission, 0.5f);

                    int bf = _verts.Count;
                    Vector3 cF = center + new Vector3(0f, 0f, hz);
                    _verts.Add(cF); _verts.Add(F1); _verts.Add(F0);
                    _norms.Add(Vector3.forward); _norms.Add(Vector3.forward); _norms.Add(Vector3.forward);
                    _uvs.Add(UvPlain.center); _uvs.Add(UvPlain.min); _uvs.Add(UvPlain.max);
                    Vector2 u2 = new Vector2(emission, 0.5f);
                    _uv2s.Add(u2); _uv2s.Add(u2); _uv2s.Add(u2);
                    _cols.Add(c); _cols.Add(c); _cols.Add(c);
                    _tris.Add(bf); _tris.Add(bf + 1); _tris.Add(bf + 2);
                }
            }

            public void AddSawDiscHorizontal(Vector3 center, float innerR, float outerR, float thickness, int teeth, Color bladeCol, Color hubCol)
            {
                Color bc = new Color(bladeCol.r, bladeCol.g, bladeCol.b, 0.72f);
                float hy = thickness * 0.5f;
                int steps = teeth * 2;
                for (int i = 0; i < steps; i++)
                {
                    float a0 = (i / (float)steps) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)steps) * Mathf.PI * 2f;
                    float r0 = (i % 2 == 0) ? outerR : innerR;
                    float r1 = ((i + 1) % 2 == 0) ? outerR : innerR;
                    Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * r0, hy, Mathf.Sin(a0) * r0);
                    Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * r1, hy, Mathf.Sin(a1) * r1);
                    Vector3 q0 = center + new Vector3(Mathf.Cos(a0) * r0, -hy, Mathf.Sin(a0) * r0);
                    Vector3 q1 = center + new Vector3(Mathf.Cos(a1) * r1, -hy, Mathf.Sin(a1) * r1);
                    Vector3 ct = center + new Vector3(0f, hy, 0f);

                    int bt = _verts.Count;
                    _verts.Add(ct); _verts.Add(p0); _verts.Add(p1);
                    _norms.Add(Vector3.up); _norms.Add(Vector3.up); _norms.Add(Vector3.up);
                    _uvs.Add(UvPlain.center); _uvs.Add(UvPlain.min); _uvs.Add(UvPlain.max);
                    Vector2 u2 = new Vector2(0.15f, 0.85f);
                    _uv2s.Add(u2); _uv2s.Add(u2); _uv2s.Add(u2);
                    _cols.Add(bc); _cols.Add(bc); _cols.Add(bc);
                    _tris.Add(bt); _tris.Add(bt + 1); _tris.Add(bt + 2);

                    AddQuad(q0, q1, p1, p0, bc, UvPlain, 0.1f, 0.7f);
                }
                AddBox(center + new Vector3(0f, 0.02f, 0f), new Vector3(innerR * 0.9f, thickness * 2.2f, innerR * 0.9f), hubCol, UvPlain, 0.6f, 0.2f, 0.6f);
            }

            /// <summary>烘焙网格，并将共点顶点的平滑平均法线写入 TANGENT.xyz，确保 Inverted-Hull 漫画黑描边 100% 严丝合缝不断裂！</summary>
            public Mesh Bake(string name)
            {
                var m = new Mesh { name = name };
                int n = _verts.Count;
                var smoothMap = new Dictionary<Vector3Int, Vector3>(n);
                for (int i = 0; i < n; i++)
                {
                    Vector3 v = _verts[i];
                    var key = new Vector3Int(Mathf.RoundToInt(v.x * 1000f), Mathf.RoundToInt(v.y * 1000f), Mathf.RoundToInt(v.z * 1000f));
                    if (smoothMap.TryGetValue(key, out Vector3 acc))
                        smoothMap[key] = acc + _norms[i];
                    else
                        smoothMap[key] = _norms[i];
                }
                var tangents = new Vector4[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 v = _verts[i];
                    var key = new Vector3Int(Mathf.RoundToInt(v.x * 1000f), Mathf.RoundToInt(v.y * 1000f), Mathf.RoundToInt(v.z * 1000f));
                    Vector3 sn = smoothMap[key].normalized;
                    if (sn.sqrMagnitude < 0.01f) sn = _norms[i];
                    tangents[i] = new Vector4(sn.x, sn.y, sn.z, 1f);
                }

                m.SetVertices(_verts);
                m.SetNormals(_norms);
                m.SetTangents(tangents);
                m.SetUVs(0, _uvs);
                m.SetUVs(1, _uv2s);
                m.SetColors(_cols);
                m.SetTriangles(_tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        const int RtResolution = 1024;
        public enum TruckVisualMode
        {
            Auto = 0,
            Procedural3D = 1,
            Model3D_B1 = 2,
            Turntable32_B2 = 3,
        }

        public static TruckVisualMode PreferredVisualMode = TruckVisualMode.Auto;
        public TruckVisualMode ActiveVisualMode { get; private set; } = TruckVisualMode.Procedural3D;

        const float RigOrthoSize = 1.88f;
        public const float DisplayWorldSize = 3.16f; // 紧凑精炼比例，完美契合做旧停车位与车道宽度！
        const int TurntableCols = 8;
        const int TurntableRows = 4;
        const int TurntableFrames = TurntableCols * TurntableRows; // 32 方向 (11.25° 步进)

        static Texture2D _trimTex;
        static Texture2D _shadowSoftRectTex;
        static Texture2D _shadowSoftOvalTex;
        static Shader _toonShader;
        static Shader _premulShader;

        GameObject _studioRoot;
        Camera _rigCam;
        RenderTexture _rt;
        Material _toonMat;
        Material _modelToonMat;
        Material _wheelToonMat;
        Material _turretToonMat;
        Material _sideWeaponToonMat;
        Material _groundShadowRectMat;
        Material _groundShadowOvalMat;
        Material _displayMat;
        MeshRenderer _displayQuadMr;
        Mesh _displayQuadMesh;
        MeshRenderer _locatorRingMr;
        Mesh _locatorRingMesh;
        Material _locatorRingMat;
        TruckPaintSkin _activePaintSkin = TruckPaintSkin.RescueOrange;
        readonly List<Mesh> _clonedModelMeshes = new List<Mesh>(12);
        bool _useTurntable2D;
        int _lastTurntableFrame = -1;

        Transform _isoStage;
        Transform _yawRoot;
        Transform _sunShadowPivot;
        Transform _suspBody;
        readonly Transform[] _wheelSteerPivots = new Transform[2]; // FL, FR
        readonly Transform[] _wheelSpinPivots = new Transform[4];  // FL, FR, RL, RR
        readonly Transform[] _wheelAoShadows = new Transform[4];   // 4 轮贴地 Contact AO
        Transform _turretYawPivot;
        Transform _turretRecoilNode;
        Transform _leftSawSpin, _rightSawSpin;
        Transform _leftSideModTr, _rightSideModTr;
        bool _sideModIsBuzzsaw;
        Transform _frontRamRollerSpin;
        GameObject _frontRamGroup;
        GameObject _runtimeGoldRamGo;
        Transform _runtimeGoldRamRoller;
        GameObject _runtimeSideBladesGo;
        Transform _rtSawSpinL, _rtSawSpinR;
        GameObject _runtimeTurretWingsGo;
        GameObject _garageArmorPlatesGo;
        GameObject _garageTurboExhaustGo;
        GameObject _garageRearMineGo;
        readonly List<GameObject> _cargoCrateGos = new List<GameObject>(7);

        public RenderTexture OutputRenderTexture => _rt;

        public Material CreatePremulUiMaterial()
        {
            EnsureStaticResources();
            return _premulShader != null ? new Material(_premulShader) { name = "GarageTruckPremulUiMat" } : null;
        }

        public void SetCameraEnabled(bool enabled)
        {
            if (_rigCam != null) _rigCam.enabled = enabled;
        }

        float _currentYawDeg = -135f; // 默认朝向西南大道
        bool _yawInitialized;
        float _yawVel;
        float _steerVisualDeg;
        float _wheelSpinDeg;
        float _bodyRollDeg;
        float _bodyPitchDeg;
        float _turretWorldYawDeg = -135f;
        Vector2 _lastVel;
        float _cargoSlamDip;
        float _ramSquashTimer;
        float _powerPulseTimer;
        float _powerPulseDur = 0.36f;
        float _powerPulseStrength = 0.18f;
        Color _powerPulseColor = new Color(0.32f, 0.94f, 1f, 0.65f);
        float _baseDisplayScale = 1f;
        bool _highwayChaseMode;
        int _highwayFirepowerTier;
        bool _highwayTempSaws;
        Color _highwayAuraColor = new Color(0.55f, 0.96f, 1f, 0.85f);
        float _curbLiftTarget;
        float _curbLiftCurrent;
        float _curbBumpPhase;
        float _curbBumpAmp;
        bool _wreckedCharred;

        public Transform DisplayTransform => _displayQuadMr != null ? _displayQuadMr.transform : null;

        /// <summary>切换为公路追尾推进俯角（41° 俯视 + 放大英雄战车占比），彻底聚焦车斗、主炮与前方火网。</summary>
        public void SetHighwayChaseMode(bool enabled, float displayScale = 1.24f)
        {
            _highwayChaseMode = enabled;
            _baseDisplayScale = enabled ? Mathf.Clamp(displayScale, 0.8f, 1.8f) : 1f;
            if (_isoStage != null)
                _isoStage.localRotation = Quaternion.Euler(enabled ? -41f : -30f, 0f, 0f);
            if (_rigCam != null)
            {
                _rigCam.orthographicSize = enabled ? 1.84f : RigOrthoSize;
                _rigCam.transform.localPosition = enabled ? new Vector3(0f, 0.28f, -8f) : new Vector3(0f, 0.34f, -8f);
            }
            if (_displayQuadMr != null)
                _displayQuadMr.transform.localScale = Vector3.one * _baseDisplayScale;
            if (enabled)
            {
                _currentYawDeg = 0f;
                _turretWorldYawDeg = 0f;
                _yawVel = 0f;
                _yawInitialized = true;
            }
        }

        /// <summary>吃门/拾取芯片/拾取能量球瞬间触发全车弹性爆涨 + 能量色强闪光！</summary>
        public void TriggerPowerUpPulse(Color flashColor, float popStrength = 0.20f, float duration = 0.36f)
        {
            _powerPulseColor = new Color(flashColor.r, flashColor.g, flashColor.b, 0.72f);
            _powerPulseStrength = Mathf.Clamp(popStrength, 0.08f, 0.32f);
            _powerPulseDur = Mathf.Max(0.18f, duration);
            _powerPulseTimer = _powerPulseDur;
        }

        /// <summary>同步局内实时武装进化视觉（炮塔加粗+能量翼轨、临时/超频双圆锯、黄金推土铲、脚底能量阶梯光环）。</summary>
        public void SetHighwayPowerVisuals(int firepowerTier, bool tempSideSaws, bool goldDozer, Color auraColor)
        {
            _highwayFirepowerTier = Mathf.Clamp(firepowerTier, 0, 5);
            _highwayTempSaws = tempSideSaws;
            _highwayAuraColor = auraColor;

            if (_runtimeTurretWingsGo != null)
            {
                bool showWings = _highwayFirepowerTier >= 1;
                if (_runtimeTurretWingsGo.activeSelf != showWings)
                    _runtimeTurretWingsGo.SetActive(showWings);
                float wingScale = 1f + Mathf.Min(3, Mathf.Max(0, _highwayFirepowerTier - 1)) * 0.06f;
                _runtimeTurretWingsGo.transform.localScale = new Vector3(wingScale, wingScale, 1f + Mathf.Min(3, _highwayFirepowerTier) * 0.05f);
            }

            if (_turretYawPivot != null)
            {
                float tScale = 1f + Mathf.Min(4, _highwayFirepowerTier) * 0.055f;
                _turretYawPivot.localScale = Vector3.one * tScale;
            }

            if (_runtimeSideBladesGo != null)
            {
                bool showRtSaws = tempSideSaws && _leftSideModTr == null;
                if (_runtimeSideBladesGo.activeSelf != showRtSaws)
                    _runtimeSideBladesGo.SetActive(showRtSaws);
            }
            if (_leftSideModTr != null && _rightSideModTr != null)
            {
                float modScale = tempSideSaws ? 1.28f : 1f;
                _leftSideModTr.localScale = Vector3.one * modScale;
                _rightSideModTr.localScale = Vector3.one * modScale;
            }

            if (_runtimeGoldRamGo != null)
            {
                if (_runtimeGoldRamGo.activeSelf != goldDozer)
                    _runtimeGoldRamGo.SetActive(goldDozer);
            }

            if (_locatorRingMat != null)
                _locatorRingMat.color = auraColor;
        }

        /// <summary>物资飞入货斗瞬间触发一次弹簧下沉回弹，强化“收货入箱”触感。</summary>
        public void TriggerCargoSlamDip(float intensity = 0.22f)
        {
            _cargoSlamDip = Mathf.Clamp(_cargoSlamDip + intensity, 0f, 0.34f);
        }

        /// <summary>正面高能撞击丧尸瞬间触发一次车体弹性微压，增强撞击重量感。</summary>
        public void TriggerRamImpact()
        {
            _ramSquashTimer = 0.14f;
        }

        /// <summary>驶上/驶下抬高混凝土人行道时同步车身高度与一次真实的悬挂颠簸弹跳。</summary>
        public void SetCurbTargetLift(float targetLiftWorldY)
        {
            _curbLiftTarget = Mathf.Clamp(targetLiftWorldY, 0f, 0.24f);
        }

        public void TriggerCurbBump(float strength = 0.12f)
        {
            _curbBumpAmp = Mathf.Max(_curbBumpAmp, Mathf.Clamp(strength, 0.04f, 0.20f));
            _curbBumpPhase = 0f;
        }

        /// <summary>战车血量归零爆炸损毁时将车身涂装焦黑碳化。</summary>
        public void SetWreckedCharred(bool charred)
        {
            _wreckedCharred = charred;
            Color tint = charred ? new Color(0.24f, 0.22f, 0.23f, 1f) : Color.white;
            if (_modelToonMat != null) _modelToonMat.SetColor("_Color", tint);
            if (_wheelToonMat != null) _wheelToonMat.SetColor("_Color", tint);
            if (_turretToonMat != null) _turretToonMat.SetColor("_Color", tint);
            if (_sideWeaponToonMat != null) _sideWeaponToonMat.SetColor("_Color", tint);
            if (_toonMat != null) _toonMat.SetColor("_Color", tint);
        }

        public void Build(
            Transform arenaParent,
            int visualTier,
            int frontRamLv,
            TruckTurretType turretType,
            TruckSideWeaponType sideWeapon)
        {
            Cleanup();
            EnsureStaticResources();

            // visualTier 为 0/1/2/3，对应 1/2/3/4 阶战车资产 (truck_t1 .. truck_t4)
            int clampedTier = Mathf.Clamp(visualTier + 1, 1, 4);
            GameObject externalModelPrefab = null;
            Texture2D turntableTex = null;

            if (PreferredVisualMode == TruckVisualMode.Auto || PreferredVisualMode == TruckVisualMode.Model3D_B1)
            {
                externalModelPrefab = Resources.Load<GameObject>("Models/truck_t" + clampedTier + "_comic")
                    ?? Resources.Load<GameObject>("Models/truck_t1_comic");
            }
            if (PreferredVisualMode == TruckVisualMode.Auto || PreferredVisualMode == TruckVisualMode.Turntable32_B2)
            {
                turntableTex = Resources.Load<Texture2D>("ForestArt/truck_t" + clampedTier + "_turntable32")
                    ?? Resources.Load<Texture2D>("ForestArt/truck_t1_turntable32");
            }

            if (PreferredVisualMode == TruckVisualMode.Turntable32_B2 && turntableTex != null)
            {
                BuildTurntable2DDisplay(arenaParent, turntableTex);
                ActiveVisualMode = TruckVisualMode.Turntable32_B2;
                return;
            }
            if (PreferredVisualMode == TruckVisualMode.Auto && externalModelPrefab == null && turntableTex != null)
            {
                BuildTurntable2DDisplay(arenaParent, turntableTex);
                ActiveVisualMode = TruckVisualMode.Turntable32_B2;
                return;
            }

            bool useExternalModel = (PreferredVisualMode == TruckVisualMode.Model3D_B1 || PreferredVisualMode == TruckVisualMode.Auto)
                && externalModelPrefab != null;
            ActiveVisualMode = useExternalModel ? TruckVisualMode.Model3D_B1 : TruckVisualMode.Procedural3D;
            _useTurntable2D = false;

            // 1. 512x512 4xMSAA 离屏 RenderTexture（透明底预乘 Alpha 合成）
            _rt = new RenderTexture(RtResolution, RtResolution, 16, RenderTextureFormat.ARGB32)
            {
                name = "CityToonWarTruckRT",
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _rt.Create();

            _toonMat = new Material(_toonShader)
            {
                name = "CityToonWarTruckMat",
                mainTexture = _trimTex,
            };
            _toonMat.SetColor("_OutlineColor", new Color32(20, 22, 28, 255));
            _toonMat.SetFloat("_OutlineWidth", 0.034f);
            _toonMat.SetVector("_LightDir", new Vector4(-0.45f, 0.86f, -0.34f, 0f));

            // 2. 远端离屏 3D 摄影棚（坐标 (420, 420, 0)，与主战场 [-35..+35] 彻底物理隔离，无需占用 Layer！）
            _studioRoot = new GameObject("ToonWarTruckStudio_Offscreen");
            _studioRoot.transform.position = new Vector3(420f, 420f, 0f);

            var camGo = new GameObject("TruckRigCam");
            camGo.transform.SetParent(_studioRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.34f, -8f);
            _rigCam = camGo.AddComponent<Camera>();
            _rigCam.orthographic = true;
            _rigCam.orthographicSize = RigOrthoSize;
            _rigCam.nearClipPlane = 0.5f;
            _rigCam.farClipPlane = 20f;
            _rigCam.clearFlags = CameraClearFlags.SolidColor;
            _rigCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _rigCam.targetTexture = _rt;
            _rigCam.allowMSAA = true;
            _rigCam.allowHDR = false;
            _rigCam.depth = -50;

            // 3. 2:1 等距俯仰舞台 Euler(-30°, 0, 0)：使 3D 水平面 (X, 0, Z) 精确映射为屏幕 (X, 0.5*Z)！
            _isoStage = new GameObject("IsoPitchStage").transform;
            _isoStage.SetParent(_studioRoot.transform, false);
            _isoStage.localRotation = Quaternion.Euler(-30f, 0f, 0f);

            _yawRoot = new GameObject("TruckYawRoot").transform;
            _yawRoot.SetParent(_isoStage, false);
            _yawInitialized = false;
            _curbLiftTarget = 0f;
            _curbLiftCurrent = 0f;
            _curbBumpAmp = 0f;
            _curbBumpPhase = 0f;
            _wreckedCharred = false;

            if (useExternalModel)
                BuildExternalModelWarTruck(externalModelPrefab, clampedTier, turretType, sideWeapon);
            else
                BuildThreeDimensionalWarTruck(visualTier, frontRamLv, turretType, sideWeapon);

            // 构建 360° 随动锁定的 3D 底盘投影 + 四轮超暗贴地 Contact AO（直接渲染进 _rt，彻底根治悬浮感！）
            BuildGrounded3DContactShadows(useExternalModel);

            // 构建局内实时进化可激活挂件（黄金破障铲、外挂旋转双锯盘、炮塔能量加速双翼）
            BuildRuntimeUpgradeAttachments();

            // 4. 主战场等大显示面片（完美融入 SpriteRenderer Y-Sort 队列！）
            var dispGo = new GameObject("PlayerWarTruck_3DDisplay");
            dispGo.transform.SetParent(arenaParent, false);
            var mf = dispGo.AddComponent<MeshFilter>();
            _displayQuadMr = dispGo.AddComponent<MeshRenderer>();
            _displayMat = new Material(_premulShader) { mainTexture = _rt };
            _displayQuadMr.sharedMaterial = _displayMat;

            float hs = DisplayWorldSize * 0.5f;
            // 微抬中心点对齐车轮接地面 (+0.34f 对应 _rigCam.localPosition.y)
            _displayQuadMesh = new Mesh { name = "TruckDisplayQuad" };
            _displayQuadMesh.vertices = new[]
            {
                new Vector3(-hs, -hs + 0.34f, 0f),
                new Vector3(-hs,  hs + 0.34f, 0f),
                new Vector3( hs,  hs + 0.34f, 0f),
                new Vector3( hs, -hs + 0.34f, 0f),
            };
            _displayQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f),
            };
            _displayQuadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _displayQuadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _displayQuadMesh.RecalculateBounds();
            mf.sharedMesh = _displayQuadMesh;

            // 5. 晴日车底清爽定位光环（极克制的薄荷冰白细环，混战中 0.1 秒锁死主角战车位置！）
            var ringGo = new GameObject("TruckLocatorRing");
            ringGo.transform.SetParent(arenaParent, false);
            var rMf = ringGo.AddComponent<MeshFilter>();
            _locatorRingMr = ringGo.AddComponent<MeshRenderer>();
            _locatorRingMat = new Material(ForestCityVectorVfx.GetSolidMaterial()) { name = "TruckLocatorRingMat" };
            _locatorRingMr.sharedMaterial = _locatorRingMat;
            _locatorRingMr.sortingOrder = -9505;
            _locatorRingMesh = ForestCityVectorVfx.BuildAnnulusMesh(40, 0.96f, 1.12f, 0.50f,
                new Color(0.76f, 0.98f, 1.00f, 0.82f),
                new Color(0.32f, 0.86f, 0.96f, 0.22f));
            rMf.sharedMesh = _locatorRingMesh;

            ApplyPaintSkin(_activePaintSkin);
        }

        /// <summary>车库全屏展示台专用 3D 展车构筑（独立离屏坐标 (480, 420, 0)，4xMSAA 直出 RenderTexture 给 UI RawImage，零场景冲突！）。</summary>
        public void BuildForGarageShowcase(
            int visualTier,
            int frontRamLv,
            TruckTurretType turretType,
            TruckSideWeaponType sideWeapon,
            TruckPaintSkin paintSkin)
        {
            Cleanup();
            EnsureStaticResources();

            int clampedTier = Mathf.Clamp(visualTier + 1, 1, 4);
            GameObject externalModelPrefab = Resources.Load<GameObject>("Models/truck_t" + clampedTier + "_comic")
                ?? Resources.Load<GameObject>("Models/truck_t1_comic");
            bool useExternalModel = externalModelPrefab != null;
            ActiveVisualMode = useExternalModel ? TruckVisualMode.Model3D_B1 : TruckVisualMode.Procedural3D;
            _useTurntable2D = false;

            _rt = new RenderTexture(RtResolution, RtResolution, 16, RenderTextureFormat.ARGB32)
            {
                name = "GarageShowcaseWarTruckRT",
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _rt.Create();

            _toonMat = new Material(_toonShader)
            {
                name = "GarageShowcaseToonMat",
                mainTexture = _trimTex,
            };
            _toonMat.SetColor("_OutlineColor", new Color32(20, 22, 28, 255));
            _toonMat.SetFloat("_OutlineWidth", 0.032f);
            _toonMat.SetVector("_LightDir", new Vector4(-0.45f, 0.86f, -0.34f, 0f));

            _studioRoot = new GameObject("GarageWarTruckShowcaseStudio");
            _studioRoot.transform.position = new Vector3(480f, 420f, 0f);

            var camGo = new GameObject("GarageTruckCam");
            camGo.transform.SetParent(_studioRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.46f, -8f);
            _rigCam = camGo.AddComponent<Camera>();
            _rigCam.orthographic = true;
            _rigCam.orthographicSize = 1.44f;
            _rigCam.nearClipPlane = 0.5f;
            _rigCam.farClipPlane = 20f;
            _rigCam.clearFlags = CameraClearFlags.SolidColor;
            _rigCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _rigCam.targetTexture = _rt;
            _rigCam.allowMSAA = true;
            _rigCam.allowHDR = false;
            _rigCam.depth = -52;

            _isoStage = new GameObject("GarageIsoPitchStage").transform;
            _isoStage.SetParent(_studioRoot.transform, false);
            _isoStage.localRotation = Quaternion.Euler(-22f, 0f, 0f);

            _yawRoot = new GameObject("GarageTruckYawRoot").transform;
            _yawRoot.SetParent(_isoStage, false);
            _yawInitialized = false;
            _wreckedCharred = false;

            if (useExternalModel)
                BuildExternalModelWarTruck(externalModelPrefab, clampedTier, turretType, sideWeapon);
            else
                BuildThreeDimensionalWarTruck(visualTier, frontRamLv, turretType, sideWeapon);

            BuildGrounded3DContactShadows(useExternalModel);
            BuildRuntimeUpgradeAttachments();
            ApplyPaintSkin(paintSkin);
        }

        /// <summary>同步 7 项车库改装等级到 3D 实车外挂（破障铲、侧裙装甲、涡轮排气管、货斗物资、炮塔双翼、车尾雷舱、涂装配色）。</summary>
        public void ApplyGarageModLevels(
            int frontRamLv,
            int armorLv,
            int engineLv,
            int cargoLv,
            int turretLv,
            int rearMineLv,
            TruckPaintSkin paintSkin)
        {
            ApplyPaintSkin(paintSkin);

            if (_runtimeGoldRamGo != null)
            {
                bool showPlow = frontRamLv >= 2;
                _runtimeGoldRamGo.SetActive(showPlow);
                if (showPlow)
                {
                    float sc = 0.78f + Mathf.Clamp(frontRamLv - 2, 0, 3) * 0.11f;
                    _runtimeGoldRamGo.transform.localScale = new Vector3(sc, sc, sc);
                }
            }
            if (_frontRamGroup != null)
                _frontRamGroup.SetActive(frontRamLv >= 2);

            if (_garageArmorPlatesGo != null)
            {
                bool showArm = armorLv >= 2;
                _garageArmorPlatesGo.SetActive(showArm);
                if (showArm)
                {
                    float sc = 0.90f + Mathf.Clamp(armorLv - 2, 0, 3) * 0.05f;
                    _garageArmorPlatesGo.transform.localScale = new Vector3(sc, sc, 1f);
                }
            }

            if (_garageTurboExhaustGo != null)
            {
                bool showTurbo = engineLv >= 2;
                _garageTurboExhaustGo.SetActive(showTurbo);
                if (showTurbo)
                {
                    float sy = 0.84f + Mathf.Clamp(engineLv - 2, 0, 3) * 0.10f;
                    _garageTurboExhaustGo.transform.localScale = new Vector3(1f, sy, 1f);
                }
            }

            if (_runtimeTurretWingsGo != null)
            {
                bool showWings = turretLv >= 3;
                _runtimeTurretWingsGo.SetActive(showWings);
                if (showWings)
                {
                    float sc = 0.92f + Mathf.Clamp(turretLv - 3, 0, 2) * 0.14f;
                    _runtimeTurretWingsGo.transform.localScale = Vector3.one * sc;
                }
            }

            if (_garageRearMineGo != null)
            {
                bool showMine = rearMineLv >= 1;
                _garageRearMineGo.SetActive(showMine);
                if (showMine)
                {
                    float sc = 0.88f + Mathf.Clamp(rearMineLv - 1, 0, 4) * 0.06f;
                    _garageRearMineGo.transform.localScale = Vector3.one * sc;
                }
            }

            int showCrates = Mathf.Clamp(cargoLv <= 1 ? 1 : (1 + (cargoLv - 1) * 2), 1, _cargoCrateGos.Count);
            for (int c = 0; c < _cargoCrateGos.Count; c++)
                if (_cargoCrateGos[c] != null)
                    _cargoCrateGos[c].SetActive(c < showCrates);
        }

        /// <summary>车库展示台每帧驱动：丝滑 360° 旋转转盘 + V8 怠速微震 + 炮塔缓慢扫瞄 + 电锯/滚筒缓转 + 升级金光弹跳！</summary>
        public void SyncGarageShowcaseFrame(float dt, float yawDeg)
        {
            if (_yawRoot == null || _suspBody == null) return;
            _currentYawDeg = yawDeg;
            _yawRoot.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            if (_sunShadowPivot != null)
                _sunShadowPivot.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            if (_powerPulseTimer > 0f)
                _powerPulseTimer = Mathf.Max(0f, _powerPulseTimer - dt);
            float pulseWave = _powerPulseTimer > 0f
                ? Mathf.Sin((1f - _powerPulseTimer / Mathf.Max(0.01f, _powerPulseDur)) * Mathf.PI)
                : 0f;

            _cargoSlamDip = Mathf.MoveTowards(_cargoSlamDip, 0f, dt * 1.15f);
            float idleRumble = Mathf.Sin(Time.unscaledTime * 22f) * 0.008f;
            _suspBody.localPosition = new Vector3(0f, 0.24f + idleRumble - _cargoSlamDip * 0.36f + pulseWave * 0.07f, 0f);
            _suspBody.localRotation = Quaternion.Euler(-_cargoSlamDip * 28f - pulseWave * 4.5f, 0f, 0f);

            float sc = 1f + pulseWave * _powerPulseStrength * 0.72f;
            _suspBody.localScale = new Vector3(sc, sc, sc);

            if (_turretYawPivot != null)
            {
                float scanYaw = Mathf.Sin(Time.unscaledTime * 1.15f) * 18f;
                _turretYawPivot.localRotation = Quaternion.Euler(0f, scanYaw, 0f);
            }

            if (_runtimeGoldRamRoller != null && _runtimeGoldRamGo != null && _runtimeGoldRamGo.activeSelf)
                _runtimeGoldRamRoller.localRotation = Quaternion.Euler((Time.unscaledTime * 140f) % 360f, 0f, 0f);

            if (_sideModIsBuzzsaw && (_leftSideModTr != null || _rightSideModTr != null))
            {
                float buzz = Mathf.Sin(Time.unscaledTime * 48f) * 2.2f;
                if (_leftSideModTr != null) _leftSideModTr.localRotation = Quaternion.Euler(buzz, -86f, 0f);
                if (_rightSideModTr != null) _rightSideModTr.localRotation = Quaternion.Euler(-buzz, 86f, 0f);
            }

            Color flash = pulseWave > 0.02f
                ? new Color(_powerPulseColor.r, _powerPulseColor.g, _powerPulseColor.b, pulseWave * 0.65f)
                : new Color(1f, 1f, 1f, 0f);
            if (_toonMat != null) _toonMat.SetColor("_FlashColor", flash);
            if (_modelToonMat != null) _modelToonMat.SetColor("_FlashColor", flash);
            if (_wheelToonMat != null) _wheelToonMat.SetColor("_FlashColor", flash);
            if (_turretToonMat != null) _turretToonMat.SetColor("_FlashColor", flash);
            if (_sideWeaponToonMat != null) _sideWeaponToonMat.SetColor("_FlashColor", flash);
        }

        public void ApplyPaintSkin(TruckPaintSkin skin)
        {
            _activePaintSkin = skin;
            Color primary = ForestSurvivalSim.GetTruckPaintPrimaryColor(skin);
            if (_modelToonMat != null)
            {
                if (_modelToonMat.HasProperty("_PaintColor")) _modelToonMat.SetColor("_PaintColor", primary);
                if (_modelToonMat.HasProperty("_PaintStrength")) _modelToonMat.SetFloat("_PaintStrength", 0.94f);
            }
            if (_toonMat != null)
            {
                if (_toonMat.HasProperty("_PaintColor")) _toonMat.SetColor("_PaintColor", primary);
                if (_toonMat.HasProperty("_PaintStrength")) _toonMat.SetFloat("_PaintStrength", 0.0f);
            }
        }

        void BuildTurntable2DDisplay(Transform arenaParent, Texture2D turntableTex)
        {
            _useTurntable2D = true;
            _yawInitialized = false;
            _lastTurntableFrame = -1;

            var dispGo = new GameObject("PlayerWarTruck_Turntable32");
            dispGo.transform.SetParent(arenaParent, false);
            var mf = dispGo.AddComponent<MeshFilter>();
            _displayQuadMr = dispGo.AddComponent<MeshRenderer>();
            Shader spriteShader = Shader.Find("Sprites/Default") ?? _premulShader;
            _displayMat = new Material(spriteShader) { mainTexture = turntableTex, color = Color.white };
            _displayQuadMr.sharedMaterial = _displayMat;

            float hs = DisplayWorldSize * 0.52f;
            _displayQuadMesh = new Mesh { name = "TruckTurntableQuad" };
            _displayQuadMesh.vertices = new[]
            {
                new Vector3(-hs, -hs + 0.34f, 0f),
                new Vector3(-hs,  hs + 0.34f, 0f),
                new Vector3( hs,  hs + 0.34f, 0f),
                new Vector3( hs, -hs + 0.34f, 0f),
            };
            _displayQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f / TurntableRows),
                new Vector2(1f / TurntableCols, 1f / TurntableRows),
                new Vector2(1f / TurntableCols, 0f),
            };
            _displayQuadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _displayQuadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _displayQuadMesh.RecalculateBounds();
            mf.sharedMesh = _displayQuadMesh;

            // 5. 晴日车底清爽定位光环（极克制的薄荷冰白细环，混战中 0.1 秒锁死主角战车位置！）
            var ringGo = new GameObject("TruckLocatorRing");
            ringGo.transform.SetParent(arenaParent, false);
            var rMf = ringGo.AddComponent<MeshFilter>();
            _locatorRingMr = ringGo.AddComponent<MeshRenderer>();
            _locatorRingMat = new Material(ForestCityVectorVfx.GetSolidMaterial()) { name = "TruckLocatorRingMat" };
            _locatorRingMr.sharedMaterial = _locatorRingMat;
            _locatorRingMr.sortingOrder = -9505;
            _locatorRingMesh = ForestCityVectorVfx.BuildAnnulusMesh(40, 0.96f, 1.12f, 0.50f,
                new Color(0.76f, 0.98f, 1.00f, 0.82f),
                new Color(0.32f, 0.86f, 0.96f, 0.22f));
            rMf.sharedMesh = _locatorRingMesh;

            ApplyPaintSkin(_activePaintSkin);
        }

        void BuildExternalModelWarTruck(GameObject modelPrefab, int tier, TruckTurretType turretType, TruckSideWeaponType sideWeapon)
        {
            for (int i = 0; i < 2; i++) _wheelSteerPivots[i] = null;
            for (int i = 0; i < 4; i++) { _wheelSpinPivots[i] = null; _wheelAoShadows[i] = null; }

            _suspBody = new GameObject("SuspensionBody_External3D").transform;
            _suspBody.SetParent(_yawRoot, false);
            _suspBody.localPosition = new Vector3(0f, 0.24f, 0f);

            var inst = Object.Instantiate(modelPrefab, _suspBody, false);
            inst.name = "TruckComicModel_B1";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Texture2D overrideAlbedo = Resources.Load<Texture2D>("Models/truck_t" + tier + "_comic_albedo")
                ?? Resources.Load<Texture2D>("Models/truck_t1_comic_albedo");

            var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            Texture mainTex = overrideAlbedo;
            if (mainTex == null)
            {
                foreach (var mr in renderers)
                {
                    if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.mainTexture != null)
                    {
                        mainTex = mr.sharedMaterial.mainTexture;
                        break;
                    }
                }
            }

            _modelToonMat = new Material(_toonShader)
            {
                name = "CityToonExternalTruckMat",
                mainTexture = mainTex != null ? mainTex : Texture2D.whiteTexture,
            };
            _modelToonMat.SetColor("_OutlineColor", new Color32(20, 22, 28, 255));
            _modelToonMat.SetFloat("_OutlineWidth", 0.032f);
            _modelToonMat.SetVector("_LightDir", new Vector4(-0.45f, 0.86f, -0.34f, 0f));

            // 独立 3D 越野轮专用漫画材质：保留 Blender 顶点色（深黑胎面 / 凹面金属轮毂 / 醒目亮黄转速标记螺栓）！
            _wheelToonMat = new Material(_toonShader)
            {
                name = "CityToonExternalWheelMat",
                mainTexture = Texture2D.whiteTexture,
            };
            _wheelToonMat.SetColor("_OutlineColor", new Color32(16, 18, 24, 255));
            _wheelToonMat.SetFloat("_OutlineWidth", 0.022f);
            _wheelToonMat.SetVector("_LightDir", new Vector4(-0.45f, 0.86f, -0.34f, 0f));

            // 用 inst 局部空间包围盒精确归一化（兼容 Blender FBX 子件 -90°X 旋转与多子网坐标！）
            Bounds instBounds = default;
            bool hasBounds = false;
            var filters = inst.GetComponentsInChildren<MeshFilter>(true);
            var wheelNodes = new List<(Transform tr, int slotIdx)>(4);

            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                int wSlot = ParseWheelSlotIndex(mf.gameObject.name);
                bool isWheel = wSlot >= 0;

                Mesh cloned = BakeSmoothOutlineNormals(mf.sharedMesh, preserveVertexColors: isWheel);
                _clonedModelMeshes.Add(cloned);
                mf.sharedMesh = cloned;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = isWheel ? _wheelToonMat : _modelToonMat;

                if (isWheel) wheelNodes.Add((mf.transform, wSlot));

                // 将子网 8 个角点变换回 inst 局部空间计算真实总包围盒
                Bounds b = cloned.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 localV = c + new Vector3(e.x * sx, e.y * sy, e.z * sz);
                    Vector3 inInst = inst.transform.InverseTransformPoint(mf.transform.TransformPoint(localV));
                    if (!hasBounds) { instBounds = new Bounds(inInst, Vector3.zero); hasBounds = true; }
                    else instBounds.Encapsulate(inInst);
                }
            }

            if (hasBounds)
            {
                Vector3 sz = instBounds.size;
                float maxHoriz = Mathf.Max(0.01f, Mathf.Max(sz.x, sz.z));
                float scale = 2.48f / maxHoriz;
                inst.transform.localScale = Vector3.one * scale;
                // 让轮胎最底面严丝合缝贴合 _yawRoot Y=0.01 地面（_suspBody 静止于 Y=0.24）
                inst.transform.localPosition = new Vector3(
                    -instBounds.center.x * scale,
                    -0.23f - instBounds.min.y * scale,
                    -instBounds.center.z * scale);
            }

            // 将 4 个独立 3D 车轮剥离至 _yawRoot 轴心挂点：车体随弹簧倾斜颠簸，四轮始终死死贴地且前轮真转向、四轮真滚转！
            for (int i = 0; i < wheelNodes.Count; i++)
            {
                Transform wTr = wheelNodes[i].tr;
                int slot = wheelNodes[i].slotIdx;
                if (wTr == null || slot < 0 || slot >= 4) continue;

                // wTr.position 是 Blender 导出的精准轮轴心坐标
                Vector3 axleInYaw = _yawRoot.InverseTransformPoint(wTr.position);
                var mount = new GameObject("ExtWheelMount_" + slot).transform;
                mount.SetParent(_yawRoot, false);
                mount.localPosition = axleInYaw;
                mount.localRotation = Quaternion.identity;

                Transform spinParent = mount;
                if (slot < 2)
                {
                    var steer = new GameObject("ExtSteerPivot_" + slot).transform;
                    steer.SetParent(mount, false);
                    steer.localPosition = Vector3.zero;
                    steer.localRotation = Quaternion.identity;
                    _wheelSteerPivots[slot] = steer;
                    spinParent = steer;
                }

                var spin = new GameObject("ExtSpinPivot_" + slot).transform;
                spin.SetParent(spinParent, false);
                spin.localPosition = Vector3.zero;
                spin.localRotation = Quaternion.identity;
                _wheelSpinPivots[slot] = spin;

                // 保持世界姿态重挂至 SpinPivot：绕 SpinPivot 局部 +X 旋转即沿车身 +Z 正向完美滚动！
                wTr.SetParent(spin, worldPositionStays: true);
            }

            // 在货斗炮台架位挂载可 360° 独立旋转索敌 + 后坐力回弹的 AI-3D 漫画炮塔（双联机枪 / 加特林榴弹 / 特斯拉电弧塔）！
            MountExternalComicTurret(tier, turretType);

            // 在车身左右侧舷挂点装配 AI-3D 侧舷圆锯臂或侧舷烈焰喷射器！
            MountExternalSideWeapons(tier, sideWeapon);

            // 在外部 3D 皮卡后货斗真实码放 7 件肉眼可见的 3D 补给木箱与蓝水桶（随载重 0..7 层逐层堆高！）
            BuildExternalCargoCrates(tier);
        }

        void BuildExternalCargoCrates(int tier)
        {
            _cargoCrateGos.Clear();
            var mb = new ComicMeshBuilder();
            float liftY = tier >= 4 ? 0.22f : 0f;
            Vector3[] crateSlots =
            {
                new Vector3(-0.22f, 0.44f + liftY, -0.48f),
                new Vector3( 0.22f, 0.44f + liftY, -0.50f),
                new Vector3(-0.20f, 0.44f + liftY, -0.80f),
                new Vector3( 0.20f, 0.44f + liftY, -0.78f),
                new Vector3( 0.00f, 0.68f + liftY, -0.60f),
                new Vector3(-0.18f, 0.68f + liftY, -0.80f),
                new Vector3( 0.04f, 0.90f + liftY, -0.68f),
            };
            Material mat = _wheelToonMat != null ? _wheelToonMat : _modelToonMat;
            for (int c = 0; c < crateSlots.Length; c++)
            {
                var cgo = new GameObject("ExtBedCargo3D_" + c);
                cgo.transform.SetParent(_suspBody, false);
                cgo.transform.localPosition = crateSlots[c];
                cgo.transform.localRotation = Quaternion.Euler(0f, (c * 19f) % 26f - 13f, 0f);
                mb.Clear();
                bool isBlueDrum = (c == 1 || c == 5);
                bool isMedCrate = (c == 3);
                Color col = isBlueDrum ? new Color32(58, 174, 242, 255)
                          : (isMedCrate ? new Color32(238, 92, 74, 255) : new Color32(218, 158, 72, 255));
                mb.AddBox(Vector3.zero, isBlueDrum ? new Vector3(0.24f, 0.26f, 0.24f) : new Vector3(0.30f, 0.22f, 0.28f),
                    col, ComicMeshBuilder.UvPlain, 0.8f);
                var go = new GameObject("CrateMesh");
                go.transform.SetParent(cgo.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mb.Bake("ExtCrate_" + c);
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                cgo.SetActive(false);
                _cargoCrateGos.Add(cgo);
            }
        }

        static int ParseWheelSlotIndex(string goName)
        {
            if (string.IsNullOrEmpty(goName)) return -1;
            if (goName.StartsWith("Wheel_FL")) return 0;
            if (goName.StartsWith("Wheel_FR")) return 1;
            if (goName.StartsWith("Wheel_RL")) return 2;
            if (goName.StartsWith("Wheel_RR")) return 3;
            return -1;
        }

        /// <summary>构建局内吃门/吃箱实时亮起的 3D 战车武装挂件：黄金破障滚筒铲、外挂旋转双锯盘、炮塔双翼能量导轨。</summary>
        void BuildRuntimeUpgradeAttachments()
        {
            if (_suspBody == null || _toonMat == null) return;
            Material mat = _wheelToonMat != null ? _wheelToonMat : _toonMat;
            var mb = new ComicMeshBuilder();

            // 1. 重型锻钢破障尖刺铲（置于车头 +Z=1.02，锻铁深钢主体 + 古铜金防撞锯齿，与手绘漫画车体无缝融合！）
            _runtimeGoldRamGo = new GameObject("RuntimeGoldDozerRam");
            _runtimeGoldRamGo.transform.SetParent(_suspBody, false);
            _runtimeGoldRamGo.transform.localPosition = new Vector3(0f, 0.05f, 1.00f);

            mb.Clear();
            Color plowSteel = new Color32(66, 74, 88, 255);
            Color plowBronze = new Color32(218, 152, 44, 255);
            Color plowEdge = new Color32(154, 166, 184, 255);
            // 贴合前杠的 V 型重甲破障铲身 + 两侧液压推臂
            mb.AddTaperedBox(new Vector3(0f, 0.05f, 0.04f), new Vector3(1.18f, 0.24f, 0.20f), new Vector3(1.04f, 0.18f, 0.10f),
                new Vector3(0f, 0.06f, -0.04f), plowSteel, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvHazard, 0.86f, 0.04f, 0.65f);
            mb.AddBox(new Vector3(0f, 0.14f, 0.06f), new Vector3(1.14f, 0.055f, 0.14f), plowBronze, ComicMeshBuilder.UvHazard, 0.78f, 0.06f);
            mb.AddBox(new Vector3(-0.44f, 0.02f, -0.14f), new Vector3(0.12f, 0.12f, 0.26f), plowSteel, ComicMeshBuilder.UvMetal, 0.76f, 0.02f);
            mb.AddBox(new Vector3( 0.44f, 0.02f, -0.14f), new Vector3(0.12f, 0.12f, 0.26f), plowSteel, ComicMeshBuilder.UvMetal, 0.76f, 0.02f);
            // 5 枚锋利锻钢破障撞刺
            for (int sp = -2; sp <= 2; sp++)
            {
                mb.AddTaperedBox(new Vector3(sp * 0.22f, 0.02f, 0.18f), new Vector3(0.08f, 0.14f, 0.16f), new Vector3(0.03f, 0.06f, 0.04f),
                    new Vector3(0f, -0.02f, 0.06f), sp % 2 == 0 ? plowBronze : plowEdge, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvPlain, 0.72f, 0.04f);
            }
            var bladeGo = new GameObject("GoldDozerBlade");
            bladeGo.transform.SetParent(_runtimeGoldRamGo.transform, false);
            Mesh bladeMesh = mb.Bake("RuntimeGoldBlade");
            _clonedModelMeshes.Add(bladeMesh);
            bladeGo.AddComponent<MeshFilter>().sharedMesh = bladeMesh;
            bladeGo.AddComponent<MeshRenderer>().sharedMaterial = mat;

            var rollerGo = new GameObject("GoldDozerRoller");
            rollerGo.transform.SetParent(_runtimeGoldRamGo.transform, false);
            rollerGo.transform.localPosition = new Vector3(0f, 0.01f, 0.15f);
            mb.Clear();
            mb.AddCylinderAlongX(Vector3.zero, 0.095f, 1.12f, 10, plowSteel, plowBronze, ComicMeshBuilder.UvHazard, 0.78f, 0.06f);
            Mesh rollMesh = mb.Bake("RuntimeGoldRoller");
            _clonedModelMeshes.Add(rollMesh);
            rollerGo.AddComponent<MeshFilter>().sharedMesh = rollMesh;
            rollerGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
            _runtimeGoldRamRoller = rollerGo.transform;
            _runtimeGoldRamGo.SetActive(false);

            // 2. 局内临时外挂双侧电锯臂（若车库未买侧武，吃【双侧电锯】门瞬间从车侧弹出旋转大锯盘！）
            _runtimeSideBladesGo = new GameObject("RuntimeSideBlades");
            _runtimeSideBladesGo.transform.SetParent(_suspBody, false);
            _runtimeSideBladesGo.transform.localPosition = new Vector3(0f, 0.28f, 0.05f);

            for (int side = -1; side <= 1; side += 2)
            {
                var armGo = new GameObject(side < 0 ? "RtSawArm_L" : "RtSawArm_R");
                armGo.transform.SetParent(_runtimeSideBladesGo.transform, false);
                mb.Clear();
                mb.AddBox(new Vector3(side * 0.62f, 0f, 0f), new Vector3(0.46f, 0.10f, 0.14f), new Color32(72, 82, 96, 255), ComicMeshBuilder.UvMetal, 0.85f);
                Mesh armM = mb.Bake(side < 0 ? "RtSawArmL" : "RtSawArmR");
                _clonedModelMeshes.Add(armM);
                armGo.AddComponent<MeshFilter>().sharedMesh = armM;
                armGo.AddComponent<MeshRenderer>().sharedMaterial = mat;

                var discGo = new GameObject(side < 0 ? "RtSawDisc_L" : "RtSawDisc_R");
                discGo.transform.SetParent(_runtimeSideBladesGo.transform, false);
                discGo.transform.localPosition = new Vector3(side * 0.90f, 0.02f, 0.06f);
                mb.Clear();
                mb.AddSawDiscHorizontal(Vector3.zero, 0.14f, 0.42f, 0.055f, 12,
                    new Color32(255, 224, 92, 255), new Color32(236, 72, 46, 255));
                Mesh discM = mb.Bake(side < 0 ? "RtSawDiscL" : "RtSawDiscR");
                _clonedModelMeshes.Add(discM);
                discGo.AddComponent<MeshFilter>().sharedMesh = discM;
                discGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (side < 0) _rtSawSpinL = discGo.transform;
                else _rtSawSpinR = discGo.transform;
            }
            _runtimeSideBladesGo.SetActive(false);

            // 3. 车顶炮塔局内火力进化双翼能量副炮（吃【弹道+1 / 射速+ / 攻击+】门立刻在炮塔两侧长出发光副炮轨！）
            if (_turretYawPivot != null)
            {
                _runtimeTurretWingsGo = new GameObject("RuntimeTurretWings");
                _runtimeTurretWingsGo.transform.SetParent(_turretYawPivot, false);
                _runtimeTurretWingsGo.transform.localPosition = new Vector3(0f, 0.24f, 0.06f);
                mb.Clear();
                Color railBody = new Color32(48, 60, 82, 255);
                Color glowTip = new Color32(82, 236, 255, 255);
                for (int side = -1; side <= 1; side += 2)
                {
                    mb.AddBox(new Vector3(side * 0.34f, 0f, -0.02f), new Vector3(0.10f, 0.09f, 0.36f), railBody, ComicMeshBuilder.UvMetal, 0.72f, 0.16f);
                    mb.AddCylinderAlongZ(new Vector3(side * 0.34f, 0.01f, 0.24f), 0.038f, 0.26f, 8, glowTip, 0.65f, 0.80f);
                }
                Mesh wingMesh = mb.Bake("RuntimeTurretWingsMesh");
                _clonedModelMeshes.Add(wingMesh);
                _runtimeTurretWingsGo.AddComponent<MeshFilter>().sharedMesh = wingMesh;
                _runtimeTurretWingsGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
                _runtimeTurretWingsGo.SetActive(false);
            }

            // 4. 车库实装外挂：贴身铆钉深钢防爆侧裙 + 低矮驾驶室后防爆护架（防爆装甲 Lv.2+ 即时可见，严丝合缝零突兀！）
            _garageArmorPlatesGo = new GameObject("GarageHeavyArmorPlates");
            _garageArmorPlatesGo.transform.SetParent(_suspBody, false);
            mb.Clear();
            Color armSteel = new Color32(62, 70, 84, 255);
            Color armTrim = new Color32(198, 138, 42, 255);
            for (int side = -1; side <= 1; side += 2)
            {
                // 贴合底盘门槛的斜切重甲侧裙 + 铆钉警示镶边
                mb.AddBox(new Vector3(side * 0.56f, 0.14f, -0.02f), new Vector3(0.07f, 0.18f, 1.14f), armSteel, ComicMeshBuilder.UvMetal, 0.82f);
                mb.AddBox(new Vector3(side * 0.59f, 0.21f, -0.02f), new Vector3(0.035f, 0.045f, 0.96f), armTrim, ComicMeshBuilder.UvHazard, 0.68f, 0.03f);
                // 紧贴驾驶室后方的低矮防爆护架立柱（不高出车顶）
                mb.AddBox(new Vector3(side * 0.44f, 0.62f, -0.22f), new Vector3(0.06f, 0.28f, 0.06f), armSteel, ComicMeshBuilder.UvMetal, 0.72f);
            }
            mb.AddBox(new Vector3(0f, 0.76f, -0.22f), new Vector3(0.94f, 0.055f, 0.065f), armSteel, ComicMeshBuilder.UvMetal, 0.74f);
            Mesh armMesh = mb.Bake("GarageArmorPlatesMesh");
            _clonedModelMeshes.Add(armMesh);
            _garageArmorPlatesGo.AddComponent<MeshFilter>().sharedMesh = armMesh;
            _garageArmorPlatesGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
            _garageArmorPlatesGo.SetActive(false);

            // 5. 车库实装外挂：贴身深铬双涡轮排气管 + 低矮引擎盖增压进气口（涡轮引擎 Lv.2+ 即时可见！）
            _garageTurboExhaustGo = new GameObject("GarageTurboExhaust");
            _garageTurboExhaustGo.transform.SetParent(_suspBody, false);
            mb.Clear();
            Color pipeSteel = new Color32(104, 114, 128, 255);
            Color pipeTip = new Color32(236, 108, 36, 255);
            for (int side = -1; side <= 1; side += 2)
            {
                mb.AddBox(new Vector3(side * 0.48f, 0.52f, -0.32f), new Vector3(0.075f, 0.46f, 0.075f), pipeSteel, ComicMeshBuilder.UvMetal, 0.76f);
                mb.AddBox(new Vector3(side * 0.48f, 0.77f, -0.34f), new Vector3(0.095f, 0.065f, 0.095f), pipeTip, ComicMeshBuilder.UvPlain, 0.64f, 0.42f);
            }
            mb.AddTaperedBox(new Vector3(0f, 0.50f, 0.54f), new Vector3(0.32f, 0.11f, 0.34f), new Vector3(0.24f, 0.11f, 0.26f), Vector3.zero,
                armSteel, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvHazard, 0.74f, 0.04f);
            mb.AddBox(new Vector3(0f, 0.50f, 0.70f), new Vector3(0.22f, 0.06f, 0.04f), pipeTip, ComicMeshBuilder.UvPlain, 0.60f, 0.55f);
            Mesh turboMesh = mb.Bake("GarageTurboExhaustMesh");
            _clonedModelMeshes.Add(turboMesh);
            _garageTurboExhaustGo.AddComponent<MeshFilter>().sharedMesh = turboMesh;
            _garageTurboExhaustGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
            _garageTurboExhaustGo.SetActive(false);

            // 6. 车库实装外挂：紧凑车尾阔剑布雷发射舱 + 双红光感应雷盘（车尾地雷 Lv.1+ 即时可见！）
            _garageRearMineGo = new GameObject("GarageRearMinePod");
            _garageRearMineGo.transform.SetParent(_suspBody, false);
            _garageRearMineGo.transform.localPosition = new Vector3(0f, 0.22f, -1.04f);
            mb.Clear();
            mb.AddBox(new Vector3(0f, 0f, 0f), new Vector3(0.62f, 0.16f, 0.16f), new Color32(54, 60, 72, 255), ComicMeshBuilder.UvHazard, 0.80f);
            mb.AddBox(new Vector3(-0.18f, 0.11f, -0.01f), new Vector3(0.13f, 0.065f, 0.13f), new Color32(236, 56, 52, 255), ComicMeshBuilder.UvPlain, 0.66f, 0.76f);
            mb.AddBox(new Vector3( 0.18f, 0.11f, -0.01f), new Vector3(0.13f, 0.065f, 0.13f), new Color32(236, 56, 52, 255), ComicMeshBuilder.UvPlain, 0.66f, 0.76f);
            Mesh mineMesh = mb.Bake("GarageRearMinePodMesh");
            _clonedModelMeshes.Add(mineMesh);
            _garageRearMineGo.AddComponent<MeshFilter>().sharedMesh = mineMesh;
            _garageRearMineGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
            _garageRearMineGo.SetActive(false);
        }

        /// <summary>在离屏 3D 舞台中直接构建 360° 锁定的【太阳斜投底盘影 + 底盘正下暗影 + 四轮贴地 Contact AO】，彻底消灭浮空感！</summary>
        void BuildGrounded3DContactShadows(bool isExternalModel)
        {
            Shader spSh = Shader.Find("Sprites/Default");
            if (spSh == null) return;

            _groundShadowRectMat = new Material(spSh)
            {
                name = "TruckGroundShadowRectMat",
                mainTexture = _shadowSoftRectTex,
                renderQueue = 2990,
            };
            _groundShadowOvalMat = new Material(spSh)
            {
                name = "TruckGroundShadowOvalMat",
                mainTexture = _shadowSoftOvalTex,
                renderQueue = 2995,
            };

            // A. 统一左上阳光向右下 (+X, -Z) 投射的 360° 随动车体投影（永远顺着太阳光方向偏斜，又精准贴合车身朝向！）
            var sunAnchor = new GameObject("SunCastShadowAnchor").transform;
            sunAnchor.SetParent(_isoStage, false);
            sunAnchor.localPosition = new Vector3(0.22f, -0.025f, -0.20f);
            _sunShadowPivot = sunAnchor;

            CreateHorizontalShadowQuad(_sunShadowPivot, "ChassisSunCastShadow",
                Vector3.zero, 1.56f, 2.58f, new Color(0.09f, 0.14f, 0.24f, 0.46f), _groundShadowRectMat);

            // B. 紧贴底盘正下方 (_yawRoot Y = -0.015) 的晴日底盘 AO，稳稳咬合浅灰柏油路面！
            CreateHorizontalShadowQuad(_yawRoot, "ChassisUnderBellyAO",
                new Vector3(0f, -0.015f, -0.04f), 1.24f, 2.24f, new Color(0.06f, 0.10f, 0.18f, 0.58f), _groundShadowRectMat);

            // C. 4 个轮胎正底部的超暗 Contact AO（alpha 0.88），前两轮随转向角微微同步偏转！
            Vector3[] fallbackAxles =
            {
                new Vector3(-0.46f, 0f,  0.58f),
                new Vector3( 0.46f, 0f,  0.58f),
                new Vector3(-0.46f, 0f, -0.66f),
                new Vector3( 0.46f, 0f, -0.66f),
            };
            for (int w = 0; w < 4; w++)
            {
                Vector3 pos = fallbackAxles[w];
                if (_wheelSpinPivots[w] != null)
                {
                    Vector3 p = _yawRoot.InverseTransformPoint(_wheelSpinPivots[w].position);
                    pos = new Vector3(p.x, 0f, p.z);
                }
                Transform aoTr = CreateHorizontalShadowQuad(_yawRoot, "WheelContactAO_" + w,
                    new Vector3(pos.x, -0.008f, pos.z),
                    isExternalModel ? 0.44f : 0.38f,
                    isExternalModel ? 0.68f : 0.56f,
                    new Color(0.01f, 0.01f, 0.02f, 0.88f),
                    _groundShadowOvalMat);
                _wheelAoShadows[w] = aoTr;
            }
        }

        Transform CreateHorizontalShadowQuad(Transform parent, string name, Vector3 localPos, float sizeX, float sizeZ, Color col, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            float hx = sizeX * 0.5f;
            float hz = sizeZ * 0.5f;
            var m = new Mesh { name = name + "_Mesh" };
            m.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx, 0f, -hz),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f),
            };
            m.colors = new[] { col, col, col, col };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            mf.sharedMesh = m;
            _clonedModelMeshes.Add(m);
            return go.transform;
        }

        void MountExternalComicTurret(int tier, TruckTurretType turretType)
        {
            string resKey = turretType == TruckTurretType.RotaryGrenade ? "Models/turret_grenade_comic"
                          : (turretType == TruckTurretType.TeslaCoil ? "Models/turret_tesla_comic"
                          : (turretType == TruckTurretType.TwinMg ? "Models/turret_mg_comic" : null));
            GameObject turretPrefab = !string.IsNullOrEmpty(resKey) ? Resources.Load<GameObject>(resKey) : null;
            if (turretPrefab == null) return;

            _turretYawPivot = new GameObject("ExternalTurretYawPivot").transform;
            _turretYawPivot.SetParent(_suspBody, false);
            // 货斗炮座精准坐标：T1/T2/T3/T4 后斗均敞开且抬高至行李架/车厢栏板上方，360° 旋转完整露出枪管与电弧球！
            float mountY = tier >= 4 ? 0.86f : (tier == 1 ? 0.78f : (tier == 2 ? 0.62f : 0.64f));
            float mountZ = tier >= 4 ? -0.58f : (tier == 1 ? -0.60f : -0.62f);
            _turretYawPivot.localPosition = new Vector3(0f, mountY, mountZ);

            _turretRecoilNode = new GameObject("ExternalTurretRecoil").transform;
            _turretRecoilNode.SetParent(_turretYawPivot, false);

            var tInst = Object.Instantiate(turretPrefab, _turretRecoilNode, false);
            tInst.name = "ComicTurretModel_B1";
            tInst.transform.localPosition = Vector3.zero;
            tInst.transform.localRotation = Quaternion.identity;

            Texture2D tAlbedo = Resources.Load<Texture2D>(resKey + "_albedo");
            _turretToonMat = new Material(_toonShader)
            {
                name = "CityToonExternalTurretMat",
                mainTexture = tAlbedo != null ? tAlbedo : Texture2D.whiteTexture,
            };
            _turretToonMat.SetColor("_OutlineColor", new Color32(20, 22, 28, 255));
            _turretToonMat.SetFloat("_OutlineWidth", 0.026f);
            _turretToonMat.SetVector("_LightDir", new Vector4(-0.45f, 0.86f, -0.34f, 0f));

            Bounds tb = default;
            bool hasTb = false;
            foreach (var mf in tInst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh cloned = BakeSmoothOutlineNormals(mf.sharedMesh);
                _clonedModelMeshes.Add(cloned);
                mf.sharedMesh = cloned;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = _turretToonMat;
                if (!hasTb) { tb = cloned.bounds; hasTb = true; }
                else tb.Encapsulate(cloned.bounds);
            }
            if (hasTb)
            {
                float maxDim = Mathf.Max(0.01f, Mathf.Max(tb.size.x, tb.size.z));
                float sc = 0.82f / maxDim;
                tInst.transform.localScale = Vector3.one * sc;
                tInst.transform.localPosition = new Vector3(-tb.center.x * sc, -tb.min.y * sc, -tb.center.z * sc);
            }
        }

        void MountExternalSideWeapons(int tier, TruckSideWeaponType sideWeapon)
        {
            _leftSideModTr = null;
            _rightSideModTr = null;
            _sideModIsBuzzsaw = sideWeapon == TruckSideWeaponType.Buzzsaw;
            if (sideWeapon == TruckSideWeaponType.None) return;

            string resKey = _sideModIsBuzzsaw ? "Models/mod_side_saw_comic" : "Models/mod_side_flame_comic";
            GameObject modPrefab = Resources.Load<GameObject>(resKey);
            if (modPrefab == null) return;

            Texture2D mAlbedo = Resources.Load<Texture2D>(resKey + "_albedo");
            _sideWeaponToonMat = new Material(_toonShader)
            {
                name = "CityToonExternalSideWeaponMat",
                mainTexture = mAlbedo != null ? mAlbedo : Texture2D.whiteTexture,
            };
            _sideWeaponToonMat.SetColor("_OutlineColor", new Color32(20, 22, 28, 255));
            _sideWeaponToonMat.SetFloat("_OutlineWidth", 0.024f);
            _sideWeaponToonMat.SetVector("_LightDir", new Vector4(-0.45f, 0.86f, -0.34f, 0f));

            float sideX = tier >= 4 ? 0.56f : 0.50f;
            float sideY = tier >= 4 ? 0.56f : 0.34f;
            float sideZ = _sideModIsBuzzsaw ? -0.04f : -0.02f;
            float targetSpan = _sideModIsBuzzsaw ? 0.78f : 0.82f;

            for (int side = -1; side <= 1; side += 2)
            {
                var pivot = new GameObject(side < 0 ? "ExternalSideMod_L" : "ExternalSideMod_R").transform;
                pivot.SetParent(_suspBody, false);
                pivot.localPosition = new Vector3(side * sideX, sideY, sideZ);
                float yaw = _sideModIsBuzzsaw ? (side < 0 ? -86f : 86f) : (side < 0 ? -12f : 12f);
                pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);

                var mInst = Object.Instantiate(modPrefab, pivot, false);
                mInst.name = side < 0 ? "SideWeaponModel_L" : "SideWeaponModel_R";
                mInst.transform.localPosition = Vector3.zero;
                mInst.transform.localRotation = Quaternion.identity;

                Bounds mb = default;
                bool hasMb = false;
                foreach (var mf in mInst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    Mesh cloned = BakeSmoothOutlineNormals(mf.sharedMesh);
                    _clonedModelMeshes.Add(cloned);
                    mf.sharedMesh = cloned;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = _sideWeaponToonMat;
                    if (!hasMb) { mb = cloned.bounds; hasMb = true; }
                    else mb.Encapsulate(cloned.bounds);
                }
                if (hasMb)
                {
                    float maxDim = Mathf.Max(0.01f, Mathf.Max(mb.size.x, mb.size.z));
                    float sc = targetSpan / maxDim;
                    mInst.transform.localScale = Vector3.one * sc;
                    // 将 -Z 底座支架严丝合缝贴合车体侧板 (localZ = 0)
                    mInst.transform.localPosition = new Vector3(
                        -mb.center.x * sc,
                        -mb.center.y * sc,
                        -mb.min.z * sc - 0.04f);
                }

                if (side < 0) _leftSideModTr = pivot;
                else _rightSideModTr = pivot;
            }
        }

        static Mesh BakeSmoothOutlineNormals(Mesh src, bool preserveVertexColors = false)
        {
            var mesh = Object.Instantiate(src);
            mesh.name = src.name + "_ComicSmooth";
            var verts = mesh.vertices;
            var normals = mesh.normals;
            if (normals == null || normals.Length != verts.Length)
            {
                mesh.RecalculateNormals();
                normals = mesh.normals;
            }
            var avgMap = new Dictionary<Vector3Int, Vector3>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                var k = new Vector3Int(
                    Mathf.RoundToInt(verts[i].x * 1000f),
                    Mathf.RoundToInt(verts[i].y * 1000f),
                    Mathf.RoundToInt(verts[i].z * 1000f));
                if (avgMap.TryGetValue(k, out var acc)) avgMap[k] = acc + normals[i];
                else avgMap[k] = normals[i];
            }
            var srcCols = preserveVertexColors ? mesh.colors32 : null;
            bool hasSrcCols = preserveVertexColors && srcCols != null && srcCols.Length == verts.Length;
            var tangents = new Vector4[verts.Length];
            var colors = new Color32[verts.Length];
            var uv2 = new Vector2[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var k = new Vector3Int(
                    Mathf.RoundToInt(verts[i].x * 1000f),
                    Mathf.RoundToInt(verts[i].y * 1000f),
                    Mathf.RoundToInt(verts[i].z * 1000f));
                Vector3 sn = avgMap[k].sqrMagnitude > 1e-6f ? avgMap[k].normalized : normals[i];
                tangents[i] = new Vector4(sn.x, sn.y, sn.z, 1f);
                if (hasSrcCols)
                {
                    Color32 sc = srcCols[i];
                    colors[i] = new Color32(sc.r, sc.g, sc.b, 200);
                }
                else
                {
                    colors[i] = new Color32(255, 255, 255, 220);
                }
                uv2[i] = new Vector2(0f, preserveVertexColors ? 0.42f : 0.25f);
            }
            mesh.tangents = tangents;
            mesh.colors32 = colors;
            mesh.uv2 = uv2;
            return mesh;
        }

        void BuildThreeDimensionalWarTruck(int tier, int frontRamLv, TruckTurretType turret, TruckSideWeaponType sideWeapon)
        {
            var mb = new ComicMeshBuilder();

            // 涂装色板：Tier 0=废土沙漠赭黄, Tier 1=战地军绿铁甲, Tier 2=黑曜重装金边
            Color bodyMain = tier == 0 ? new Color32(214, 158, 66, 255)
                           : (tier == 1 ? new Color32(116, 134, 88, 255) : new Color32(68, 72, 82, 255));
            Color bodyAccent = tier == 0 ? new Color32(168, 96, 48, 255)
                             : (tier == 1 ? new Color32(218, 168, 54, 255) : new Color32(236, 178, 48, 255));
            Color darkSteel = new Color32(52, 56, 64, 255);
            Color midSteel = new Color32(118, 126, 138, 255);
            Color tireRubber = new Color32(40, 42, 48, 255);
            Color rimAlloy = tier >= 2 ? new Color32(212, 166, 58, 255) : new Color32(158, 164, 174, 255);
            Color visorCyan = new Color32(104, 218, 248, 255);
            Color bedInterior = new Color32(44, 46, 52, 255);

            // A. 四轮独立悬挂总成（前轮带转向节 SteerPivot，全部四轮带滚动轴 SpinPivot）
            Vector3[] wheelOffsets =
            {
                new Vector3(-0.46f, 0.21f,  0.54f), // FL
                new Vector3( 0.46f, 0.21f,  0.54f), // FR
                new Vector3(-0.47f, 0.22f, -0.52f), // RL
                new Vector3( 0.47f, 0.22f, -0.52f), // RR
            };

            for (int w = 0; w < 4; w++)
            {
                bool isFront = w < 2;
                var mount = new GameObject("WheelMount_" + w).transform;
                mount.SetParent(_yawRoot, false);
                mount.localPosition = wheelOffsets[w];

                Transform spinParent = mount;
                if (isFront)
                {
                    var steer = new GameObject("SteerPivot_" + w).transform;
                    steer.SetParent(mount, false);
                    _wheelSteerPivots[w] = steer;
                    spinParent = steer;
                }

                var spin = new GameObject("SpinPivot_" + w).transform;
                spin.SetParent(spinParent, false);
                _wheelSpinPivots[w] = spin;

                mb.Clear();
                float r = isFront ? 0.21f : (tier >= 2 ? 0.24f : 0.22f);
                float width = (!isFront && tier >= 2) ? 0.26f : 0.19f;
                mb.AddCylinderAlongX(Vector3.zero, r, width, 12, tireRubber, rimAlloy, ComicMeshBuilder.UvTread, 0.85f);
                // 轮毂十字辐条凸块（让旋转肉眼清晰可见！）
                float outSign = (w % 2 == 0) ? -1f : 1f;
                mb.AddBox(new Vector3(outSign * (width * 0.5f + 0.01f), 0f, 0f), new Vector3(0.03f, r * 1.15f, 0.065f), rimAlloy, ComicMeshBuilder.UvPlain, 0.5f, 0f, 0.7f);
                mb.AddBox(new Vector3(outSign * (width * 0.5f + 0.01f), 0f, 0f), new Vector3(0.03f, 0.065f, r * 1.15f), rimAlloy, ComicMeshBuilder.UvPlain, 0.5f, 0f, 0.7f);
                AttachMesh(spin, "WheelMesh_" + w, mb.Bake("Wheel_" + w));
            }

            // B. 弹簧悬挂主车体总成 (_suspBody)
            _suspBody = new GameObject("SuspensionChassisBody").transform;
            _suspBody.SetParent(_yawRoot, false);
            _suspBody.localPosition = new Vector3(0f, 0.24f, 0f);

            mb.Clear();
            // 1. 底盘大梁与前后外扩装甲轮眉
            mb.AddBox(new Vector3(0f, 0.02f, 0f), new Vector3(0.82f, 0.12f, 1.66f), darkSteel, ComicMeshBuilder.UvMetal, 0.9f);
            mb.AddTaperedBox(new Vector3(-0.44f, 0.10f, 0.54f), new Vector3(0.22f, 0.13f, 0.54f), new Vector3(0.18f, 0.13f, 0.42f), Vector3.zero, darkSteel, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvMetal, 0.8f);
            mb.AddTaperedBox(new Vector3( 0.44f, 0.10f, 0.54f), new Vector3(0.22f, 0.13f, 0.54f), new Vector3(0.18f, 0.13f, 0.42f), Vector3.zero, darkSteel, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvMetal, 0.8f);
            mb.AddTaperedBox(new Vector3(-0.45f, 0.11f, -0.52f), new Vector3(0.24f, 0.14f, 0.58f), new Vector3(0.19f, 0.14f, 0.44f), Vector3.zero, darkSteel, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvMetal, 0.8f);
            mb.AddTaperedBox(new Vector3( 0.45f, 0.11f, -0.52f), new Vector3(0.24f, 0.14f, 0.58f), new Vector3(0.19f, 0.14f, 0.44f), Vector3.zero, darkSteel, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvMetal, 0.8f);

            // 2. 前倾流线装甲引擎盖 + V8 机械增压进气鼓包 + 水箱格栅与发光双圆大灯
            mb.AddTaperedBox(new Vector3(0f, 0.20f, 0.56f), new Vector3(0.88f, 0.24f, 0.62f), new Vector3(0.80f, 0.24f, 0.56f), new Vector3(0f, -0.03f, -0.02f),
                bodyMain, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvMetal, 1.0f, 0f, 0.65f);
            // 引擎盖中央增压进气口
            mb.AddTaperedBox(new Vector3(0f, 0.34f, 0.54f), new Vector3(0.32f, 0.10f, 0.34f), new Vector3(0.26f, 0.10f, 0.28f), new Vector3(0f, 0f, -0.02f),
                darkSteel, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvHazard, 0.75f, 0f, 0.7f);
            // 前散热格栅 + 左右暖白高亮前大灯 + 保险杠警示条
            mb.AddBox(new Vector3(0f, 0.18f, 0.87f), new Vector3(0.50f, 0.14f, 0.05f), darkSteel, ComicMeshBuilder.UvMetal, 0.65f);
            mb.AddCylinderAlongZ(new Vector3(-0.31f, 0.20f, 0.87f), 0.075f, 0.06f, 8, new Color32(255, 244, 182, 255), 0.65f, 0.95f);
            mb.AddCylinderAlongZ(new Vector3( 0.31f, 0.20f, 0.87f), 0.075f, 0.06f, 8, new Color32(255, 244, 182, 255), 0.65f, 0.95f);
            mb.AddBox(new Vector3(0f, 0.06f, 0.89f), new Vector3(0.92f, 0.11f, 0.10f), bodyAccent, ComicMeshBuilder.UvHazard, 0.9f);

            // 3. 斜倾A柱装甲驾驶室 + 赛璐璐高光防弹前挡风与侧窗 + 车顶警示灯 + 双排气管
            mb.AddTaperedBox(new Vector3(0f, 0.38f, 0.06f), new Vector3(0.88f, 0.40f, 0.54f), new Vector3(0.76f, 0.40f, 0.42f), new Vector3(0f, 0f, -0.03f),
                bodyMain, ComicMeshBuilder.UvMetal, ComicMeshBuilder.UvMetal, 1.0f, 0f, 0.7f);
            // 前防弹玻璃窗 & 左右侧窗
            mb.AddTaperedBox(new Vector3(0f, 0.43f, 0.30f), new Vector3(0.72f, 0.19f, 0.06f), new Vector3(0.66f, 0.19f, 0.06f), new Vector3(0f, 0f, -0.04f),
                visorCyan, ComicMeshBuilder.UvPlain, ComicMeshBuilder.UvPlain, 0.65f, 0.45f, 0.9f);
            mb.AddBox(new Vector3(-0.42f, 0.43f, 0.05f), new Vector3(0.05f, 0.17f, 0.28f), visorCyan, ComicMeshBuilder.UvPlain, 0.55f, 0.38f, 0.8f);
            mb.AddBox(new Vector3( 0.42f, 0.43f, 0.05f), new Vector3(0.05f, 0.17f, 0.28f), visorCyan, ComicMeshBuilder.UvPlain, 0.55f, 0.38f, 0.8f);
            // 驾驶室防晒装甲眉檐 & 车顶琥珀警示灯
            mb.AddBox(new Vector3(0f, 0.55f, 0.28f), new Vector3(0.78f, 0.05f, 0.12f), bodyAccent, ComicMeshBuilder.UvMetal, 0.7f);
            mb.AddBox(new Vector3(-0.24f, 0.60f, 0.18f), new Vector3(0.14f, 0.06f, 0.08f), new Color32(255, 168, 38, 255), ComicMeshBuilder.UvPlain, 0.55f, 0.90f);
            // 双立式重卡排气管（驾驶室后背左右两侧）
            mb.AddCylinderAlongX(Vector3.zero, 0.01f, 0.01f, 4, darkSteel, darkSteel, ComicMeshBuilder.UvPlain); // dummy no-op safe
            mb.AddBox(new Vector3(-0.44f, 0.46f, -0.22f), new Vector3(0.075f, 0.52f, 0.075f), darkSteel, ComicMeshBuilder.UvMetal, 0.75f);
            mb.AddBox(new Vector3( 0.44f, 0.46f, -0.22f), new Vector3(0.075f, 0.52f, 0.075f), darkSteel, ComicMeshBuilder.UvMetal, 0.75f);
            mb.AddBox(new Vector3(-0.44f, 0.73f, -0.22f), new Vector3(0.09f, 0.05f, 0.09f), new Color32(255, 128, 42, 255), ComicMeshBuilder.UvPlain, 0.55f, 0.75f);
            mb.AddBox(new Vector3( 0.44f, 0.73f, -0.22f), new Vector3(0.09f, 0.05f, 0.09f), new Color32(255, 128, 42, 255), ComicMeshBuilder.UvPlain, 0.55f, 0.75f);

            // 4. 真实镂空敞开式皮卡货斗（底板 + 左右侧围栏 + 尾门 + 红亮刹车尾灯 + 警示后杠）
            mb.AddBox(new Vector3(0f, 0.12f, -0.54f), new Vector3(0.80f, 0.08f, 0.68f), bedInterior, ComicMeshBuilder.UvMetal, 0.7f);
            mb.AddBox(new Vector3(-0.41f, 0.24f, -0.54f), new Vector3(0.09f, 0.24f, 0.70f), bodyMain, ComicMeshBuilder.UvMetal, 0.95f);
            mb.AddBox(new Vector3( 0.41f, 0.24f, -0.54f), new Vector3(0.09f, 0.24f, 0.70f), bodyMain, ComicMeshBuilder.UvMetal, 0.95f);
            mb.AddBox(new Vector3(0f, 0.23f, -0.86f), new Vector3(0.86f, 0.22f, 0.08f), bodyMain, ComicMeshBuilder.UvMetal, 0.95f);
            // 高阶侧裙装甲护板
            if (tier >= 1)
            {
                mb.AddBox(new Vector3(-0.47f, 0.20f, -0.05f), new Vector3(0.05f, 0.14f, 0.76f), bodyAccent, tier >= 2 ? ComicMeshBuilder.UvHazard : ComicMeshBuilder.UvMetal, 0.8f);
                mb.AddBox(new Vector3( 0.47f, 0.20f, -0.05f), new Vector3(0.05f, 0.14f, 0.76f), bodyAccent, tier >= 2 ? ComicMeshBuilder.UvHazard : ComicMeshBuilder.UvMetal, 0.8f);
            }
            // 双红亮 LED 尾灯 + 后防撞杠
            mb.AddBox(new Vector3(-0.33f, 0.24f, -0.90f), new Vector3(0.14f, 0.09f, 0.04f), new Color32(255, 52, 58, 255), ComicMeshBuilder.UvPlain, 0.6f, 0.92f);
            mb.AddBox(new Vector3( 0.33f, 0.24f, -0.90f), new Vector3(0.14f, 0.09f, 0.04f), new Color32(255, 52, 58, 255), ComicMeshBuilder.UvPlain, 0.6f, 0.92f);
            mb.AddBox(new Vector3(0f, 0.07f, -0.91f), new Vector3(0.90f, 0.10f, 0.09f), darkSteel, ComicMeshBuilder.UvHazard, 0.85f);

            AttachMesh(_suspBody, "ChassisBodyMesh", mb.Bake("WarTruckBody"));

            // C. 前置破障尖刺铲 / 碎尸滚筒总成 (_frontRamGroup)
            _frontRamGroup = new GameObject("FrontCrusherRam3D");
            _frontRamGroup.transform.SetParent(_suspBody, false);
            _frontRamGroup.transform.localPosition = new Vector3(0f, 0.06f, 0.98f);

            mb.Clear();
            Color plowCol = frontRamLv >= 4 ? new Color32(236, 174, 46, 255) : midSteel;
            // V 字重型破障铲翼
            mb.AddTaperedBox(new Vector3(-0.24f, 0.04f, 0.06f), new Vector3(0.50f, 0.22f, 0.12f), new Vector3(0.46f, 0.22f, 0.08f), new Vector3(0.04f, 0.02f, 0.08f),
                plowCol, ComicMeshBuilder.UvHazard, ComicMeshBuilder.UvMetal, 0.9f);
            mb.AddTaperedBox(new Vector3( 0.24f, 0.04f, 0.06f), new Vector3(0.50f, 0.22f, 0.12f), new Vector3(0.46f, 0.22f, 0.08f), new Vector3(-0.04f, 0.02f, 0.08f),
                plowCol, ComicMeshBuilder.UvHazard, ComicMeshBuilder.UvMetal, 0.9f);
            AttachMesh(_frontRamGroup.transform, "PlowBlade", mb.Bake("PlowBlade"));

            var rollerPivot = new GameObject("RamSawRollerSpin").transform;
            rollerPivot.SetParent(_frontRamGroup.transform, false);
            rollerPivot.localPosition = new Vector3(0f, 0.02f, 0.18f);
            _frontRamRollerSpin = rollerPivot;
            mb.Clear();
            mb.AddCylinderAlongX(Vector3.zero, 0.10f, 0.84f, 8, midSteel, bodyAccent, ComicMeshBuilder.UvHazard, 0.75f);
            for (int k = -2; k <= 2; k++)
                mb.AddBox(new Vector3(k * 0.16f, 0f, 0f), new Vector3(0.04f, 0.26f, 0.26f), new Color32(215, 222, 232, 255), ComicMeshBuilder.UvPlain, 0.55f, 0.1f, 0.8f);
            AttachMesh(rollerPivot, "RollerMesh", mb.Bake("RollerMesh"));
            _frontRamGroup.SetActive(frontRamLv >= 2);

            // D. 左右侧舷 3D 水平圆锯盘 / 喷火器
            if (sideWeapon == TruckSideWeaponType.Buzzsaw)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var armGo = new GameObject(s < 0 ? "LeftSawMount" : "RightSawMount").transform;
                    armGo.SetParent(_suspBody, false);
                    armGo.localPosition = new Vector3(s * 0.66f, 0.08f, -0.04f);

                    mb.Clear();
                    mb.AddBox(new Vector3(-s * 0.16f, 0.02f, 0f), new Vector3(0.28f, 0.06f, 0.09f), darkSteel, ComicMeshBuilder.UvMetal, 0.7f);
                    AttachMesh(armGo, "Strut", mb.Bake("SawStrut"));

                    var sawSpin = new GameObject("SawBladeSpin").transform;
                    sawSpin.SetParent(armGo, false);
                    mb.Clear();
                    mb.AddSawDiscHorizontal(Vector3.zero, 0.19f, 0.28f, 0.035f, 12, new Color32(226, 234, 245, 255), new Color32(232, 82, 48, 255));
                    AttachMesh(sawSpin, "Blade", mb.Bake("SawBlade"));
                    if (s < 0) _leftSawSpin = sawSpin; else _rightSawSpin = sawSpin;
                }
            }
            else if (sideWeapon == TruckSideWeaponType.Flamethrower)
            {
                mb.Clear();
                for (int s = -1; s <= 1; s += 2)
                {
                    mb.AddCylinderAlongZ(new Vector3(s * 0.54f, 0.18f, -0.10f), 0.085f, 0.42f, 8, new Color32(216, 62, 44, 255), 0.75f);
                    mb.AddCylinderAlongZ(new Vector3(s * 0.56f, 0.18f, 0.18f), 0.045f, 0.22f, 6, bodyAccent, 0.65f, 0.35f);
                }
                AttachMesh(_suspBody, "SideFlamers", mb.Bake("SideFlamers"));
            }

            // E. 车顶 360° 独立旋转武器塔 (_turretYawPivot + _turretRecoilNode)
            _turretYawPivot = new GameObject("RoofTurretYawPivot").transform;
            _turretYawPivot.SetParent(_suspBody, false);
            _turretYawPivot.localPosition = new Vector3(0f, 0.60f, 0.02f);

            _turretRecoilNode = new GameObject("TurretRecoilNode").transform;
            _turretRecoilNode.SetParent(_turretYawPivot, false);

            mb.Clear();
            // 旋转装甲底座
            mb.AddCylinderAlongX(Vector3.zero, 0.01f, 0.01f, 4, darkSteel, darkSteel, ComicMeshBuilder.UvPlain);
            mb.AddBox(new Vector3(0f, 0.03f, 0f), new Vector3(0.32f, 0.07f, 0.32f), darkSteel, ComicMeshBuilder.UvMetal, 0.75f);

            if (turret == TruckTurretType.TwinMg)
            {
                // 防弹枪盾 + 双联加特林长枪管
                mb.AddTaperedBox(new Vector3(0f, 0.15f, 0.06f), new Vector3(0.34f, 0.18f, 0.10f), new Vector3(0.28f, 0.18f, 0.08f), Vector3.zero, bodyAccent, ComicMeshBuilder.UvHazard, ComicMeshBuilder.UvMetal, 0.8f);
                mb.AddBox(new Vector3(0f, 0.13f, -0.06f), new Vector3(0.24f, 0.14f, 0.22f), darkSteel, ComicMeshBuilder.UvMetal, 0.75f);
                mb.AddCylinderAlongZ(new Vector3(-0.08f, 0.14f, 0.30f), 0.042f, 0.48f, 6, midSteel, 0.7f);
                mb.AddCylinderAlongZ(new Vector3( 0.08f, 0.14f, 0.30f), 0.042f, 0.48f, 6, midSteel, 0.7f);
            }
            else if (turret == TruckTurretType.RotaryGrenade)
            {
                // 六联转轮重型榴弹巢
                mb.AddCylinderAlongZ(new Vector3(0f, 0.16f, 0.04f), 0.17f, 0.28f, 8, bodyAccent, 0.85f);
                mb.AddCylinderAlongZ(new Vector3(0f, 0.16f, 0.26f), 0.10f, 0.26f, 8, darkSteel, 0.75f);
            }
            else // TeslaCoil
            {
                // 黄铜线圈核心 + 三层高亮冰蓝等离子电弧环
                mb.AddBox(new Vector3(0f, 0.22f, 0f), new Vector3(0.15f, 0.36f, 0.15f), new Color32(196, 128, 56, 255), ComicMeshBuilder.UvMetal, 0.7f);
                mb.AddBox(new Vector3(0f, 0.14f, 0f), new Vector3(0.34f, 0.055f, 0.34f), new Color32(82, 236, 255, 255), ComicMeshBuilder.UvPlain, 0.65f, 0.95f);
                mb.AddBox(new Vector3(0f, 0.25f, 0f), new Vector3(0.28f, 0.055f, 0.28f), new Color32(118, 246, 255, 255), ComicMeshBuilder.UvPlain, 0.65f, 0.98f);
                mb.AddBox(new Vector3(0f, 0.38f, 0f), new Vector3(0.18f, 0.14f, 0.18f), new Color32(185, 252, 255, 255), ComicMeshBuilder.UvPlain, 0.70f, 1.0f);
            }
            AttachMesh(_turretRecoilNode, "TurretMesh", mb.Bake("RoofTurret"));

            // F. 敞开货斗内真实码放的 7 件 3D 木箱与蓝色净水桶（由车斗侧壁自然 Z-Buffer 遮挡！）
            _cargoCrateGos.Clear();
            Vector3[] crateSlots =
            {
                new Vector3(-0.18f, 0.26f, -0.40f),
                new Vector3( 0.18f, 0.26f, -0.42f),
                new Vector3(-0.16f, 0.26f, -0.70f),
                new Vector3( 0.17f, 0.26f, -0.68f),
                new Vector3( 0.00f, 0.46f, -0.52f),
                new Vector3(-0.15f, 0.46f, -0.72f),
                new Vector3( 0.04f, 0.65f, -0.58f),
            };
            for (int c = 0; c < 7; c++)
            {
                var cgo = new GameObject("BedCargo3D_" + c);
                cgo.transform.SetParent(_suspBody, false);
                cgo.transform.localPosition = crateSlots[c];
                cgo.transform.localRotation = Quaternion.Euler(0f, (c * 17f) % 24f - 12f, 0f);
                mb.Clear();
                bool isBlueDrum = (c == 1 || c == 5);
                if (isBlueDrum)
                    mb.AddBox(Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), new Color32(68, 156, 224, 255), ComicMeshBuilder.UvMetal, 0.7f);
                else
                    mb.AddBox(Vector3.zero, new Vector3(0.28f, 0.22f, 0.26f), new Color32(198, 146, 82, 255), ComicMeshBuilder.UvWood, 0.75f);
                AttachMesh(cgo.transform, "CrateMesh", mb.Bake("Crate_" + c));
                cgo.SetActive(false);
                _cargoCrateGos.Add(cgo);
            }
        }

        void AttachMesh(Transform parent, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _toonMat;
        }

        /// <summary>每帧驱动 360° 丝滑转向、前轮偏转、四轮滚动、悬挂俯仰侧倾、炮塔独立索敌与状态闪光。</summary>
        public void SyncFrame(
            float dt,
            Vector2 truckWorldPos,
            Vector2 truckVel,
            Vector2 truckFacing,
            Vector2? turretAimWorldPos,
            float turretRecoil01,
            int activeCargoCount,
            int sortingOrder,
            bool hitFlash,
            bool goldDozer,
            bool shieldOn,
            bool nitroOn)
        {
            if (_displayQuadMr == null) return;
            if (!_useTurntable2D && _yawRoot == null) return;

            // 平滑响应路沿台阶高度抬升 + 过坎弹簧颠簸
            _curbLiftCurrent = Mathf.Lerp(_curbLiftCurrent, _curbLiftTarget, Mathf.Min(1f, dt * 16f));
            float curbBounceY = 0f;
            float curbPitchKick = 0f;
            if (_curbBumpAmp > 0.002f)
            {
                _curbBumpPhase += dt * 26f;
                curbBounceY = Mathf.Sin(_curbBumpPhase) * _curbBumpAmp;
                curbPitchKick = Mathf.Cos(_curbBumpPhase) * _curbBumpAmp * 46f;
                _curbBumpAmp = Mathf.Lerp(_curbBumpAmp, 0f, Mathf.Min(1f, dt * 8.5f));
            }

            _displayQuadMr.transform.localPosition = new Vector3(truckWorldPos.x, truckWorldPos.y + _curbLiftCurrent, 0f);
            _displayQuadMr.sortingOrder = sortingOrder;
            if (_locatorRingMr != null)
            {
                _locatorRingMr.transform.localPosition = new Vector3(truckWorldPos.x, truckWorldPos.y + _curbLiftCurrent - 0.06f, 0f);
                float ringPulse = 1f + Mathf.Sin(Time.time * 3.4f) * 0.032f;
                _locatorRingMr.transform.localScale = new Vector3(ringPulse, ringPulse, 1f);
            }

            // 1. 屏幕 2:1 车头朝向 (truckFacing) 精确逆投影为 3D 车身航向，让漂移侧滑角 (Drift Slip) 清晰可见！
            Vector2 dir2D = truckFacing.sqrMagnitude > 0.04f ? truckFacing.normalized : (truckVel.sqrMagnitude > 0.06f ? truckVel.normalized : new Vector2(-0.85f, -0.42f).normalized);
            Vector3 dir3D = new Vector3(dir2D.x, 0f, dir2D.y * 2.0f).normalized;
            float targetYaw = Mathf.Atan2(dir3D.x, dir3D.z) * Mathf.Rad2Deg;

            if (!_yawInitialized)
            {
                _currentYawDeg = targetYaw;
                _turretWorldYawDeg = targetYaw;
                _yawVel = 0f;
                _yawInitialized = true;
            }
            float prevYaw = _currentYawDeg;
            _currentYawDeg = Mathf.SmoothDampAngle(_currentYawDeg, targetYaw, ref _yawVel, nitroOn ? 0.040f : 0.056f, 840f, Mathf.Max(0.001f, dt));

            if (_useTurntable2D)
            {
                SyncTurntable2DFrame(dt, truckWorldPos, truckVel, hitFlash, goldDozer, shieldOn, nitroOn);
                return;
            }

            _yawRoot.localRotation = Quaternion.Euler(0f, _currentYawDeg, 0f);
            if (_sunShadowPivot != null)
                _sunShadowPivot.localRotation = Quaternion.Euler(0f, _currentYawDeg, 0f);

            // 2. 前双轮 Ackermann 转向 + 漂移反打方向偏角（同时响应转向角速度与车尾侧滑！）
            float yawDelta = Mathf.DeltaAngle(prevYaw, targetYaw);
            float driftSteer = 0f;
            if (truckVel.sqrMagnitude > 0.35f)
            {
                Vector3 vel3D = new Vector3(truckVel.x, 0f, truckVel.y * 2.0f).normalized;
                float velYaw = Mathf.Atan2(vel3D.x, vel3D.z) * Mathf.Rad2Deg;
                driftSteer = Mathf.Clamp(Mathf.DeltaAngle(_currentYawDeg, velYaw) * 0.45f, -18f, 18f);
            }
            float wantSteer = Mathf.Clamp(yawDelta * 1.65f + driftSteer, -34f, 34f);
            _steerVisualDeg = Mathf.Lerp(_steerVisualDeg, wantSteer, Mathf.Min(1f, dt * 16f));
            for (int i = 0; i < 2; i++)
            {
                if (_wheelSteerPivots[i] != null)
                    _wheelSteerPivots[i].localRotation = Quaternion.Euler(0f, _steerVisualDeg, 0f);
                if (_wheelAoShadows[i] != null)
                    _wheelAoShadows[i].localRotation = Quaternion.Euler(0f, _steerVisualDeg * 0.7f, 0f);
            }

            // 3. 四轮真实滚动角速度（按车速精准换算轮胎周长滚动，让 12 枚胎块与亮黄螺栓转速肉眼清晰可见！）
            float speed3D = new Vector2(truckVel.x, truckVel.y * 2.0f).magnitude;
            _wheelSpinDeg = (_wheelSpinDeg + speed3D * 275f * dt) % 360f;
            for (int w = 0; w < 4; w++)
                if (_wheelSpinPivots[w] != null)
                    _wheelSpinPivots[w].localRotation = Quaternion.Euler(_wheelSpinDeg, 0f, 0f);

            // 4. 弹簧悬挂动态：转弯离心外倾 (Roll) + 加速抬头/货箱压沉/过路沿颠簸 (Pitch) + 猛撞弹性压缩 + V8 怠速微震
            Vector2 accel = dt > 0.0005f ? (truckVel - _lastVel) / dt : Vector2.zero;
            _lastVel = truckVel;
            float fwdAccel = Vector2.Dot(accel, dir2D);
            _cargoSlamDip = Mathf.MoveTowards(_cargoSlamDip, 0f, dt * 0.95f);
            if (_ramSquashTimer > 0f) _ramSquashTimer = Mathf.Max(0f, _ramSquashTimer - dt);

            float cargoPitch = _cargoSlamDip * 34f; // 物资砸入后斗：车尾下沉、车头微翘
            float targetPitch = Mathf.Clamp(-fwdAccel * 0.55f - (nitroOn ? 4.4f : 0f) - cargoPitch - curbPitchKick, -10.5f, 8.5f);
            float targetRoll = Mathf.Clamp(-_yawVel * 0.048f - driftSteer * 0.35f, -13.5f, 13.5f);

            _bodyPitchDeg = Mathf.Lerp(_bodyPitchDeg, targetPitch, Mathf.Min(1f, dt * 11f));
            _bodyRollDeg = Mathf.Lerp(_bodyRollDeg, targetRoll, Mathf.Min(1f, dt * 11f));

            float v8Rumble = _wreckedCharred ? 0f : Mathf.Sin(Time.time * (speed3D > 0.4f ? 40f : 18f)) * (speed3D > 0.4f ? 0.016f : 0.007f);
            _suspBody.localPosition = new Vector3(0f, 0.24f + v8Rumble - _cargoSlamDip * 0.38f + curbBounceY, 0f);
            _suspBody.localRotation = Quaternion.Euler(_bodyPitchDeg, 0f, _bodyRollDeg);

            if (_ramSquashTimer > 0f)
            {
                float sq = Mathf.Sin((_ramSquashTimer / 0.14f) * Mathf.PI);
                _suspBody.localScale = new Vector3(1f + sq * 0.08f, 1f + sq * 0.06f, 1f - sq * 0.10f);
            }
            else
            {
                _suspBody.localScale = Vector3.one;
            }

            // 5. 前置滚筒与双侧圆锯 3D 高速旋转
            if (_frontRamGroup != null && goldDozer && !_frontRamGroup.activeSelf)
                _frontRamGroup.SetActive(true);
            if (_frontRamRollerSpin != null && _frontRamGroup.activeSelf)
                _frontRamRollerSpin.localRotation = Quaternion.Euler(_wheelSpinDeg * 1.6f, 0f, 0f);

            float sawDeg = Time.time * 920f;
            if (_leftSawSpin != null) _leftSawSpin.localRotation = Quaternion.Euler(0f, sawDeg, 0f);
            if (_rightSawSpin != null) _rightSawSpin.localRotation = Quaternion.Euler(0f, -sawDeg, 0f);
            if (_sideModIsBuzzsaw && (_leftSideModTr != null || _rightSideModTr != null))
            {
                float buzz = Mathf.Sin(Time.time * 58f) * 2.2f;
                if (_leftSideModTr != null) _leftSideModTr.localRotation = Quaternion.Euler(buzz, -86f, 0f);
                if (_rightSideModTr != null) _rightSideModTr.localRotation = Quaternion.Euler(-buzz, 86f, 0f);
            }

            // 6. 车顶 360° 独立索敌炮塔 + 枪管轴向后坐力
            if (_turretYawPivot != null)
            {
                float wantTurretWorldYaw = _currentYawDeg;
                if (turretAimWorldPos.HasValue)
                {
                    Vector2 aim2D = turretAimWorldPos.Value - truckWorldPos;
                    if (aim2D.sqrMagnitude > 0.04f)
                        wantTurretWorldYaw = Mathf.Atan2(aim2D.x, aim2D.y * 2.0f) * Mathf.Rad2Deg;
                }
                _turretWorldYawDeg = Mathf.LerpAngle(_turretWorldYawDeg, wantTurretWorldYaw, Mathf.Min(1f, dt * 16f));
                _turretYawPivot.localRotation = Quaternion.Euler(0f, _turretWorldYawDeg - _currentYawDeg, 0f);
                if (_turretRecoilNode != null)
                    _turretRecoilNode.localPosition = new Vector3(0f, 0f, -turretRecoil01 * 0.11f);
            }

            // 7. 同步货斗内 3D 物资箱层数
            for (int c = 0; c < _cargoCrateGos.Count; c++)
            {
                bool show = c < activeCargoCount;
                if (_cargoCrateGos[c].activeSelf != show)
                    _cargoCrateGos[c].SetActive(show);
            }

            // 8. 材质状态闪光（保留纯黑漫画外轮廓线不变灰！）
            Color flash = new Color(1f, 1f, 1f, 0f);
            if (hitFlash) flash = new Color(1f, 0.42f, 0.32f, 0.58f);
            else if (goldDozer) flash = new Color(1f, 0.88f, 0.32f, 0.42f);
            else if (shieldOn) flash = new Color(0.45f, 1f, 0.86f, 0.34f);
            else if (nitroOn) flash = new Color(1f, 0.84f, 0.46f, 0.20f);
            if (_toonMat != null) _toonMat.SetColor("_FlashColor", flash);
            if (_modelToonMat != null) _modelToonMat.SetColor("_FlashColor", flash);
            if (_wheelToonMat != null) _wheelToonMat.SetColor("_FlashColor", flash);
            if (_turretToonMat != null) _turretToonMat.SetColor("_FlashColor", flash);
            if (_sideWeaponToonMat != null) _sideWeaponToonMat.SetColor("_FlashColor", flash);
        }

        /// <summary>公路推进式专享高速追尾帧驱动：零延迟横向跟手侧倾 + 车轮狂转 + 炮塔前瞄后坐 + 吃门/收货弹性脉冲与实装变身！</summary>
        public void SyncHighwayFrame(
            float dt,
            Vector2 truckWorldPos,
            float lateralVel,
            float forwardRollSpeed,
            Vector2? turretAimWorldPos,
            float turretRecoil01,
            int activeCargoCount,
            int sortingOrder,
            bool hitFlash,
            bool goldDozer,
            bool shieldOn,
            bool nitroOn,
            bool teslaOn)
        {
            if (_displayQuadMr == null) return;
            if (!_useTurntable2D && _yawRoot == null) return;

            _displayQuadMr.transform.localPosition = new Vector3(truckWorldPos.x, truckWorldPos.y, 0f);
            _displayQuadMr.sortingOrder = sortingOrder;

            if (_powerPulseTimer > 0f)
                _powerPulseTimer = Mathf.Max(0f, _powerPulseTimer - dt);
            float pulseWave = _powerPulseTimer > 0f
                ? Mathf.Sin((1f - _powerPulseTimer / Mathf.Max(0.01f, _powerPulseDur)) * Mathf.PI)
                : 0f;

            float quadPop = _baseDisplayScale * (1f + pulseWave * _powerPulseStrength * 0.65f);
            _displayQuadMr.transform.localScale = Vector3.one * quadPop;

            if (_locatorRingMr != null)
            {
                _locatorRingMr.transform.localPosition = new Vector3(truckWorldPos.x, truckWorldPos.y - 0.14f, 0f);
                float ringScale = _baseDisplayScale * (0.94f + Mathf.Min(3, _highwayFirepowerTier) * 0.05f + pulseWave * 0.28f + Mathf.Sin(Time.time * 5.2f) * 0.03f);
                _locatorRingMr.transform.localScale = new Vector3(ringScale, ringScale * 0.85f, 1f);
                _locatorRingMr.sortingOrder = sortingOrder - 20;
            }

            // 1. 公路推进灵敏偏航：车头正朝前 (+Z, yaw=0)，横移时车头敏捷偏转 ±18° 并瞬间回正
            float targetYaw = Mathf.Clamp(lateralVel * 2.45f, -18f, 18f);
            _currentYawDeg = Mathf.Lerp(_currentYawDeg, targetYaw, Mathf.Min(1f, dt * 18f));

            if (_useTurntable2D)
            {
                SyncTurntable2DFrame(dt, truckWorldPos, new Vector2(lateralVel, forwardRollSpeed), hitFlash, goldDozer, shieldOn, nitroOn);
                return;
            }

            _yawRoot.localRotation = Quaternion.Euler(0f, _currentYawDeg, 0f);
            if (_sunShadowPivot != null)
                _sunShadowPivot.localRotation = Quaternion.Euler(0f, _currentYawDeg, 0f);

            // 2. 前轮转向 + 四轮高速前滚
            float wantSteer = Mathf.Clamp(lateralVel * 4.2f, -32f, 32f);
            _steerVisualDeg = Mathf.Lerp(_steerVisualDeg, wantSteer, Mathf.Min(1f, dt * 20f));
            for (int i = 0; i < 2; i++)
            {
                if (_wheelSteerPivots[i] != null)
                    _wheelSteerPivots[i].localRotation = Quaternion.Euler(0f, _steerVisualDeg, 0f);
                if (_wheelAoShadows[i] != null)
                    _wheelAoShadows[i].localRotation = Quaternion.Euler(0f, _steerVisualDeg * 0.7f, 0f);
            }

            _wheelSpinDeg = (_wheelSpinDeg + Mathf.Max(2.2f, forwardRollSpeed) * 310f * dt) % 360f;
            for (int w = 0; w < 4; w++)
                if (_wheelSpinPivots[w] != null)
                    _wheelSpinPivots[w].localRotation = Quaternion.Euler(_wheelSpinDeg, 0f, 0f);

            // 3. 悬挂动态：横移侧倾 Roll + 氮气抬头 Pitch + 货斗砸箱下沉 + 吃门爆涨脉冲！
            _cargoSlamDip = Mathf.MoveTowards(_cargoSlamDip, 0f, dt * 1.15f);
            if (_ramSquashTimer > 0f) _ramSquashTimer = Mathf.Max(0f, _ramSquashTimer - dt);

            float cargoPitch = _cargoSlamDip * 38f;
            float targetPitch = Mathf.Clamp(-(nitroOn ? 5.6f : 1.4f) - cargoPitch - pulseWave * 5.2f, -13f, 8f);
            float targetRoll = Mathf.Clamp(-lateralVel * 2.15f, -15f, 15f);
            _bodyPitchDeg = Mathf.Lerp(_bodyPitchDeg, targetPitch, Mathf.Min(1f, dt * 15f));
            _bodyRollDeg = Mathf.Lerp(_bodyRollDeg, targetRoll, Mathf.Min(1f, dt * 16f));

            float v8Rumble = _wreckedCharred ? 0f : Mathf.Sin(Time.time * (nitroOn ? 52f : 36f)) * (nitroOn ? 0.022f : 0.012f);
            _suspBody.localPosition = new Vector3(0f, 0.24f + v8Rumble - _cargoSlamDip * 0.42f + pulseWave * 0.08f, 0f);
            _suspBody.localRotation = Quaternion.Euler(_bodyPitchDeg, 0f, _bodyRollDeg);

            float sx = 1f + pulseWave * _powerPulseStrength;
            float sy = 1f + pulseWave * _powerPulseStrength * 0.85f;
            float sz = 1f + pulseWave * _powerPulseStrength * 0.65f;
            if (_ramSquashTimer > 0f)
            {
                float sq = Mathf.Sin((_ramSquashTimer / 0.14f) * Mathf.PI);
                sx += sq * 0.10f;
                sy += sq * 0.07f;
                sz -= sq * 0.11f;
            }
            _suspBody.localScale = new Vector3(sx, sy, sz);

            // 4. 黄金破障滚筒铲 & 双侧圆锯狂转
            if (_runtimeGoldRamRoller != null && _runtimeGoldRamGo != null && _runtimeGoldRamGo.activeSelf)
                _runtimeGoldRamRoller.localRotation = Quaternion.Euler(_wheelSpinDeg * 1.8f, 0f, 0f);
            if (_frontRamRollerSpin != null && _frontRamGroup != null && _frontRamGroup.activeSelf)
                _frontRamRollerSpin.localRotation = Quaternion.Euler(_wheelSpinDeg * 1.8f, 0f, 0f);

            float sawDeg = Time.time * 1120f;
            if (_leftSawSpin != null) _leftSawSpin.localRotation = Quaternion.Euler(0f, sawDeg, 0f);
            if (_rightSawSpin != null) _rightSawSpin.localRotation = Quaternion.Euler(0f, -sawDeg, 0f);
            if (_rtSawSpinL != null) _rtSawSpinL.localRotation = Quaternion.Euler(0f, sawDeg, 0f);
            if (_rtSawSpinR != null) _rtSawSpinR.localRotation = Quaternion.Euler(0f, -sawDeg, 0f);
            if (_sideModIsBuzzsaw && (_leftSideModTr != null || _rightSideModTr != null))
            {
                float buzz = Mathf.Sin(Time.time * 60f) * 2.5f;
                if (_leftSideModTr != null) _leftSideModTr.localRotation = Quaternion.Euler(buzz, -86f, 0f);
                if (_rightSideModTr != null) _rightSideModTr.localRotation = Quaternion.Euler(-buzz, 86f, 0f);
            }

            // 5. 炮塔向前扇形精准跟瞄（默认朝正前 0°，锁敌在前方 ±38° 内灵敏微摆 + 强劲后坐力！）
            if (_turretYawPivot != null)
            {
                float wantTurretYaw = 0f;
                if (turretAimWorldPos.HasValue)
                {
                    Vector2 aim2D = turretAimWorldPos.Value - truckWorldPos;
                    if (aim2D.y > 0.25f)
                        wantTurretYaw = Mathf.Clamp(Mathf.Atan2(aim2D.x, aim2D.y * 1.45f) * Mathf.Rad2Deg, -38f, 38f);
                }
                _turretWorldYawDeg = Mathf.LerpAngle(_turretWorldYawDeg, wantTurretYaw, Mathf.Min(1f, dt * 22f));
                _turretYawPivot.localRotation = Quaternion.Euler(0f, _turretWorldYawDeg - _currentYawDeg, 0f);
                if (_turretRecoilNode != null)
                    _turretRecoilNode.localPosition = new Vector3(0f, 0f, -turretRecoil01 * 0.14f);
            }

            // 6. 实时堆叠 3D 货斗物资箱
            for (int c = 0; c < _cargoCrateGos.Count; c++)
            {
                bool show = c < activeCargoCount;
                if (_cargoCrateGos[c].activeSelf != show)
                    _cargoCrateGos[c].SetActive(show);
            }

            // 7. 材质能量反馈（优先吃门升级高光闪 -> 受击红闪 -> 黄金/磁暴/护盾/氮气状态辉光）
            Color flash = new Color(1f, 1f, 1f, 0f);
            if (hitFlash) flash = new Color(1f, 0.34f, 0.24f, 0.62f);
            else if (pulseWave > 0.04f) flash = new Color(_powerPulseColor.r, _powerPulseColor.g, _powerPulseColor.b, pulseWave * 0.68f);
            else if (goldDozer) flash = new Color(1f, 0.88f, 0.28f, 0.44f);
            else if (teslaOn) flash = new Color(0.26f, 0.90f, 1f, 0.34f);
            else if (shieldOn) flash = new Color(0.38f, 1f, 0.78f, 0.34f);
            else if (nitroOn) flash = new Color(1f, 0.68f, 0.28f, 0.28f);

            if (_toonMat != null) _toonMat.SetColor("_FlashColor", flash);
            if (_modelToonMat != null) _modelToonMat.SetColor("_FlashColor", flash);
            if (_wheelToonMat != null) _wheelToonMat.SetColor("_FlashColor", flash);
            if (_turretToonMat != null) _turretToonMat.SetColor("_FlashColor", flash);
            if (_sideWeaponToonMat != null) _sideWeaponToonMat.SetColor("_FlashColor", flash);
        }

        void SyncTurntable2DFrame(
            float dt,
            Vector2 truckWorldPos,
            Vector2 truckVel,
            bool hitFlash,
            bool goldDozer,
            bool shieldOn,
            bool nitroOn)
        {
            _cargoSlamDip = Mathf.MoveTowards(_cargoSlamDip, 0f, dt * 0.95f);
            if (_ramSquashTimer > 0f) _ramSquashTimer = Mathf.Max(0f, _ramSquashTimer - dt);

            float wrapped = Mathf.Repeat(_currentYawDeg, 360f);
            int frame = Mathf.RoundToInt(wrapped / (360f / TurntableFrames)) % TurntableFrames;
            if (frame != _lastTurntableFrame && _displayQuadMesh != null)
            {
                _lastTurntableFrame = frame;
                int col = frame % TurntableCols;
                int rowFromTop = frame / TurntableCols;
                int rowFromBottom = (TurntableRows - 1) - rowFromTop;
                float u0 = (float)col / TurntableCols;
                float u1 = (float)(col + 1) / TurntableCols;
                float v0 = (float)rowFromBottom / TurntableRows;
                float v1 = (float)(rowFromBottom + 1) / TurntableRows;
                _displayQuadMesh.uv = new[]
                {
                    new Vector2(u0, v0),
                    new Vector2(u0, v1),
                    new Vector2(u1, v1),
                    new Vector2(u1, v0),
                };
            }

            float speed = truckVel.magnitude;
            float rumbleY = Mathf.Sin(Time.time * (speed > 0.4f ? 38f : 16f)) * (speed > 0.4f ? 0.020f : 0.008f);
            float dipY = -_cargoSlamDip * 0.28f;
            _displayQuadMr.transform.localPosition = new Vector3(truckWorldPos.x, truckWorldPos.y + rumbleY + dipY, 0f);

            float sx = 1f;
            float sy = 1f - _cargoSlamDip * 0.14f;
            if (_ramSquashTimer > 0f)
            {
                float sq = Mathf.Sin((_ramSquashTimer / 0.14f) * Mathf.PI);
                sx += sq * 0.09f;
                sy -= sq * 0.07f;
            }
            _displayQuadMr.transform.localScale = new Vector3(sx, sy, 1f);
            float tiltZ = Mathf.Clamp(-_yawVel * 0.015f, -5f, 5f);
            _displayQuadMr.transform.localRotation = Quaternion.Euler(0f, 0f, tiltZ);

            if (_displayMat != null)
            {
                Color tint = Color.white;
                if (hitFlash) tint = new Color(1f, 0.55f, 0.48f, 1f);
                else if (goldDozer) tint = new Color(1f, 0.94f, 0.68f, 1f);
                else if (shieldOn) tint = new Color(0.75f, 1f, 0.94f, 1f);
                else if (nitroOn) tint = new Color(1f, 0.95f, 0.82f, 1f);
                _displayMat.color = tint;
            }
        }

        public void Cleanup()
        {
            if (_displayQuadMr != null)
            {
                KillGo(_displayQuadMr.gameObject);
                _displayQuadMr = null;
            }
            if (_displayQuadMesh != null)
            {
                KillObj(_displayQuadMesh);
                _displayQuadMesh = null;
            }
            if (_studioRoot != null)
            {
                KillGo(_studioRoot);
                _studioRoot = null;
            }
            if (_rt != null)
            {
                _rt.Release();
                KillObj(_rt);
                _rt = null;
            }
            for (int i = 0; i < _clonedModelMeshes.Count; i++)
                KillObj(_clonedModelMeshes[i]);
            _clonedModelMeshes.Clear();
            if (_toonMat != null) { KillObj(_toonMat); _toonMat = null; }
            if (_modelToonMat != null) { KillObj(_modelToonMat); _modelToonMat = null; }
            if (_wheelToonMat != null) { KillObj(_wheelToonMat); _wheelToonMat = null; }
            if (_turretToonMat != null) { KillObj(_turretToonMat); _turretToonMat = null; }
            if (_sideWeaponToonMat != null) { KillObj(_sideWeaponToonMat); _sideWeaponToonMat = null; }
            _leftSideModTr = null;
            _rightSideModTr = null;
            _sideModIsBuzzsaw = false;
            _runtimeGoldRamGo = null;
            _runtimeGoldRamRoller = null;
            _runtimeSideBladesGo = null;
            _rtSawSpinL = null;
            _rtSawSpinR = null;
            _runtimeTurretWingsGo = null;
            _garageArmorPlatesGo = null;
            _garageTurboExhaustGo = null;
            _garageRearMineGo = null;
            _highwayChaseMode = false;
            _highwayFirepowerTier = 0;
            _highwayTempSaws = false;
            _powerPulseTimer = 0f;
            _baseDisplayScale = 1f;
            if (_groundShadowRectMat != null) { KillObj(_groundShadowRectMat); _groundShadowRectMat = null; }
            if (_groundShadowOvalMat != null) { KillObj(_groundShadowOvalMat); _groundShadowOvalMat = null; }
            if (_displayMat != null) { KillObj(_displayMat); _displayMat = null; }
            if (_locatorRingMr != null) { KillGo(_locatorRingMr.gameObject); _locatorRingMr = null; }
            if (_locatorRingMesh != null) { KillObj(_locatorRingMesh); _locatorRingMesh = null; }
            if (_locatorRingMat != null) { KillObj(_locatorRingMat); _locatorRingMat = null; }
            _sunShadowPivot = null;
            for (int i = 0; i < 2; i++) _wheelSteerPivots[i] = null;
            for (int i = 0; i < 4; i++) { _wheelSpinPivots[i] = null; _wheelAoShadows[i] = null; }
            _cargoCrateGos.Clear();
            _useTurntable2D = false;
            _lastTurntableFrame = -1;
        }

        static void EnsureStaticResources()
        {
            if (_toonShader == null)
                _toonShader = Resources.Load<Shader>("Shaders/MoriComicToon") ?? Shader.Find("Mori/ComicToon3D") ?? Shader.Find("Sprites/Default");
            if (_premulShader == null)
                _premulShader = Resources.Load<Shader>("Shaders/MoriPremulQuad") ?? Shader.Find("Mori/PremulQuad") ?? Shader.Find("Sprites/Default");
            if (_trimTex == null)
                _trimTex = BuildComicTrimTexture();
            if (_shadowSoftRectTex == null)
                _shadowSoftRectTex = BuildSoftShadowTexture(roundedRect: true);
            if (_shadowSoftOvalTex == null)
                _shadowSoftOvalTex = BuildSoftShadowTexture(roundedRect: false);
        }

        static Texture2D BuildSoftShadowTexture(bool roundedRect)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                name = roundedRect ? "TruckShadowSoftRect" : "TruckShadowSoftOval",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float a;
                    if (roundedRect)
                    {
                        float qx = Mathf.Max(0f, Mathf.Abs(nx) - 0.42f);
                        float qy = Mathf.Max(0f, Mathf.Abs(ny) - 0.56f);
                        float d = Mathf.Sqrt(qx * qx + qy * qy) / 0.48f;
                        a = Mathf.SmoothStep(1.0f, 0.0f, Mathf.Clamp01(d));
                        a = Mathf.Pow(a, 1.15f);
                    }
                    else
                    {
                        float d = Mathf.Sqrt(nx * nx + ny * ny);
                        a = Mathf.SmoothStep(1.0f, 0.0f, Mathf.Clamp01(d));
                        a = Mathf.Pow(a, 1.35f);
                    }
                    px[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>生成 256x256 2x2 美漫机理贴图：(0,0)拉丝铆钉金属、(1,0)黄黑斜纹警示带、(0,1)货箱木板、(1,1)越野轮胎块纹。</summary>
        static Texture2D BuildComicTrimTexture()
        {
            const int s = 256;
            const int h = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                name = "ComicWarTruckTrimSheet",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var px = new Color32[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int qx = x / h;
                    int qy = y / h;
                    int lx = x % h;
                    int ly = y % h;

                    if (qx == 0 && qy == 0)
                    {
                        // (0,0) Brushed comic steel + panel border seam + corner rivets
                        float streak = Mathf.Sin((lx * 0.18f) + (ly * 0.05f)) * 7f;
                        byte v = (byte)Mathf.Clamp(236f + streak, 200f, 252f);
                        bool border = lx < 5 || lx > h - 6 || ly < 5 || ly > h - 6;
                        bool rivet = ((lx - 14) * (lx - 14) + (ly - 14) * (ly - 14) < 18) ||
                                     ((lx - (h - 15)) * (lx - (h - 15)) + (ly - 14) * (ly - 14) < 18) ||
                                     ((lx - 14) * (lx - 14) + (ly - (h - 15)) * (ly - (h - 15)) < 18) ||
                                     ((lx - (h - 15)) * (lx - (h - 15)) + (ly - (h - 15)) * (ly - (h - 15)) < 18);
                        if (border) px[y * s + x] = new Color32(155, 158, 166, 255);
                        else if (rivet) px[y * s + x] = new Color32(130, 134, 142, 255);
                        else px[y * s + x] = new Color32(v, v, v, 255);
                    }
                    else if (qx == 1 && qy == 0)
                    {
                        // (1,0) Yellow-black hazard stripes
                        int band = ((lx + ly) / 18) % 2;
                        px[y * s + x] = band == 0 ? new Color32(250, 204, 52, 255) : new Color32(42, 44, 50, 255);
                    }
                    else if (qx == 0 && qy == 1)
                    {
                        // (0,1) Comic wooden crate planks + dark plank seams
                        bool seam = (ly % 32 < 4) || lx < 6 || lx > h - 7 || ly < 6 || ly > h - 7 || Mathf.Abs(lx - ly) < 5;
                        float grain = Mathf.Sin(lx * 0.25f + ly * 0.8f) * 9f;
                        byte wv = (byte)Mathf.Clamp(235f + grain, 195f, 250f);
                        px[y * s + x] = seam ? new Color32(118, 86, 52, 255) : new Color32(wv, (byte)(wv - 8), (byte)(wv - 22), 255);
                    }
                    else
                    {
                        // (1,1) Off-road knobby tire tread blocks (high contrast so rolling is super crisp!)
                        int treadRow = (ly / 16) % 2;
                        bool groove = (ly % 16 < 5) || (lx > 56 && lx < 72);
                        byte tv = groove ? (byte)128 : (treadRow == 0 ? (byte)238 : (byte)205);
                        px[y * s + x] = new Color32(tv, tv, tv, 255);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static void KillGo(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        static void KillObj(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
