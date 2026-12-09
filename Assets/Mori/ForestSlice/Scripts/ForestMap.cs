using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 林地逻辑网格：每格一个“树林度”(1 = 密林, 0 = 已开垦)。
    /// MaskTex 双通道：
    ///   R = 原始林地遮罩（驱动荒地边缘柔和投射阴影）
    ///   G = 向内腐蚀 1 格的深林遮罩（只在第 2 排树及更深处变暗为林下腐殖土，确保第 1 排所有树根 100% 踩在实地上，绝不悬空在黑坑里）
    /// </summary>
    public sealed class ForestMap
    {
        public const int N = 32;          // 可开垦区域 N×N 格（拓宽山谷盆地，容纳开阔主营地广场）
        public const int Margin = 14;     // 外圈永久密林
        public const int Domain = N + Margin * 2;
        public const int PxPerCell = 4;        // 林地动态遮罩分辨率
        public const int RiverPxPerCell = 8;   // 河道静态高清有符号距离场分辨率（启动一次性烘焙，零运行时开销）
        public const int ChunkSize = 3;   // 一次砍一块 3×3

        public readonly float[,] forest = new float[N, N];
        public readonly float[,] target = new float[N, N];
        readonly float[,] _delay = new float[N, N];
        readonly float[,] _eroded = new float[Domain, Domain];

        public int ClearedVersion { get; private set; } = 1;
        float _maskUploadThrottle;
        bool _maskPendingUpload;
        int _dirtyMinGx = N, _dirtyMinGy = N, _dirtyMaxGx = -1, _dirtyMaxGy = -1;

        public Texture2D MaskTex { get; private set; }
        public Texture2D RiverTex { get; private set; }

        float[] _bufR, _bufG, _tmp;
        Color32[] _px;

        public ForestMap()
        {
            for (int x = 0; x < N; x++)
                for (int y = 0; y < N; y++)
                    forest[x, y] = target[x, y] = 1f;

            int R = Domain * PxPerCell;
            MaskTex = new Texture2D(R, R, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ForestMask",
            };
            int RR = Domain * RiverPxPerCell;
            RiverTex = new Texture2D(RR, RR, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "RiverMask",
            };
            _bufR = new float[R * R];
            _bufG = new float[R * R];
            _tmp = new float[R * R];
            _px = new Color32[R * R];
            BuildRiver();
            RebuildMask();
        }

        // ---------------- 河道（固定地形） ----------------
        public static float RiverCenterSum(float gx) => 17f + 1.5f * Mathf.Sin(0.4f * gx);

        public static float RiverDistance(float gx, float gy)
        {
            float c = RiverCenterSum(gx);
            return Mathf.Abs(gx + gy - c) * 0.7071f;
        }

        public static bool IsRiverCell(int x, int y) => RiverDistance(x + 0.5f, y + 0.5f) < 1.0f;
        public static bool IsNearRiver(int x, int y) => RiverDistance(x + 0.5f, y + 0.5f) < 1.9f;

        void BuildRiver()
        {
            int R = Domain * RiverPxPerCell;
            var px = new Color32[R * R];
            for (int j = 0; j < R; j++)
            {
                for (int i = 0; i < R; i++)
                {
                    float gx = (i + 0.5f) / RiverPxPerCell - Margin;
                    float gy = (j + 0.5f) / RiverPxPerCell - Margin;
                    float c = RiverCenterSum(gx);
                    // 极克制手绘河岸微曲摆（保持严格落在河道安全带内，消除机械正弦管感）
                    float shoreWarp = 0.06f * Mathf.Sin(1.15f * gx + 0.4f) + 0.035f * Mathf.Sin(2.35f * gx + 1.7f);
                    float signedD = (gx + gy - c) * 0.7071f + shoreWarp;
                    float absD = Mathf.Abs(signedD);

                    // R = 河道接近度（兼容旧通道）, G = 有符号跨河距离（>0.5 为北岸立体驳岸，<0.5 为南岸）, B = 岸线纹理变化
                    byte br = (byte)(Mathf.Clamp01(1f - absD / 1.80f) * 255f);
                    byte bg = (byte)(Mathf.Clamp01(0.5f + signedD / 3.60f) * 255f);
                    byte bb = (byte)(Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(gx * 2.8f - gy * 1.3f)) * 255f);
                    px[j * R + i] = new Color32(br, bg, bb, 255);
                }
            }
            RiverTex.SetPixels32(px);
            RiverTex.Apply();
        }

        // ---------------- 开垦 ----------------
        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < N && y < N;

        public float At(int x, int y) => InBounds(x, y) ? forest[x, y] : 1f;

        public bool IsCleared(int x, int y) => InBounds(x, y) && target[x, y] < 0.5f;

        float ErodedAt(int x, int y)
        {
            int ix = Mathf.Clamp(x + Margin, 0, Domain - 1);
            int iy = Mathf.Clamp(y + Margin, 0, Domain - 1);
            return _eroded[ix, iy];
        }

        public void ClearRectInstant(int x0, int y0, int x1, int y1)
        {
            bool any = false;
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    if (InBounds(x, y) && (forest[x, y] > 0.001f || target[x, y] > 0.001f))
                    {
                        forest[x, y] = target[x, y] = 0f;
                        MarkDirtyCell(x, y);
                        any = true;
                    }
                }
            }
            if (any) ClearedVersion++;
        }

        /// <summary>存档加载或全档复位：一次性写入全部 N×N 林地开垦状态并重置延迟动画。</summary>
        public void ApplyClearedGridInstant(bool[,] cleared)
        {
            for (int x = 0; x < N; x++)
            {
                for (int y = 0; y < N; y++)
                {
                    bool isClr = cleared != null && x < cleared.GetLength(0) && y < cleared.GetLength(1) && cleared[x, y];
                    float v = isClr ? 0f : 1f;
                    forest[x, y] = v;
                    target[x, y] = v;
                    _delay[x, y] = 0f;
                }
            }
            ClearedVersion++;
            RebuildMask();
        }

        void MarkDirtyCell(int gx, int gy)
        {
            if (gx < _dirtyMinGx) _dirtyMinGx = gx;
            if (gy < _dirtyMinGy) _dirtyMinGy = gy;
            if (gx > _dirtyMaxGx) _dirtyMaxGx = gx;
            if (gy > _dirtyMaxGy) _dirtyMaxGy = gy;
        }

        public float GetChopDelay(int x, int y) => InBounds(x, y) ? _delay[x, y] : 0f;

        /// <summary>砍掉一块 3×3：要求与已开垦区相邻。返回是否开始动画。</summary>
        public bool TryClearChunk(int cx, int cy, System.Random rng)
        {
            int x0 = cx * ChunkSize, y0 = cy * ChunkSize;
            bool anyForest = false, touches = false;
            for (int x = x0; x < x0 + ChunkSize; x++)
            {
                for (int y = y0; y < y0 + ChunkSize; y++)
                {
                    if (!InBounds(x, y)) continue;
                    if (target[x, y] > 0.5f) anyForest = true;
                    if (IsCleared(x - 1, y) || IsCleared(x + 1, y) || IsCleared(x, y - 1) || IsCleared(x, y + 1))
                        touches = true;
                }
            }
            if (!anyForest || !touches) return false;
            for (int x = x0; x < x0 + ChunkSize; x++)
            {
                for (int y = y0; y < y0 + ChunkSize; y++)
                {
                    if (!InBounds(x, y) || target[x, y] < 0.5f) continue;
                    target[x, y] = 0f;
                    _delay[x, y] = (float)rng.NextDouble() * 0.24f;
                    MarkDirtyCell(x, y);
                }
            }
            SweepOrphanForestIslands(instant: false, rng);
            ClearedVersion++;
            return true;
        }

        /// <summary>迭代清扫被已开垦空地三面或四面包围的孤立残树格，杜绝拓荒后营地中央残留单排孤树岛！</summary>
        public int SweepOrphanForestIslands(bool instant, System.Random rng = null)
        {
            int swept = 0;
            bool passChanged = true;
            while (passChanged)
            {
                passChanged = false;
                for (int x = 1; x < N - 1; x++)
                {
                    for (int y = 1; y < N - 1; y++)
                    {
                        if (target[x, y] < 0.5f) continue;
                        int clearedNeighbors = 0;
                        if (IsCleared(x - 1, y)) clearedNeighbors++;
                        if (IsCleared(x + 1, y)) clearedNeighbors++;
                        if (IsCleared(x, y - 1)) clearedNeighbors++;
                        if (IsCleared(x, y + 1)) clearedNeighbors++;
                        if (clearedNeighbors >= 3)
                        {
                            target[x, y] = 0f;
                            if (instant)
                                forest[x, y] = 0f;
                            else if (rng != null)
                                _delay[x, y] = 0.08f + (float)rng.NextDouble() * 0.16f;
                            MarkDirtyCell(x, y);
                            swept++;
                            passChanged = true;
                        }
                    }
                }
            }
            if (swept > 0) ClearedVersion++;
            return swept;
        }

        public bool Tick(float dt)
        {
            bool anyAnimating = false;
            bool valueChanged = false;
            for (int x = 0; x < N; x++)
            {
                for (int y = 0; y < N; y++)
                {
                    float f = forest[x, y];
                    float tg = target[x, y];
                    if (Mathf.Abs(f - tg) <= 0.0005f)
                    {
                        forest[x, y] = tg;
                        continue;
                    }
                    anyAnimating = true;
                    if (_delay[x, y] > 0f)
                    {
                        _delay[x, y] -= dt;
                        continue; // 延迟等待期数值未变，绝不白跑全图模糊上传！
                    }
                    forest[x, y] = Mathf.MoveTowards(f, tg, dt * 3.2f);
                    MarkDirtyCell(x, y);
                    valueChanged = true;
                }
            }

            if (valueChanged) _maskPendingUpload = true;
            if (_maskPendingUpload)
            {
                _maskUploadThrottle -= dt;
                // 动画过渡中按 25Hz 节流局部重绘，过渡结束最后一帧立即刷清！
                if (!anyAnimating || _maskUploadThrottle <= 0f)
                {
                    _maskUploadThrottle = 0.04f;
                    _maskPendingUpload = false;
                    RebuildDirtyMask();
                }
            }
            return valueChanged;
        }

        public void RebuildMask()
        {
            _dirtyMinGx = -Margin;
            _dirtyMinGy = -Margin;
            _dirtyMaxGx = N + Margin - 1;
            _dirtyMaxGy = N + Margin - 1;
            _maskPendingUpload = false;
            RebuildDirtyMask();
        }

        void RebuildDirtyMask()
        {
            if (_dirtyMaxGx < _dirtyMinGx || _dirtyMaxGy < _dirtyMinGy) return;

            int R = Domain * PxPerCell;
            // 外扩 3 格余量容纳腐蚀核 (1格) + 两次半径2模糊 (4px = 1格) + 双线性插值边界
            int ix0 = Mathf.Clamp(_dirtyMinGx + Margin - 3, 0, Domain - 1);
            int ix1 = Mathf.Clamp(_dirtyMaxGx + Margin + 3, 0, Domain - 1);
            int iy0 = Mathf.Clamp(_dirtyMinGy + Margin - 3, 0, Domain - 1);
            int iy1 = Mathf.Clamp(_dirtyMaxGy + Margin + 3, 0, Domain - 1);

            _dirtyMinGx = N; _dirtyMinGy = N; _dirtyMaxGx = -1; _dirtyMaxGy = -1;

            for (int ix = ix0; ix <= ix1; ix++)
            {
                int gx = ix - Margin;
                for (int iy = iy0; iy <= iy1; iy++)
                {
                    int gy = iy - Margin;
                    float m = 1f;
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            m = Mathf.Min(m, At(gx + dx, gy + dy));
                    _eroded[ix, iy] = m;
                }
            }

            int px0 = Mathf.Clamp(ix0 * PxPerCell - 6, 0, R - 1);
            int px1 = Mathf.Clamp((ix1 + 1) * PxPerCell + 6, 0, R - 1);
            int py0 = Mathf.Clamp(iy0 * PxPerCell - 6, 0, R - 1);
            int py1 = Mathf.Clamp((iy1 + 1) * PxPerCell + 6, 0, R - 1);

            for (int j = py0; j <= py1; j++)
            {
                float gy = (j + 0.5f) / PxPerCell - Margin - 0.5f;
                int y0 = Mathf.FloorToInt(gy);
                float fy = gy - y0;
                int rowOff = j * R;
                for (int i = px0; i <= px1; i++)
                {
                    float gx = (i + 0.5f) / PxPerCell - Margin - 0.5f;
                    int x0 = Mathf.FloorToInt(gx);
                    float fx = gx - x0;

                    float ra = At(x0, y0), rb = At(x0 + 1, y0), rc = At(x0, y0 + 1), rd = At(x0 + 1, y0 + 1);
                    _bufR[rowOff + i] = Mathf.Lerp(Mathf.Lerp(ra, rb, fx), Mathf.Lerp(rc, rd, fx), fy);

                    float ga = ErodedAt(x0, y0), gb = ErodedAt(x0 + 1, y0), gc = ErodedAt(x0, y0 + 1), gd = ErodedAt(x0 + 1, y0 + 1);
                    _bufG[rowOff + i] = Mathf.Lerp(Mathf.Lerp(ga, gb, fx), Mathf.Lerp(gc, gd, fx), fy);
                }
            }

            int bx0 = Mathf.Clamp(px0 + 2, 0, R - 1);
            int bx1 = Mathf.Clamp(px1 - 2, 0, R - 1);
            int by0 = Mathf.Clamp(py0 + 2, 0, R - 1);
            int by1 = Mathf.Clamp(py1 - 2, 0, R - 1);

            BlurRect(_bufR, R, 2, px0, px1, py0, py1);
            BlurRect(_bufR, R, 2, bx0, bx1, by0, by1);
            BlurRect(_bufG, R, 2, px0, px1, py0, py1);
            BlurRect(_bufG, R, 2, bx0, bx1, by0, by1);

            for (int j = by0; j <= by1; j++)
            {
                int rowOff = j * R;
                for (int i = bx0; i <= bx1; i++)
                {
                    int k = rowOff + i;
                    byte vr = (byte)(Mathf.Clamp01(_bufR[k]) * 255f);
                    byte vg = (byte)(Mathf.Clamp01(_bufG[k]) * 255f);
                    _px[k] = new Color32(vr, vg, 0, 255);
                }
            }
            MaskTex.SetPixels32(_px);
            MaskTex.Apply();
        }

        void BlurRect(float[] buf, int R, int rad, int x0, int x1, int y0, int y1)
        {
            float inv = 1f / (rad * 2 + 1);
            for (int j = y0; j <= y1; j++)
            {
                int rowOff = j * R;
                for (int i = x0; i <= x1; i++)
                {
                    float s = 0f;
                    for (int k = -rad; k <= rad; k++) s += buf[rowOff + Mathf.Clamp(i + k, 0, R - 1)];
                    _tmp[rowOff + i] = s * inv;
                }
            }
            for (int j = y0; j <= y1; j++)
            {
                int rowOff = j * R;
                for (int i = x0; i <= x1; i++)
                {
                    float s = 0f;
                    for (int k = -rad; k <= rad; k++) s += _tmp[Mathf.Clamp(j + k, 0, R - 1) * R + i];
                    buf[rowOff + i] = s * inv;
                }
            }
        }
    }
}
