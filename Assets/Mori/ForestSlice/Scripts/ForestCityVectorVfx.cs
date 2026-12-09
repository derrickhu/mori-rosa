using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》沦陷都市 2:1 等距街区几何与高精度 GPU 矢量特效渲染器：
    /// 1. 严格遵循 2:1 等距投影（Iso(u, v) = ((u - v) * IsoS, (u + v) * IsoS * 0.5f)，斜率 ±26.565°），
    ///    使所有道路、斑马线、路沿石、混凝土街区、建筑与四向战车 100% 共视角严丝合缝。
    /// 2. 所有地面搜刮圈、扇形实时进度条、3段锁刻度、撤离光柱、磁暴电网、雷电弧与冲击波均采用纯 GPU 矢量网格 / LineRenderer 绘制，
    ///    在任意缩放分辨率下彻底消除低清贴图锯齿与像素块。
    /// </summary>
    public static class ForestCityVectorVfx
    {
        public const float IsoS = 1.0f;
        public const float IsoYRatio = 0.5f;

        static Material _solidVertMat;
        static Material _addVertMat;
        static Material _roadPaintMat;
        static Material _curbTrimMat;
        static Material _vignetteMat;
        static Shader _spritesDefault;

        public static Vector2 Iso(float u, float v)
        {
            return new Vector2((u - v) * IsoS, (u + v) * IsoS * IsoYRatio);
        }

        public static Vector2 WorldToIso(Vector2 w)
        {
            // w.x = (u - v) * IsoS, w.y = (u + v) * IsoS * 0.5
            float a = w.x / IsoS;
            float b = w.y / (IsoS * IsoYRatio);
            return new Vector2((a + b) * 0.5f, (b - a) * 0.5f);
        }

        static Shader GetSpriteShader()
        {
            if (_spritesDefault == null)
                _spritesDefault = Shader.Find("Sprites/Default");
            return _spritesDefault;
        }

        public static Material GetSolidMaterial()
        {
            if (_solidVertMat == null)
            {
                _solidVertMat = new Material(GetSpriteShader());
                _solidVertMat.name = "CityVectorSolidMat";
            }
            return _solidVertMat;
        }

        public static Material GetAdditiveMaterial()
        {
            if (_addVertMat == null)
            {
                Shader sh = Shader.Find("Legacy Shaders/Particles/Additive")
                         ?? Shader.Find("Mobile/Particles/Additive")
                         ?? GetSpriteShader();
                _addVertMat = new Material(sh);
                _addVertMat.name = "CityVectorAddMat";
            }
            return _addVertMat;
        }

        public static Material CreateTexturedMaterial(Texture2D tex, Color tint)
        {
            var mat = new Material(GetSpriteShader());
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                mat.mainTexture = tex;
            }
            mat.color = tint;
            return mat;
        }

        public static Material GetRoadPaintMaterial()
        {
            if (_roadPaintMat == null)
            {
                Texture2D tex = ForestArt.Tex("city_road_paint_strip");
                _roadPaintMat = new Material(GetSpriteShader()) { name = "CityComicRoadPaintMat" };
                if (tex != null)
                {
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    _roadPaintMat.mainTexture = tex;
                }
            }
            return _roadPaintMat;
        }

        public static Material GetCurbTrimMaterial()
        {
            if (_curbTrimMat == null)
            {
                Texture2D tex = ForestArt.Tex("city_curb_trim");
                _curbTrimMat = new Material(GetSpriteShader()) { name = "CityComicCurbTrimMat" };
                if (tex != null)
                {
                    tex.wrapMode = TextureWrapMode.Repeat;
                    tex.filterMode = FilterMode.Bilinear;
                    _curbTrimMat.mainTexture = tex;
                }
            }
            return _curbTrimMat;
        }

        /// <summary>构建跟随镜头的电影感柔光暗角与左上暖阳/右下冷影全局色调统合层（消除拼贴干涩感！）。</summary>
        public static MeshRenderer BuildCameraAtmosphereOverlay(Transform camTransform, int zoneIdx)
        {
            if (_vignetteMat == null)
            {
                const int s = 128;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    name = "CityAtmosphereVignetteTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontUnloadUnusedAsset,
                };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float nx = (x + 0.5f) / s * 2f - 1f;
                        float ny = (y + 0.5f) / s * 2f - 1f;
                        float dist = Mathf.Sqrt(nx * nx * 0.92f + ny * ny * 1.08f);
                        float vig = Mathf.SmoothStep(0.84f, 1.44f, dist);
                        // 晴朗日间极克制清凉边缘呼吸层（<= 9% 透明度，绝不压黑路面、战车与僵尸！）
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(vig * 0.09f) * 255f);
                        px[y * s + x] = new Color32(34, 54, 72, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _vignetteMat = new Material(GetSpriteShader()) { name = "CityAtmosphereVignetteMat", mainTexture = tex };
            }

            var go = new GameObject("CityAtmosphereVignette");
            go.transform.SetParent(camTransform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 10f);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _vignetteMat;
            mr.sortingOrder = 14800;

            Color tint = zoneIdx == 3 ? new Color(0.85f, 1f, 0.90f, 0.92f) : new Color(1f, 0.98f, 1f, 0.88f);
            var mesh = new Mesh { name = "AtmosphereQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-9.5f, -14.5f, 0f),
                new Vector3(-9.5f,  14.5f, 0f),
                new Vector3( 9.5f,  14.5f, 0f),
                new Vector3( 9.5f, -14.5f, 0f),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors = new[] { tint, tint, tint, tint };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            return mr;
        }

        // =====================================================================
        // 1. 2:1 等距街区道路、抬高混凝土人行道与清晰矢量标线构建器
        // =====================================================================
        public static MeshRenderer BuildIsoQuadMesh(
            Transform parent, string name,
            float u0, float u1, float v0, float v1,
            float yOffset, float uvScale,
            Material mat, Color vertColor, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortingOrder;

            Vector2 p00 = Iso(u0, v0) + new Vector2(0f, yOffset);
            Vector2 p10 = Iso(u1, v0) + new Vector2(0f, yOffset);
            Vector2 p11 = Iso(u1, v1) + new Vector2(0f, yOffset);
            Vector2 p01 = Iso(u0, v1) + new Vector2(0f, yOffset);

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = new[]
            {
                new Vector3(p00.x, p00.y, 0f),
                new Vector3(p10.x, p10.y, 0f),
                new Vector3(p11.x, p11.y, 0f),
                new Vector3(p01.x, p01.y, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(u0 * uvScale, v0 * uvScale),
                new Vector2(u1 * uvScale, v0 * uvScale),
                new Vector2(u1 * uvScale, v1 * uvScale),
                new Vector2(u0 * uvScale, v1 * uvScale),
            };
            mesh.colors = new[] { vertColor, vertColor, vertColor, vertColor };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            return mr;
        }

        /// <summary>构建带落地阴影 + 3D 厚度立面路沿石 + 2:1 混凝土铺砖顶面的抬高街区广场。</summary>
        public static void BuildRaisedIsoSidewalkBlock(
            Transform parent, string name,
            float u0, float u1, float v0, float v1,
            Material concreteMat, Color topTint, int baseOrder = -9940)
        {
            var blockRoot = new GameObject(name).transform;
            blockRoot.SetParent(parent, false);

            const float curbH = 0.16f;

            // 1. 晴朗日间左上阳光向右下投射的清透冷蓝紫赛璐璐路沿阴影（同主营地冷影配方，干净通透不发黑！）
            BuildIsoQuadMesh(blockRoot, "DropShadow", u0 - 0.24f, u1 + 0.44f, v0 - 0.52f, v1 + 0.14f,
                -0.02f, 1f, GetSolidMaterial(), new Color(0.14f, 0.22f, 0.34f, 0.36f), baseOrder - 30);

            // 2. 西南侧 & 东南侧 晴日浅灰破损路沿立面（GetCurbTrimMaterial 平铺）
            BuildCurbSkirt(blockRoot, "CurbSkirt", u0, u1, v0, v1, curbH, baseOrder - 15);

            // 3. 抬高晴日破损混凝土铺砖顶面（贴图按 (u, v) 直接平铺，砖缝 100% 沿 2:1 角度对齐！）
            BuildIsoQuadMesh(blockRoot, "ConcreteTop", u0, u1, v0, v1,
                curbH, 0.42f, concreteMat, topTint, baseOrder);

            // 4. 顶面边缘手绘漫画墨线与晴日浅亮受光内沿
            BuildIsoOutlineLoop(blockRoot, "TopOutline", u0, u1, v0, v1, curbH, 0.048f,
                new Color32(36, 42, 50, 232), baseOrder + 5);
            BuildIsoOutlineLoop(blockRoot, "InnerRimHighlight", u0 + 0.12f, u1 - 0.12f, v0 + 0.12f, v1 - 0.12f, curbH, 0.024f,
                new Color(0.96f, 0.98f, 1.00f, 0.34f), baseOrder + 4);
        }

        static void BuildCurbSkirt(Transform parent, string name, float u0, float u1, float v0, float v1, float h, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetCurbTrimMaterial();
            mr.sortingOrder = sortingOrder;

            // 2:1 视角下靠近镜头可见的两条外侧立面是：SW 边 (v = v0, u 从 u0->u1) 与 SE 边 (u = u0, v 从 v0->v1)
            Vector2 p00 = Iso(u0, v0);
            Vector2 p10 = Iso(u1, v0);
            Vector2 p01 = Iso(u0, v1);

            Color cSw = new Color32(186, 192, 200, 255); // 晴日浅灰水泥立面受光侧
            Color cSe = new Color32(142, 152, 166, 255); // 晴日清冷背阴立面赛璐璐分层

            float tileU = Mathf.Max(1f, (u1 - u0) * 0.45f);
            float tileV = Mathf.Max(1f, (v1 - v0) * 0.45f);

            var verts = new Vector3[]
            {
                // Face 1: p00 -> p10 (v = v0)
                new Vector3(p00.x, p00.y, 0f),
                new Vector3(p10.x, p10.y, 0f),
                new Vector3(p10.x, p10.y + h, 0f),
                new Vector3(p00.x, p00.y + h, 0f),
                // Face 2: p01 -> p00 (u = u0)
                new Vector3(p01.x, p01.y, 0f),
                new Vector3(p00.x, p00.y, 0f),
                new Vector3(p00.x, p00.y + h, 0f),
                new Vector3(p01.x, p01.y + h, 0f),
            };
            var uvs = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(tileU, 0f), new Vector2(tileU, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(tileV, 0f), new Vector2(tileV, 1f), new Vector2(0f, 1f),
            };
            var cols = new Color[] { cSw, cSw, cSw, cSw, cSe, cSe, cSe, cSe };
            var tris = new int[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
        }

        public static void BuildIsoOutlineLoop(
            Transform parent, string name,
            float u0, float u1, float v0, float v1,
            float yOff, float thickness, Color col, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.sharedMaterial = GetSolidMaterial();
            lr.sortingOrder = sortingOrder;
            lr.startWidth = thickness;
            lr.endWidth = thickness;
            lr.startColor = col;
            lr.endColor = col;
            lr.numCornerVertices = 2;
            Vector2 p00 = Iso(u0, v0) + new Vector2(0f, yOff);
            Vector2 p10 = Iso(u1, v0) + new Vector2(0f, yOff);
            Vector2 p11 = Iso(u1, v1) + new Vector2(0f, yOff);
            Vector2 p01 = Iso(u0, v1) + new Vector2(0f, yOff);
            lr.positionCount = 4;
            lr.SetPositions(new[]
            {
                new Vector3(p00.x, p00.y, 0f),
                new Vector3(p10.x, p10.y, 0f),
                new Vector3(p11.x, p11.y, 0f),
                new Vector3(p01.x, p01.y, 0f),
            });
        }

        /// <summary>批量合批绘制所有 2:1 道路双黄虚线、白实线、路口斑马线、停车装卸黄斑与方向箭头（1个 DrawCall）。</summary>
        public sealed class RoadMarkingBatchBuilder
        {
            readonly List<Vector3> _verts = new List<Vector3>(1024);
            readonly List<Vector2> _uvs = new List<Vector2>(1024);
            readonly List<Color> _cols = new List<Color>(1024);
            readonly List<int> _tris = new List<int>(1536);

            public void AddIsoRect(float u0, float u1, float v0, float v1, Color col, float yOff = 0f)
            {
                int b = _verts.Count;
                Vector2 p00 = Iso(u0, v0) + new Vector2(0f, yOff);
                Vector2 p10 = Iso(u1, v0) + new Vector2(0f, yOff);
                Vector2 p11 = Iso(u1, v1) + new Vector2(0f, yOff);
                Vector2 p01 = Iso(u0, v1) + new Vector2(0f, yOff);
                _verts.Add(new Vector3(p00.x, p00.y, 0f));
                _verts.Add(new Vector3(p10.x, p10.y, 0f));
                _verts.Add(new Vector3(p11.x, p11.y, 0f));
                _verts.Add(new Vector3(p01.x, p01.y, 0f));

                // 自动将手绘斑驳油漆贴图长轴对齐标线长边，彻底消除 CAD 刀切几何感！
                bool alongU = Mathf.Abs(u1 - u0) >= Mathf.Abs(v1 - v0);
                if (alongU)
                {
                    _uvs.Add(new Vector2(0f, 0f));
                    _uvs.Add(new Vector2(1f, 0f));
                    _uvs.Add(new Vector2(1f, 1f));
                    _uvs.Add(new Vector2(0f, 1f));
                }
                else
                {
                    _uvs.Add(new Vector2(0f, 0f));
                    _uvs.Add(new Vector2(0f, 1f));
                    _uvs.Add(new Vector2(1f, 1f));
                    _uvs.Add(new Vector2(1f, 0f));
                }

                _cols.Add(col); _cols.Add(col); _cols.Add(col); _cols.Add(col);
                _tris.Add(b); _tris.Add(b + 2); _tris.Add(b + 1);
                _tris.Add(b); _tris.Add(b + 3); _tris.Add(b + 2);
            }

            public void AddDashedCenterlineAlongU(float uStart, float uEnd, float vCenter, Color yellow)
            {
                float u = uStart;
                while (u < uEnd - 0.3f)
                {
                    float segEnd = Mathf.Min(uEnd, u + 1.05f);
                    AddIsoRect(u, segEnd, vCenter - 0.14f, vCenter - 0.04f, yellow);
                    AddIsoRect(u, segEnd, vCenter + 0.04f, vCenter + 0.14f, yellow);
                    u += 1.95f;
                }
            }

            public void AddDashedCenterlineAlongV(float vStart, float vEnd, float uCenter, Color yellow)
            {
                float v = vStart;
                while (v < vEnd - 0.3f)
                {
                    float segEnd = Mathf.Min(vEnd, v + 1.05f);
                    AddIsoRect(uCenter - 0.14f, uCenter - 0.04f, v, segEnd, yellow);
                    AddIsoRect(uCenter + 0.04f, uCenter + 0.14f, v, segEnd, yellow);
                    v += 1.95f;
                }
            }

            public void AddZebraAcrossU(float uCenter, float vMin, float vMax, Color white)
            {
                // Stop bar + crisp zebra stripes crossing V-axis
                float v = vMin + 0.32f;
                while (v < vMax - 0.45f)
                {
                    AddIsoRect(uCenter - 0.68f, uCenter + 0.68f, v, v + 0.38f, white);
                    v += 0.72f;
                }
            }

            public void AddZebraAcrossV(float vCenter, float uMin, float uMax, Color white)
            {
                float u = uMin + 0.32f;
                while (u < uMax - 0.45f)
                {
                    AddIsoRect(u, u + 0.38f, vCenter - 0.68f, vCenter + 0.68f, white);
                    u += 0.72f;
                }
            }

            public void AddLoadingBayStripes(float uCenter, float vCenter, float halfU, float halfV, Color frameCol, Color fillCol)
            {
                // 做旧喷漆虚线停车位（不铺大面积半透明色块，仅画贴地断续喷漆线 + 内角斜杠，自然融入柏油路面！）
                if (fillCol.a > 0.005f)
                    AddIsoRect(uCenter - halfU, uCenter + halfU, vCenter - halfV, vCenter + halfV, fillCol);

                float t = 0.085f;
                // U 方向上下两条断续喷漆边线
                float u = uCenter - halfU;
                while (u < uCenter + halfU - 0.05f)
                {
                    float uNext = Mathf.Min(uCenter + halfU, u + 0.58f);
                    AddIsoRect(u, uNext, vCenter - halfV, vCenter - halfV + t, frameCol);
                    AddIsoRect(u, uNext, vCenter + halfV - t, vCenter + halfV, frameCol);
                    u += 0.86f;
                }
                // V 方向左右两条断续喷漆边线
                float v = vCenter - halfV;
                while (v < vCenter + halfV - 0.05f)
                {
                    float vNext = Mathf.Min(vCenter + halfV, v + 0.52f);
                    AddIsoRect(uCenter - halfU, uCenter - halfU + t, v, vNext, frameCol);
                    AddIsoRect(uCenter + halfU - t, uCenter + halfU, v, vNext, frameCol);
                    v += 0.78f;
                }
                // 车位中心低调做旧双横杠标尺
                Color innerTick = new Color(frameCol.r, frameCol.g, frameCol.b, frameCol.a * 0.45f);
                AddIsoRect(uCenter - 0.35f, uCenter + 0.35f, vCenter - 0.04f, vCenter + 0.04f, innerTick);
            }

            public MeshRenderer Build(Transform parent, string name, int sortingOrder)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = GetRoadPaintMaterial();
                mr.sortingOrder = sortingOrder;

                var mesh = new Mesh { name = name + "_Mesh" };
                mesh.SetVertices(_verts);
                mesh.SetUVs(0, _uvs);
                mesh.SetColors(_cols);
                mesh.SetTriangles(_tris, 0);
                mesh.RecalculateBounds();
                mf.sharedMesh = mesh;
                return mr;
            }
        }

        // =====================================================================
        // 2. 高精度 GPU 矢量光圈（零像素块！支持 2:1 椭圆投影 + 实时 0°->360° 进度弧）
        // =====================================================================
        public sealed class IsoVectorRing
        {
            public readonly Transform Root;
            readonly Mesh _fillMesh;
            readonly Mesh _ringMesh;
            readonly Mesh _progMesh;
            readonly MeshRenderer _fillMr;
            readonly MeshRenderer _ringMr;
            readonly MeshRenderer _progMr;
            readonly MeshRenderer _ticksMr;

            readonly int _segs;
            float _radius;
            float _yRatio;
            float _ringWidth;
            Color _baseColor;
            float _lastProg = -1f;

            public IsoVectorRing(Transform parent, string name, float radius, float yRatio, float ringWidth, Color baseColor, int sortingOrder, int stageTicks = 0, bool additive = false, int segs = 72)
            {
                _segs = Mathf.Clamp(segs, 24, 96);
                _radius = radius;
                _yRatio = yRatio;
                _ringWidth = ringWidth;
                _baseColor = baseColor;

                var rootGo = new GameObject(name);
                rootGo.transform.SetParent(parent, false);
                Root = rootGo.transform;

                Material mat = additive ? GetAdditiveMaterial() : GetSolidMaterial();

                // Layer A: 柔光内圈（边缘微亮、中心通透，不遮挡地面细节）
                var fillGo = new GameObject("SoftFill");
                fillGo.transform.SetParent(Root, false);
                _fillMesh = BuildRadialDiscMesh(_segs, radius - ringWidth * 0.5f, yRatio,
                    new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * 0.08f),
                    new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * 0.24f));
                fillGo.AddComponent<MeshFilter>().sharedMesh = _fillMesh;
                _fillMr = fillGo.AddComponent<MeshRenderer>();
                _fillMr.sharedMaterial = mat;
                _fillMr.sortingOrder = sortingOrder;

                // Layer B: 锐利外轮廓双层细光环（完全矢量抗锯齿平滑）
                var ringGo = new GameObject("OuterStroke");
                ringGo.transform.SetParent(Root, false);
                _ringMesh = BuildAnnulusMesh(_segs, radius - ringWidth, radius, yRatio,
                    new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * 0.85f),
                    new Color(Mathf.Min(1f, baseColor.r + 0.18f), Mathf.Min(1f, baseColor.g + 0.18f), Mathf.Min(1f, baseColor.b + 0.18f), baseColor.a));
                ringGo.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
                _ringMr = ringGo.AddComponent<MeshRenderer>();
                _ringMr.sharedMaterial = mat;
                _ringMr.sortingOrder = sortingOrder + 2;

                // Layer C: 实时扇形进度弧（据点搜刮 / 撤离读条专用！）
                var progGo = new GameObject("ProgressArc");
                progGo.transform.SetParent(Root, false);
                _progMesh = new Mesh { name = "ProgArcMesh" };
                _progMesh.MarkDynamic();
                progGo.AddComponent<MeshFilter>().sharedMesh = _progMesh;
                _progMr = progGo.AddComponent<MeshRenderer>();
                _progMr.sharedMaterial = GetSolidMaterial();
                _progMr.sortingOrder = sortingOrder + 4;

                // Layer D: 三段锁进度刻度桩（120° / 240° / 360° 白金刻度）
                if (stageTicks > 1)
                {
                    var tickGo = new GameObject("StageTicks");
                    tickGo.transform.SetParent(Root, false);
                    tickGo.AddComponent<MeshFilter>().sharedMesh = BuildStageTickMesh(stageTicks, radius, yRatio, ringWidth * 1.9f);
                    _ticksMr = tickGo.AddComponent<MeshRenderer>();
                    _ticksMr.sharedMaterial = GetSolidMaterial();
                    _ticksMr.sortingOrder = sortingOrder + 6;
                }
            }

            public void SetColor(Color col)
            {
                _baseColor = col;
                TintMesh(_fillMesh,
                    new Color(col.r, col.g, col.b, col.a * 0.08f),
                    new Color(col.r, col.g, col.b, col.a * 0.24f), isDisc: true);
                TintMesh(_ringMesh,
                    new Color(col.r, col.g, col.b, col.a * 0.85f),
                    new Color(Mathf.Min(1f, col.r + 0.18f), Mathf.Min(1f, col.g + 0.18f), Mathf.Min(1f, col.b + 0.18f), col.a), isDisc: false);
            }

            public void SetProgress(float progress01, Color arcColor, float locked01 = 0f)
            {
                float p = Mathf.Clamp01(progress01);
                if (Mathf.Abs(p - _lastProg) < 0.004f) return;
                _lastProg = p;

                if (p <= 0.005f)
                {
                    _progMesh.Clear();
                    return;
                }

                int steps = Mathf.Max(4, Mathf.CeilToInt(_segs * p));
                float rIn = _radius - _ringWidth * 2.15f;
                float rOut = _radius + _ringWidth * 0.55f;

                var verts = new Vector3[(steps + 1) * 2];
                var cols = new Color[(steps + 1) * 2];
                var tris = new int[steps * 6];

                Color bright = new Color(
                    Mathf.Min(1f, arcColor.r + 0.25f),
                    Mathf.Min(1f, arcColor.g + 0.25f),
                    Mathf.Min(1f, arcColor.b + 0.25f),
                    Mathf.Clamp01(arcColor.a));
                Color lockedCol = new Color(1f, 0.96f, 0.62f, 0.98f);

                for (int i = 0; i <= steps; i++)
                {
                    float frac = (float)i / steps;
                    float curP = frac * p;
                    // 从正上方 (90°) 顺时针扫过
                    float ang = Mathf.PI * 0.5f - curP * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    verts[i * 2] = new Vector3(ca * rIn, sa * rIn * _yRatio, 0f);
                    verts[i * 2 + 1] = new Vector3(ca * rOut, sa * rOut * _yRatio, 0f);
                    Color c = curP <= locked01 + 0.002f ? lockedCol : bright;
                    cols[i * 2] = new Color(c.r, c.g, c.b, c.a * 0.72f);
                    cols[i * 2 + 1] = c;
                }

                for (int i = 0; i < steps; i++)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 3;
                    tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
                }

                _progMesh.Clear();
                _progMesh.vertices = verts;
                _progMesh.colors = cols;
                _progMesh.triangles = tris;
                _progMesh.RecalculateBounds();
            }

            public void SetVisible(bool visible)
            {
                if (Root != null && Root.gameObject.activeSelf != visible)
                    Root.gameObject.SetActive(visible);
            }
        }

        public static Mesh BuildRadialDiscMesh(int segs, float radius, float yRatio, Color centerCol, Color edgeCol)
        {
            var verts = new Vector3[segs + 2];
            var cols = new Color[segs + 2];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            cols[0] = centerCol;
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * yRatio, 0f);
                cols[i + 1] = edgeCol;
            }
            for (int i = 0; i < segs; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 2;
                tris[i * 3 + 2] = i + 1;
            }
            var m = new Mesh { name = "IsoDiscMesh" };
            m.vertices = verts;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        public static Mesh BuildAnnulusMesh(int segs, float rIn, float rOut, float yRatio, Color innerCol, Color outerCol)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var cols = new Color[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * rIn, sa * rIn * yRatio, 0f);
                verts[i * 2 + 1] = new Vector3(ca * rOut, sa * rOut * yRatio, 0f);
                cols[i * 2] = innerCol;
                cols[i * 2 + 1] = outerCol;
            }
            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 3;
                tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 1;
            }
            var m = new Mesh { name = "IsoAnnulusMesh" };
            m.vertices = verts;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildStageTickMesh(int stages, float radius, float yRatio, float tickLen)
        {
            var verts = new List<Vector3>(stages * 4);
            var cols = new List<Color>(stages * 4);
            var tris = new List<int>(stages * 6);
            Color c = new Color(1f, 0.98f, 0.85f, 0.95f);

            for (int s = 0; s < stages; s++)
            {
                float ang = Mathf.PI * 0.5f - (s / (float)stages) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * yRatio);
                Vector2 perp = new Vector2(-dir.y, dir.x).normalized * 0.045f;
                Vector2 pIn = new Vector2(Mathf.Cos(ang) * (radius - tickLen), Mathf.Sin(ang) * (radius - tickLen) * yRatio);
                Vector2 pOut = new Vector2(Mathf.Cos(ang) * (radius + tickLen * 0.45f), Mathf.Sin(ang) * (radius + tickLen * 0.45f) * yRatio);

                int b = verts.Count;
                verts.Add(pIn - perp);
                verts.Add(pIn + perp);
                verts.Add(pOut + perp);
                verts.Add(pOut - perp);
                cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }
            var m = new Mesh { name = "StageTicksMesh" };
            m.SetVertices(verts);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static void TintMesh(Mesh m, Color cA, Color cB, bool isDisc)
        {
            if (m == null) return;
            int n = m.vertexCount;
            if (n == 0) return;
            var cols = new Color[n];
            if (isDisc)
            {
                cols[0] = cA;
                for (int i = 1; i < n; i++) cols[i] = cB;
            }
            else
            {
                for (int i = 0; i < n; i++) cols[i] = (i % 2 == 0) ? cA : cB;
            }
            m.colors = cols;
        }

        // =====================================================================
        // 3. 车灯体积光锥、路灯暖黄地面光晕与撤离通天光柱
        // =====================================================================
        public static MeshRenderer BuildHeadlightCone(Transform parent, string name, float length, float spread, Color nearCol, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetAdditiveMaterial();
            mr.sortingOrder = sortingOrder;

            Color farCol = new Color(nearCol.r, nearCol.g, nearCol.b, 0f);
            Color edgeCol = new Color(nearCol.r, nearCol.g, nearCol.b, 0f);
            Color midCore = new Color(nearCol.r, nearCol.g, nearCol.b, nearCol.a * 0.55f);
            var mesh = new Mesh { name = name + "_Mesh" };
            // 软羽化 3 纵带车灯体积光束（消除硬边三角形塑料膜感！）
            mesh.vertices = new[]
            {
                new Vector3(0f, -0.18f, 0f),
                new Vector3(0f,  0.00f, 0f),
                new Vector3(0f,  0.18f, 0f),
                new Vector3(length * 0.55f, -spread * 0.62f, 0f),
                new Vector3(length * 0.55f,  0.00f,          0f),
                new Vector3(length * 0.55f,  spread * 0.62f, 0f),
                new Vector3(length, -spread, 0f),
                new Vector3(length,  0.00f,  0f),
                new Vector3(length,  spread, 0f),
            };
            mesh.colors = new[]
            {
                edgeCol, nearCol, edgeCol,
                edgeCol, midCore, edgeCol,
                farCol,  farCol,  farCol,
            };
            mesh.triangles = new[]
            {
                0, 1, 4, 0, 4, 3,
                1, 2, 5, 1, 5, 4,
                3, 4, 7, 3, 7, 6,
                4, 5, 8, 4, 8, 7,
            };
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            return mr;
        }

        /// <summary>构建挂载于主相机四周的氮气冲刺漫画放射速度线（极低开销单 Mesh，按速度/氮气动态淡入）。</summary>
        public static MeshRenderer BuildNitroSpeedLines(Transform camTransform)
        {
            var go = new GameObject("CityNitroSpeedLines");
            go.transform.SetParent(camTransform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 9.5f);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(GetAdditiveMaterial()) { name = "CityNitroSpeedLinesMat" };
            mr.sharedMaterial = mat;
            mr.sortingOrder = 14900;

            const int rays = 26;
            var verts = new List<Vector3>(rays * 3);
            var cols = new List<Color>(rays * 3);
            var tris = new List<int>(rays * 3);
            var rng = new System.Random(7731);

            for (int i = 0; i < rays; i++)
            {
                float ang = (i / (float)rays) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.14f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                // 适配 9:19.5 竖屏椭圆外环，只占边缘不挡中央视野
                float rx = 4.6f, ry = 8.4f;
                float innerMul = 0.72f + (float)rng.NextDouble() * 0.18f;
                float outerMul = 1.38f + (float)rng.NextDouble() * 0.18f;
                Vector2 pIn = new Vector2(dir.x * rx * innerMul, dir.y * ry * innerMul);
                Vector2 pOut = new Vector2(dir.x * rx * outerMul, dir.y * ry * outerMul);
                float halfW = 0.08f + (float)rng.NextDouble() * 0.10f;

                int b = verts.Count;
                verts.Add(new Vector3(pIn.x, pIn.y, 0f));
                verts.Add(new Vector3(pOut.x + perp.x * halfW, pOut.y + perp.y * halfW, 0f));
                verts.Add(new Vector3(pOut.x - perp.x * halfW, pOut.y - perp.y * halfW, 0f));
                Color tip = new Color(1f, 0.94f, 0.72f, 0f);
                Color outer = new Color(1f, 0.86f, 0.45f, 0.48f);
                cols.Add(tip); cols.Add(outer); cols.Add(outer);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }

            var mesh = new Mesh { name = "NitroSpeedLinesMesh" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            go.SetActive(false);
            return mr;
        }

        public static MeshRenderer BuildSoftGlowEllipse(Transform parent, string name, float radiusX, float radiusY, Color centerCol, int sortingOrder, bool additive = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = additive ? GetAdditiveMaterial() : GetSolidMaterial();
            mr.sortingOrder = sortingOrder;

            float yRatio = radiusX > 0.001f ? radiusY / radiusX : 0.5f;
            mf.sharedMesh = BuildRadialDiscMesh(36, radiusX, yRatio, centerCol, new Color(centerCol.r, centerCol.g, centerCol.b, 0f));
            return mr;
        }

        public static MeshRenderer BuildVerticalBeamColumn(Transform parent, string name, float halfW, float height, Color peakCol, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetAdditiveMaterial();
            mr.sortingOrder = sortingOrder;

            // 双向羽化通天光柱（底部 y=-0.35 柔化起光 -> y=0.55 峰值 -> 顶部 height 消散，左右边缘同步羽化零硬边！）
            float[] ys = { -0.35f, 0.55f, height * 0.45f, height };
            float[] yAlphas = { 0f, 1.0f, 0.48f, 0f };
            float[] ySpreads = { 0.88f, 1.0f, 1.12f, 1.28f };
            float[] xs = { -1.0f, -0.45f, 0.45f, 1.0f };
            float[] xAlphas = { 0f, 1.0f, 1.0f, 0f };

            var verts = new Vector3[ys.Length * xs.Length];
            var cols = new Color[verts.Length];
            for (int r = 0; r < ys.Length; r++)
            {
                for (int c = 0; c < xs.Length; c++)
                {
                    int idx = r * xs.Length + c;
                    verts[idx] = new Vector3(xs[c] * halfW * ySpreads[r], ys[r], 0f);
                    float a = peakCol.a * yAlphas[r] * xAlphas[c];
                    cols[idx] = new Color(peakCol.r, peakCol.g, peakCol.b, a);
                }
            }

            var tris = new List<int>((ys.Length - 1) * (xs.Length - 1) * 6);
            for (int r = 0; r < ys.Length - 1; r++)
            {
                for (int c = 0; c < xs.Length - 1; c++)
                {
                    int bl = r * xs.Length + c;
                    int br = bl + 1;
                    int tl = bl + xs.Length;
                    int tr = tl + 1;
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                }
            }

            var mesh = new Mesh { name = name + "_FeatheredBeam" };
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            return mr;
        }

        // =====================================================================
        // 4. 手绘美漫质感 2:1 地面交互组件：
        //    - IsoParkingBayWidget：手绘铆钉钢角 + 做旧青白/红金斜纹装卸区贴花 + 4 盏 2.5D 立体便携战术信标灯桩（真实按 Y 深度穿插！）+ 柔和内框充能扫光与发光进圈边线
        //    - IsoHighwayChevronStrip：高速公路地面 3 组递进闪烁绿色导流箭头 `>>>` + 闸口边线读条
        // =====================================================================
        public sealed class IsoParkingBayWidget
        {
            static Material _bayPadNormalMat;
            static Material _bayPadVaultMat;

            public readonly Transform Root;
            readonly bool _isExtractGate;
            readonly bool _isVault;
            readonly GameObject _padBaseGo;
            readonly MeshRenderer _padBaseMr;
            readonly GameObject _innerFillGo;
            readonly Mesh _innerFillMesh;
            readonly MeshRenderer _innerFillMr;
            readonly GameObject _bracketsGo;
            readonly GameObject _beaconsRootGo;
            readonly SpriteRenderer[] _pylonSrs = new SpriteRenderer[4];
            readonly MeshRenderer[] _pylonHaloMrs = new MeshRenderer[4];
            readonly Transform[] _pylonHaloTrs = new Transform[4];
            readonly LineRenderer _progLr;
            readonly LineRenderer _outlineShadowLr;
            readonly Vector3[] _corners = new Vector3[5]; // 闭合矩形 4 顶点 (局部世界偏移): N -> E -> S -> W -> N
            readonly float[] _edgeLens = new float[4];
            readonly float _totalPerim;
            readonly float _uCenter, _vCenter, _halfU, _halfV;
            readonly Vector2 _centerW;
            readonly Color _accentCol;
            readonly Vector3[] _fillVerts = new Vector3[4];
            readonly Color[] _fillCols = new Color[4];
            float _lastProg = -1f;
            bool _lastActive;

            static Material GetBayPadMaterial(bool isVault)
            {
                if (isVault)
                {
                    if (_bayPadVaultMat != null && _bayPadVaultMat.mainTexture != null) return _bayPadVaultMat;
                    Sprite sp = ForestArt.Get("city_scavenge_bay_vault", null);
                    if (sp != null && sp.texture != null)
                    {
                        _bayPadVaultMat = new Material(GetSpriteShader()) { name = "CityScavengeBayVaultMat", mainTexture = sp.texture };
                        return _bayPadVaultMat;
                    }
                }
                else
                {
                    if (_bayPadNormalMat != null && _bayPadNormalMat.mainTexture != null) return _bayPadNormalMat;
                    Sprite sp = ForestArt.Get("city_scavenge_bay_normal", null);
                    if (sp != null && sp.texture != null)
                    {
                        _bayPadNormalMat = new Material(GetSpriteShader()) { name = "CityScavengeBayNormalMat", mainTexture = sp.texture };
                        return _bayPadNormalMat;
                    }
                }
                return GetSolidMaterial();
            }

            public IsoParkingBayWidget(Transform parent, string name, float uCenter, float vCenter, float halfU, float halfV, Color bracketCol, int stages, int sortingOrder, bool isExtractGate = false)
            {
                _isExtractGate = isExtractGate;
                _isVault = !isExtractGate && (bracketCol.r > 0.85f && bracketCol.g < 0.45f);
                _uCenter = uCenter;
                _vCenter = vCenter;
                _halfU = halfU;
                _halfV = halfV;
                _accentCol = bracketCol;
                _centerW = Iso(uCenter, vCenter);

                var rootGo = new GameObject(name);
                rootGo.transform.SetParent(parent, false);
                rootGo.transform.localPosition = _centerW;
                Root = rootGo.transform;

                // 顺时针四个等距车位角点（相对于 centerW）：北角 -> 东角 -> 南角 -> 西角
                Vector2 cN = Iso(uCenter + halfU, vCenter + halfV) - _centerW;
                Vector2 cE = Iso(uCenter + halfU, vCenter - halfV) - _centerW;
                Vector2 cS = Iso(uCenter - halfU, vCenter - halfV) - _centerW;
                Vector2 cW = Iso(uCenter - halfU, vCenter + halfV) - _centerW;
                _corners[0] = new Vector3(cN.x, cN.y, 0f);
                _corners[1] = new Vector3(cE.x, cE.y, 0f);
                _corners[2] = new Vector3(cS.x, cS.y, 0f);
                _corners[3] = new Vector3(cW.x, cW.y, 0f);
                _corners[4] = _corners[0];

                float sum = 0f;
                for (int i = 0; i < 4; i++)
                {
                    _edgeLens[i] = Vector3.Distance(_corners[i], _corners[i + 1]);
                    sum += _edgeLens[i];
                }
                _totalPerim = Mathf.Max(0.1f, sum);

                if (!isExtractGate)
                {
                    // 1. 细腻贴地软投影底（让钢板铆钉角自然压在沥青路面上，告别贴纸浮空感！）
                    var shGo = new GameObject("BayAmbientShadow");
                    shGo.transform.SetParent(Root, false);
                    var shMf = shGo.AddComponent<MeshFilter>();
                    var shMr = shGo.AddComponent<MeshRenderer>();
                    shMr.sharedMaterial = GetSolidMaterial();
                    shMr.sortingOrder = sortingOrder - 4;
                    shMf.sharedMesh = BuildSingleIsoQuadMesh(uCenter, vCenter, halfU + 0.08f, halfV + 0.08f, _centerW, new Color(0.02f, 0.04f, 0.07f, 0.34f), transposeUv: false);

                    // 2. 高精手绘美漫战术装卸区贴花（自动按长轴对齐 UV，2:1 等距零拉伸！）
                    Material padMat = GetBayPadMaterial(_isVault);
                    bool transposeUv = !_isVault && (halfV > halfU);
                    _padBaseGo = new GameObject("HandPaintedBayPad");
                    _padBaseGo.transform.SetParent(Root, false);
                    var pMf = _padBaseGo.AddComponent<MeshFilter>();
                    _padBaseMr = _padBaseGo.AddComponent<MeshRenderer>();
                    _padBaseMr.sharedMaterial = new Material(padMat);
                    _padBaseMr.sortingOrder = sortingOrder - 2;
                    pMf.sharedMesh = BuildSingleIsoQuadMesh(uCenter, vCenter, halfU, halfV, _centerW, Color.white, transposeUv);

                    // 3. 框内柔和充能扫光层（严格收在手绘斜纹框内侧，不压盖精致钢角与边框！）
                    _innerFillGo = new GameObject("InnerChargeFill");
                    _innerFillGo.transform.SetParent(Root, false);
                    var fMf = _innerFillGo.AddComponent<MeshFilter>();
                    _innerFillMr = _innerFillGo.AddComponent<MeshRenderer>();
                    _innerFillMr.sharedMaterial = GetAdditiveMaterial();
                    _innerFillMr.sortingOrder = sortingOrder - 1;
                    _innerFillMesh = new Mesh { name = "BayInnerChargeFill" };
                    _innerFillMesh.vertices = _fillVerts;
                    _innerFillMesh.colors = _fillCols;
                    _innerFillMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                    fMf.sharedMesh = _innerFillMesh;
                    _innerFillGo.SetActive(false);

                    // 4. 四角手绘立体便携战术信标灯桩（真实 2.5D 按 Y 排序穿插战车 + 柔和灯芯呼吸光晕！）
                    Sprite pylonSp = ForestArt.Get("city_scavenge_pylon", null);
                    if (pylonSp != null)
                    {
                        _beaconsRootGo = new GameObject("CornerPylonLanterns");
                        _beaconsRootGo.transform.SetParent(Root, false);
                        Color haloBase = _isVault
                            ? new Color(1f, 0.36f, 0.24f, 0.52f)
                            : new Color(0.24f, 0.96f, 0.80f, 0.48f);

                        for (int i = 0; i < 4; i++)
                        {
                            // 灯桩精准落在外角钢板铆钉位上，自然呼应手绘钢角
                            Vector3 localCorner = _corners[i] * 0.96f;
                            Vector2 worldCorner = _centerW + (Vector2)localCorner;
                            int pylonSort = Mathf.RoundToInt(-worldCorner.y * 100f);

                            var postGo = new GameObject("Pylon_" + i);
                            postGo.transform.SetParent(_beaconsRootGo.transform, false);
                            postGo.transform.localPosition = localCorner;

                            // 接地软影
                            var baseSh = BuildSoftGlowEllipse(postGo.transform, "PylonShadow", 0.26f, 0.13f, new Color(0.02f, 0.03f, 0.06f, 0.58f), sortingOrder + 1, additive: false);
                            baseSh.transform.localPosition = new Vector3(0.04f, -0.04f, 0f);

                            // 手绘漫画灯桩本体
                            var sprGo = new GameObject("Body");
                            sprGo.transform.SetParent(postGo.transform, false);
                            sprGo.transform.localPosition = new Vector3(0f, 0.20f, 0f);
                            sprGo.transform.localScale = new Vector3(0.32f, 0.32f, 1f);
                            var sr = sprGo.AddComponent<SpriteRenderer>();
                            sr.sprite = pylonSp;
                            sr.color = _isVault ? new Color(1f, 0.82f, 0.78f, 1f) : Color.white;
                            sr.sortingOrder = pylonSort;
                            _pylonSrs[i] = sr;

                            // 玻璃灯罩柔光呼吸光晕（替代尖锐生硬的几何三角光柱！）
                            var haloMr = BuildSoftGlowEllipse(postGo.transform, "LampHalo", 0.42f, 0.36f, haloBase, pylonSort + 2, additive: true);
                            haloMr.transform.localPosition = new Vector3(0f, 0.24f, 0f);
                            _pylonHaloMrs[i] = haloMr;
                            _pylonHaloTrs[i] = haloMr.transform;
                        }
                    }
                }
                else
                {
                    // 撤离高速闸口沿用简洁绿色四角提示框
                    _bracketsGo = new GameObject("CornerBrackets");
                    _bracketsGo.transform.SetParent(Root, false);
                    var bMf = _bracketsGo.AddComponent<MeshFilter>();
                    var bMr = _bracketsGo.AddComponent<MeshRenderer>();
                    bMr.sharedMaterial = GetSolidMaterial();
                    bMr.sortingOrder = sortingOrder + 2;
                    bMf.sharedMesh = BuildExtractGateBracketsMesh(_corners, halfU, halfV, bracketCol);
                    _bracketsGo.SetActive(false);
                }

                // 5. 精致顺时针发光充能边线（仅进圈充能或回退时沿手绘钢框流光走线，不抢手绘边框风头！）
                var shGoLr = new GameObject("ProgOutline");
                shGoLr.transform.SetParent(Root, false);
                _outlineShadowLr = shGoLr.AddComponent<LineRenderer>();
                ConfigureStripLr(_outlineShadowLr, isExtractGate ? 0.14f : 0.115f, new Color(0.04f, 0.06f, 0.10f, 0.88f), sortingOrder + 3, additive: false);
                _outlineShadowLr.positionCount = 0;

                var prGoLr = new GameObject("ProgFillStrip");
                prGoLr.transform.SetParent(Root, false);
                _progLr = prGoLr.AddComponent<LineRenderer>();
                ConfigureStripLr(_progLr, isExtractGate ? 0.085f : 0.072f, bracketCol, sortingOrder + 4, additive: !isExtractGate);
                _progLr.positionCount = 0;
            }

            static void ConfigureStripLr(LineRenderer lr, float width, Color col, int sort, bool additive)
            {
                lr.useWorldSpace = false;
                lr.loop = false;
                lr.sharedMaterial = additive ? GetAdditiveMaterial() : GetSolidMaterial();
                lr.sortingOrder = sort;
                lr.startWidth = width;
                lr.endWidth = width;
                lr.startColor = col;
                lr.endColor = col;
                lr.numCornerVertices = 3;
                lr.numCapVertices = 3;
            }

            static Mesh BuildSingleIsoQuadMesh(float uC, float vC, float halfU, float halfV, Vector2 centerW, Color col, bool transposeUv)
            {
                Vector2 p00 = Iso(uC - halfU, vC - halfV) - centerW;
                Vector2 p10 = Iso(uC + halfU, vC - halfV) - centerW;
                Vector2 p11 = Iso(uC + halfU, vC + halfV) - centerW;
                Vector2 p01 = Iso(uC - halfU, vC + halfV) - centerW;

                var m = new Mesh { name = "IsoTexturedBayQuad" };
                m.vertices = new Vector3[] { p00, p10, p11, p01 };
                m.uv = transposeUv
                    ? new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) }
                    : new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                m.colors = new[] { col, col, col, col };
                m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateBounds();
                return m;
            }

            static Mesh BuildExtractGateBracketsMesh(Vector3[] c, float halfU, float halfV, Color col)
            {
                var verts = new List<Vector3>(96);
                var cols = new List<Color>(96);
                var tris = new List<int>(144);
                Color darkInk = new Color(0.05f, 0.06f, 0.10f, 0.96f);

                float armFracU = Mathf.Clamp(0.42f / Mathf.Max(0.5f, halfU * 2f), 0.14f, 0.28f);
                float armFracV = Mathf.Clamp(0.42f / Mathf.Max(0.5f, halfV * 2f), 0.14f, 0.28f);

                for (int i = 0; i < 4; i++)
                {
                    Vector3 cur = c[i];
                    Vector3 prev = c[(i + 3) % 4];
                    Vector3 next = c[(i + 1) % 4];
                    float fPrev = (i % 2 == 0) ? armFracV : armFracU;
                    float fNext = (i % 2 == 0) ? armFracU : armFracV;
                    Vector3 pA = Vector3.Lerp(cur, prev, fPrev);
                    Vector3 pB = Vector3.Lerp(cur, next, fNext);

                    AddThickSegment(verts, cols, tris, pA, cur, 0.14f, darkInk);
                    AddThickSegment(verts, cols, tris, cur, pB, 0.14f, darkInk);
                    AddThickSegment(verts, cols, tris, pA, cur, 0.08f, col);
                    AddThickSegment(verts, cols, tris, cur, pB, 0.08f, col);
                }

                var m = new Mesh { name = "ExtractGateBrackets" };
                m.SetVertices(verts);
                m.SetColors(cols);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }

            static void AddThickSegment(List<Vector3> verts, List<Color> cols, List<int> tris, Vector3 a, Vector3 b, float width, Color col)
            {
                Vector3 dir = (b - a);
                if (dir.sqrMagnitude < 0.00001f) return;
                Vector3 n = new Vector3(-dir.y, dir.x, 0f).normalized * (width * 0.5f);
                int idx = verts.Count;
                verts.Add(a - n);
                verts.Add(a + n);
                verts.Add(b + n);
                verts.Add(b - n);
                cols.Add(col); cols.Add(col); cols.Add(col); cols.Add(col);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            }

            public void SyncState(bool activeInside, float progress01, bool completed, Color stripCol)
            {
                if (completed)
                {
                    if (Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
                    return;
                }
                if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);

                float p = Mathf.Clamp01(progress01);

                if (_isExtractGate)
                {
                    bool showB = activeInside || p > 0.01f;
                    if (_bracketsGo != null && _bracketsGo.activeSelf != showB) _bracketsGo.SetActive(showB);
                }
                else
                {
                    // 1. 手绘装卸垫柔和呼吸明暗（待机自然融入路面，进圈搜刮整体微亮提神！）
                    if (_padBaseMr != null && _padBaseMr.sharedMaterial != null)
                    {
                        float breath = activeInside
                            ? (0.98f + Mathf.Sin(Time.time * 9f) * 0.04f)
                            : (0.90f + Mathf.Sin(Time.time * 2.8f) * 0.04f);
                        _padBaseMr.sharedMaterial.color = new Color(breath, breath, breath, 0.96f);
                    }

                    // 2. 四角立体信标灯桩玻璃光晕呼吸：待机柔和青绿/红金 -> 搜刮中暖金脉冲 -> 中途离开回退警示红！
                    if (_beaconsRootGo != null)
                    {
                        bool draining = !activeInside && p > 0.01f;
                        float haloScale = activeInside
                            ? (1.28f + p * 0.36f + Mathf.Sin(Time.time * 12f) * 0.10f)
                            : (draining ? (1.15f + Mathf.Sin(Time.time * 16f) * 0.14f) : (0.92f + Mathf.Sin(Time.time * 3.2f) * 0.10f));
                        Color haloCol = draining
                            ? new Color(1f, 0.24f, 0.18f, 0.78f)
                            : (activeInside
                                ? Color.Lerp(stripCol, new Color(1f, 0.96f, 0.78f, 1f), 0.35f) * new Color(1f, 1f, 1f, 0.82f)
                                : (_isVault ? new Color(1f, 0.36f, 0.24f, 0.50f) : new Color(0.24f, 0.96f, 0.80f, 0.46f)));
                        for (int i = 0; i < 4; i++)
                        {
                            if (_pylonHaloTrs[i] != null)
                                _pylonHaloTrs[i].localScale = new Vector3(haloScale, haloScale, 1f);
                            if (_pylonHaloMrs[i] != null && _pylonHaloMrs[i].sharedMaterial != null)
                                _pylonHaloMrs[i].sharedMaterial.color = haloCol;
                        }
                    }

                    // 3. 框内细腻柔和扫光充能填充（严格收在手绘斜纹框内侧！）
                    if (_innerFillGo != null)
                    {
                        bool showFill = p > 0.008f;
                        if (_innerFillGo.activeSelf != showFill) _innerFillGo.SetActive(showFill);
                        if (showFill && (Mathf.Abs(p - _lastProg) >= 0.004f || activeInside != _lastActive))
                        {
                            bool longU = _halfU >= _halfV;
                            float innerU = _halfU * 0.80f;
                            float innerV = _halfV * 0.76f;
                            float u0 = _uCenter - innerU;
                            float u1 = longU ? Mathf.Lerp(u0, _uCenter + innerU, p) : (_uCenter + innerU);
                            float v0 = _vCenter - innerV;
                            float v1 = longU ? (_vCenter + innerV) : Mathf.Lerp(v0, _vCenter + innerV, p);
                            _fillVerts[0] = Iso(u0, v0) - _centerW;
                            _fillVerts[1] = Iso(u1, v0) - _centerW;
                            _fillVerts[2] = Iso(u1, v1) - _centerW;
                            _fillVerts[3] = Iso(u0, v1) - _centerW;
                            Color cBack = new Color(stripCol.r, stripCol.g, stripCol.b, activeInside ? 0.14f : 0.12f);
                            Color cLead = new Color(Mathf.Lerp(stripCol.r, 1f, 0.42f), Mathf.Lerp(stripCol.g, 1f, 0.42f), Mathf.Lerp(stripCol.b, 1f, 0.35f), activeInside ? 0.38f : 0.24f);
                            _fillCols[0] = cBack;
                            _fillCols[1] = longU ? cLead : cBack;
                            _fillCols[2] = cLead;
                            _fillCols[3] = longU ? cBack : cLead;
                            _innerFillMesh.vertices = _fillVerts;
                            _innerFillMesh.colors = _fillCols;
                            _innerFillMesh.RecalculateBounds();
                        }
                    }
                }

                if (Mathf.Abs(p - _lastProg) < 0.004f && activeInside == _lastActive) return;
                _lastProg = p;
                _lastActive = activeInside;

                if (p <= 0.006f)
                {
                    _progLr.positionCount = 0;
                    _outlineShadowLr.positionCount = 0;
                    return;
                }

                float targetDist = p * _totalPerim;
                var pts = new List<Vector3>(6) { _corners[0] };
                float acc = 0f;
                for (int i = 0; i < 4; i++)
                {
                    float len = _edgeLens[i];
                    if (targetDist >= acc + len - 0.001f)
                    {
                        pts.Add(_corners[i + 1]);
                        acc += len;
                    }
                    else
                    {
                        float t = len > 0.001f ? Mathf.Clamp01((targetDist - acc) / len) : 0f;
                        if (t > 0.005f)
                            pts.Add(Vector3.Lerp(_corners[i], _corners[i + 1], t));
                        break;
                    }
                }

                var arr = pts.ToArray();
                _outlineShadowLr.positionCount = arr.Length;
                _outlineShadowLr.SetPositions(arr);

                Color brightStrip = Color.Lerp(stripCol, new Color(1f, 0.98f, 0.88f, 1f), 0.35f);
                _progLr.startColor = stripCol;
                _progLr.endColor = brightStrip;
                _progLr.positionCount = arr.Length;
                _progLr.SetPositions(arr);
            }
        }

        /// <summary>高速公路出口地面 3 组递进闪烁绿色导流箭头 `>>>` + 入圈矩形边线读条（彻底零大绿圈、零绿光柱！）。</summary>
        public sealed class IsoHighwayChevronStrip
        {
            public readonly Transform Root;
            readonly MeshRenderer[] _chevronMrs = new MeshRenderer[3];
            readonly IsoParkingBayWidget _gateBay;

            public IsoHighwayChevronStrip(Transform parent, string name, float uCenter, float vCenter, float dirU, int sortingOrder)
            {
                Vector2 centerW = Iso(uCenter, vCenter);
                var rootGo = new GameObject(name);
                rootGo.transform.SetParent(parent, false);
                rootGo.transform.localPosition = centerW;
                Root = rootGo.transform;

                // 3 枚沿主干大道指向高速闸口的等距地面喷漆导流箭头 `> > >`
                for (int i = 0; i < 3; i++)
                {
                    float uOff = (i - 1) * 1.15f * dirU;
                    var cGo = new GameObject("RoadChevron_" + i);
                    cGo.transform.SetParent(Root, false);
                    cGo.transform.localPosition = Iso(uCenter + uOff, vCenter) - centerW;
                    var mf = cGo.AddComponent<MeshFilter>();
                    var mr = cGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = new Material(GetSolidMaterial());
                    mr.sortingOrder = sortingOrder;
                    mf.sharedMesh = BuildIsoChevronMesh(dirU, 0.52f, 0.92f, 0.24f);
                    _chevronMrs[i] = mr;
                }

                // 进闸读条时才亮起的紧凑地面绿框走线
                _gateBay = new IsoParkingBayWidget(parent, name + "_Bay", uCenter, vCenter, 1.85f, 1.85f,
                    new Color(0.22f, 0.98f, 0.54f, 1f), 1, sortingOrder + 1, isExtractGate: true);
            }

            static Mesh BuildIsoChevronMesh(float dirU, float lenU, float halfSpanV, float thickU)
            {
                // 在 (u,v) 平面构造标准公路 `>` 折角箭头，再投影到 2:1 Iso
                Vector2 tipFront = Iso(dirU * lenU, 0f);
                Vector2 tipBack = Iso(dirU * (lenU - thickU), 0f);
                Vector2 wingLFront = Iso(-dirU * (lenU * 0.35f), halfSpanV);
                Vector2 wingLBack = Iso(-dirU * (lenU * 0.35f + thickU), halfSpanV);
                Vector2 wingRFront = Iso(-dirU * (lenU * 0.35f), -halfSpanV);
                Vector2 wingRBack = Iso(-dirU * (lenU * 0.35f + thickU), -halfSpanV);

                var verts = new Vector3[]
                {
                    wingLBack, wingLFront, tipFront, tipBack,
                    wingRBack, wingRFront, tipFront, tipBack,
                };
                var cols = new Color[8];
                for (int i = 0; i < 8; i++) cols[i] = Color.white;
                var tris = new int[]
                {
                    0, 1, 2, 0, 2, 3,
                    4, 6, 5, 4, 7, 6,
                };
                var m = new Mesh { name = "IsoHighwayChevron" };
                m.vertices = verts;
                m.colors = cols;
                m.triangles = tris;
                m.RecalculateBounds();
                return m;
            }

            public void TickVisual(float time, bool insideGate, float extractProg01, bool recommendExtract)
            {
                float speed = insideGate ? 9.5f : (recommendExtract ? 5.5f : 3.0f);
                for (int i = 0; i < 3; i++)
                {
                    float wave = Mathf.Sin(time * speed - i * 1.15f) * 0.5f + 0.5f;
                    float alpha = insideGate ? Mathf.Lerp(0.55f, 1.0f, wave)
                                : recommendExtract ? Mathf.Lerp(0.32f, 0.92f, wave)
                                : Mathf.Lerp(0.18f, 0.52f, wave);
                    if (_chevronMrs[i] != null && _chevronMrs[i].sharedMaterial != null)
                        _chevronMrs[i].sharedMaterial.color = new Color(0.22f, 0.96f, 0.52f, alpha);
                }

                _gateBay.SyncState(insideGate, extractProg01, false, new Color(0.24f, 1f, 0.58f, 1f));
            }
        }

        // =====================================================================
        // 5. 去贴图感 3D 透视能量信标底座（彻底取代平面贴片技能球！）
        // =====================================================================
        public sealed class SkillBeaconWidget
        {
            public readonly Transform Root;
            public readonly Transform HoverIconTr;
            readonly Transform _beamTr;
            readonly MeshRenderer _beamMr;
            readonly Transform _haloTr;
            readonly LineRenderer _pullTetherLr;
            readonly Color _themeCol;

            public SkillBeaconWidget(Transform parent, string name, Color themeCol, Sprite iconSp, int sortOrder)
            {
                _themeCol = themeCol;
                var rootGo = new GameObject(name);
                rootGo.transform.SetParent(parent, false);
                Root = rootGo.transform;

                // 1. 贴地浓重 Contact AO 投影（彻底消除浮空贴片感）
                var aoMr = BuildSoftGlowEllipse(Root, "BeaconAO", 0.62f, 0.31f, new Color(0.02f, 0.03f, 0.06f, 0.72f), -9560, additive: false);
                aoMr.transform.localPosition = new Vector3(0.08f, -0.04f, 0f);

                // 2. 2:1 等距立体装甲金属底座（深黑厚描边底圈 + 枪灰金属台面 + 主题色发光内环）
                var baseGo = new GameObject("MetalPedestal");
                baseGo.transform.SetParent(Root, false);
                baseGo.AddComponent<MeshFilter>().sharedMesh = BuildPedestalMesh(themeCol);
                var baseMr = baseGo.AddComponent<MeshRenderer>();
                baseMr.sharedMaterial = GetSolidMaterial();
                baseMr.sortingOrder = -9552;

                // 3. 羽化垂直能量信标光柱（随呼吸脉动，在 2:1 战场中极有纵深立体感！）
                _beamMr = BuildVerticalBeamColumn(Root, "EnergyBeam", 0.30f, 1.38f,
                    new Color(themeCol.r, themeCol.g, themeCol.b, 0.38f), sortOrder - 2);
                _beamTr = _beamMr.transform;
                _beamTr.localPosition = new Vector3(0f, 0.04f, 0f);

                // 4. 紧凑全息悬浮图标（比旧版大圆贴纸缩至精巧尺寸，配背后柔和投影光斑）
                var iconGo = new GameObject("HoverIcon");
                iconGo.transform.SetParent(Root, false);
                iconGo.transform.localPosition = new Vector3(0f, 0.42f, 0f);
                iconGo.transform.localScale = new Vector3(0.56f, 0.56f, 1f);
                HoverIconTr = iconGo.transform;
                var sr = iconGo.AddComponent<SpriteRenderer>();
                sr.sprite = iconSp;
                sr.sortingOrder = sortOrder + 6;

                var haloMr = BuildSoftGlowEllipse(HoverIconTr, "HoloGlow", 0.72f, 0.72f,
                    new Color(themeCol.r, themeCol.g, themeCol.b, 0.36f), sortOrder + 4, additive: true);
                _haloTr = haloMr.transform;

                // 5. 磁吸牵引光束（战车接近时连接底座与车顶，强化空间互动感！）
                var tGo = new GameObject("MagnetTether");
                tGo.transform.SetParent(Root, false);
                _pullTetherLr = tGo.AddComponent<LineRenderer>();
                _pullTetherLr.useWorldSpace = true;
                _pullTetherLr.sharedMaterial = GetAdditiveMaterial();
                _pullTetherLr.sortingOrder = sortOrder + 8;
                _pullTetherLr.startWidth = 0.09f;
                _pullTetherLr.endWidth = 0.03f;
                _pullTetherLr.startColor = new Color(themeCol.r, themeCol.g, themeCol.b, 0.92f);
                _pullTetherLr.endColor = new Color(1f, 1f, 1f, 0.75f);
                _pullTetherLr.positionCount = 2;
                tGo.SetActive(false);
            }

            static Mesh BuildPedestalMesh(Color accent)
            {
                const int segs = 28;
                var verts = new List<Vector3>(segs * 12);
                var cols = new List<Color>(segs * 12);
                var tris = new List<int>(segs * 18);

                void AddEllipseBand(float rIn, float rOut, float yOff, Color cIn, Color cOut)
                {
                    int b = verts.Count;
                    for (int i = 0; i <= segs; i++)
                    {
                        float a = (i / (float)segs) * Mathf.PI * 2f;
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        verts.Add(new Vector3(ca * rIn, sa * rIn * 0.50f + yOff, 0f));
                        verts.Add(new Vector3(ca * rOut, sa * rOut * 0.50f + yOff, 0f));
                        cols.Add(cIn);
                        cols.Add(cOut);
                    }
                    for (int i = 0; i < segs; i++)
                    {
                        int k = b + i * 2;
                        tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
                        tris.Add(k); tris.Add(k + 3); tris.Add(k + 1);
                    }
                }

                // 底层厚黑漫画描边 + 金属侧壁厚度
                AddEllipseBand(0.0f, 0.48f, -0.02f, new Color32(14, 16, 22, 255), new Color32(14, 16, 22, 255));
                // 中层斜角枪灰金属台面
                AddEllipseBand(0.0f, 0.42f, 0.03f, new Color32(62, 70, 86, 255), new Color32(42, 48, 60, 255));
                // 顶面核心发光能量环
                Color glowBright = new Color(Mathf.Min(1f, accent.r + 0.25f), Mathf.Min(1f, accent.g + 0.25f), Mathf.Min(1f, accent.b + 0.25f), 0.96f);
                AddEllipseBand(0.22f, 0.34f, 0.045f, glowBright, accent);
                AddEllipseBand(0.0f, 0.22f, 0.048f, new Color(1f, 1f, 1f, 0.55f), new Color(accent.r, accent.g, accent.b, 0.32f));

                var m = new Mesh { name = "SkillBeaconPedestalMesh" };
                m.SetVertices(verts);
                m.SetColors(cols);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }

            public void TickVisual(float phase, bool magnetPulling, Vector2 truckPos)
            {
                if (HoverIconTr != null)
                {
                    float bob = Mathf.Sin(phase) * 0.085f;
                    HoverIconTr.localPosition = new Vector3(0f, 0.44f + bob, 0f);
                    float pulse = 0.54f + Mathf.Sin(phase * 1.4f) * 0.035f;
                    HoverIconTr.localScale = new Vector3(pulse, pulse, 1f);
                }
                if (_beamTr != null)
                {
                    float bp = 0.88f + Mathf.Sin(phase * 1.6f) * 0.14f;
                    _beamTr.localScale = new Vector3(bp, 0.92f + Mathf.Sin(phase) * 0.12f, 1f);
                }
                if (_haloTr != null)
                {
                    float hp = 0.90f + Mathf.Sin(phase * 2f) * 0.14f;
                    _haloTr.localScale = new Vector3(hp, hp, 1f);
                }
                if (_pullTetherLr != null)
                {
                    if (_pullTetherLr.gameObject.activeSelf != magnetPulling)
                        _pullTetherLr.gameObject.SetActive(magnetPulling);
                    if (magnetPulling && HoverIconTr != null)
                    {
                        _pullTetherLr.SetPosition(0, HoverIconTr.position);
                        _pullTetherLr.SetPosition(1, new Vector3(truckPos.x, truckPos.y + 0.42f, 0f));
                    }
                }
            }
        }

        // =====================================================================
        // 6. GPU 矢量冲击波扩散环 + 低血量脉冲红边危险遮罩 + 水泥地裂纹做旧合批
        // =====================================================================
        public static MeshRenderer BuildExpandingShockwaveRing(Transform parent, string name, Color col, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(GetAdditiveMaterial()) { name = "ShockwaveRingMat", color = col };
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortingOrder;
            mf.sharedMesh = BuildAnnulusMesh(40, 0.88f, 1.0f, 0.50f,
                new Color(col.r, col.g, col.b, 0.0f),
                new Color(col.r, col.g, col.b, 0.62f));
            return mr;
        }

        static Material _lowHpDangerMat;

        /// <summary>血量低于 35% 时在屏幕四周脉冲呼吸的红色危急警戒暗角遮罩。</summary>
        public static MeshRenderer BuildLowHpDangerOverlay(Transform camTransform)
        {
            if (_lowHpDangerMat == null)
            {
                const int s = 128;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    name = "CityLowHpDangerTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontUnloadUnusedAsset,
                };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float nx = (x + 0.5f) / s * 2f - 1f;
                        float ny = (y + 0.5f) / s * 2f - 1f;
                        float edgeDist = Mathf.Max(Mathf.Abs(nx) * 0.96f, Mathf.Abs(ny) * 0.94f);
                        float rad = Mathf.Sqrt(nx * nx * 0.88f + ny * ny * 0.96f);
                        float v = Mathf.SmoothStep(0.76f, 1.18f, Mathf.Max(edgeDist, rad * 0.86f));
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(v * 0.68f) * 255f);
                        px[y * s + x] = new Color32(235, 22, 32, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _lowHpDangerMat = new Material(GetSpriteShader()) { name = "CityLowHpDangerMat", mainTexture = tex };
            }

            var go = new GameObject("CityLowHpDangerVignette");
            go.transform.SetParent(camTransform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 9.6f);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(_lowHpDangerMat);
            mr.sortingOrder = 14860;

            var mesh = new Mesh { name = "LowHpDangerQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-9.5f, -14.5f, 0f),
                new Vector3(-9.5f,  14.5f, 0f),
                new Vector3( 9.5f,  14.5f, 0f),
                new Vector3( 9.5f, -14.5f, 0f),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            go.SetActive(false);
            return mr;
        }

        /// <summary>单 DrawCall 合批为 4 座抬高混凝土街区铺设非对称裂缝、焦黑污渍与破损地砖缝，彻底打破重复水泥板感！</summary>
        public static MeshRenderer BuildConcreteWeatheringBatch(Transform parent, int seed, int sortingOrder = -9932)
        {
            var verts = new List<Vector3>(1024);
            var cols = new List<Color>(1024);
            var tris = new List<int>(1536);
            var rng = new System.Random(seed);

            void AddLineSeg(Vector2 a, Vector2 b, float w, Color c)
            {
                Vector2 d = b - a;
                if (d.sqrMagnitude < 1e-5f) return;
                Vector2 n = new Vector2(-d.y, d.x).normalized * (w * 0.5f);
                int idx = verts.Count;
                verts.Add(a - n); verts.Add(a + n); verts.Add(b + n); verts.Add(b - n);
                cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            }

            void AddSoftPatch(Vector2 center, float rx, float ry, Color cCenter)
            {
                const int segs = 12;
                int b = verts.Count;
                Color cEdge = new Color(cCenter.r, cCenter.g, cCenter.b, 0f);
                verts.Add(center);
                cols.Add(cCenter);
                for (int i = 0; i <= segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    float j = 0.85f + (float)rng.NextDouble() * 0.30f;
                    verts.Add(center + new Vector2(Mathf.Cos(ang) * rx * j, Mathf.Sin(ang) * ry * j));
                    cols.Add(cEdge);
                }
                for (int i = 0; i < segs; i++)
                {
                    tris.Add(b); tris.Add(b + i + 2); tris.Add(b + i + 1);
                }
            }

            // 覆盖 4 大混凝土街区 Block_SW/NW/SE/NE (curbH = 0.16f) — 晴日清晰手绘裂纹 + 清爽风化/苔藓做旧，绝不脏黑！
            Vector4[] blocks =
            {
                new Vector4(-15.6f, -3.6f, -15.6f, -3.6f),
                new Vector4(-15.6f, -3.6f,   3.6f, 15.6f),
                new Vector4(  3.6f, 15.6f, -15.6f, -3.6f),
                new Vector4(  3.6f, 15.6f,   3.6f, 15.6f),
            };
            Color crackInk = new Color(0.20f, 0.23f, 0.28f, 0.62f);
            Color stainDust = new Color(0.48f, 0.46f, 0.42f, 0.16f);
            Color mossTint = new Color(0.38f, 0.62f, 0.34f, 0.24f);

            for (int b = 0; b < blocks.Length; b++)
            {
                Vector4 r = blocks[b];
                // 每座街区随机 9 处非对称日间风化尘斑 / 荒苔斑块
                for (int p = 0; p < 9; p++)
                {
                    float u = Mathf.Lerp(r.x, r.y, (float)rng.NextDouble());
                    float v = Mathf.Lerp(r.z, r.w, (float)rng.NextDouble());
                    Vector2 wp = Iso(u, v) + new Vector2(0f, 0.165f);
                    float rx = 0.65f + (float)rng.NextDouble() * 1.15f;
                    AddSoftPatch(wp, rx, rx * 0.50f, (p % 2 == 0) ? mossTint : stainDust);
                }

                // 每座街区 10 条清晰分叉混凝土漫画裂纹（强化日间破败废城感）
                for (int c = 0; c < 10; c++)
                {
                    float u = Mathf.Lerp(r.x + 0.4f, r.y - 0.4f, (float)rng.NextDouble());
                    float v = Mathf.Lerp(r.z + 0.4f, r.w - 0.4f, (float)rng.NextDouble());
                    Vector2 cur = Iso(u, v) + new Vector2(0f, 0.166f);
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    for (int s = 0; s < 4; s++)
                    {
                        float len = 0.24f + (float)rng.NextDouble() * 0.34f;
                        ang += ((float)rng.NextDouble() - 0.5f) * 1.15f;
                        Vector2 nxt = cur + new Vector2(Mathf.Cos(ang) * len, Mathf.Sin(ang) * len * 0.52f);
                        AddLineSeg(cur, nxt, Mathf.Lerp(0.048f, 0.022f, s / 4f), crackInk);
                        if (s == 1 && rng.NextDouble() < 0.72)
                        {
                            float bAng = ang + (rng.Next(0, 2) == 0 ? 0.78f : -0.78f);
                            Vector2 br = nxt + new Vector2(Mathf.Cos(bAng) * 0.30f, Mathf.Sin(bAng) * 0.16f);
                            AddLineSeg(nxt, br, 0.026f, crackInk);
                        }
                        cur = nxt;
                    }
                }
            }

            var go = new GameObject("CityConcreteWeatheringBatch");
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetSolidMaterial();
            mr.sortingOrder = sortingOrder;
            var mesh = new Mesh { name = "ConcreteWeatheringMesh" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            return mr;
        }
    }
}
