using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mori.ForestSlice
{
    public enum ZombieRoleKind
    {
        Shambler = 0,
        Runner = 1,
        RiotArmored = 2,
        BioBoomer = 3,
        MutantBoss = 4,
        AcidSpitter = 5,
        FuryCharger = 6,
        ArmoredMechBoss = 7,
        BossButcher = 8,
        BossBio = 9,
        PyroFirefighter = 10,
        HazmatElite = 11,
    }

    /// <summary>
    /// 60FPS 多部件美漫骨骼丧尸 & 尸王控制器（彻底告别 2 帧纸片人滑步）：
    /// - 全部部件采 30° 俯视 3/4 美漫粗黑描边切图（双腿独立迈步、躯干前倾起伏、头颅摇晃、双臂贪婪前抓/挥铁管/抡工字钢巨锤）。
    /// - 挂载 Mori/ComicSpriteLit 材质 + MaterialPropertyBlock：受击闪白 / 急冻冰蓝时 100% 保留纯黑漫画外轮廓线，绝不泛灰发白！
    /// - 内置斜向赛璐璐落地投影（与全城建筑、战车同光源方向），让每只丧尸稳稳“踩进”路面。
    /// </summary>
    public sealed class ForestZombiePuppet
    {
        readonly struct PivotSpriteKey : System.IEquatable<PivotSpriteKey>
        {
            public readonly string key;
            public readonly int px, py, ppu;
            public PivotSpriteKey(string k, float x, float y, float p)
            {
                key = k;
                px = Mathf.RoundToInt(x * 1000f);
                py = Mathf.RoundToInt(y * 1000f);
                ppu = Mathf.RoundToInt(p);
            }
            public bool Equals(PivotSpriteKey other) => px == other.px && py == other.py && ppu == other.ppu && key == other.key;
            public override bool Equals(object o) => o is PivotSpriteKey other && Equals(other);
            public override int GetHashCode() => ((key != null ? key.GetHashCode() : 0) * 397) ^ (px * 31) ^ (py * 17) ^ ppu;
        }

        static readonly Dictionary<PivotSpriteKey, Sprite> SpriteCache = new Dictionary<PivotSpriteKey, Sprite>(32);
        static readonly Dictionary<ZombieRoleKind, Sprite[]> AtlasFrameCache = new Dictionary<ZombieRoleKind, Sprite[]>(8);
        static readonly HashSet<ZombieRoleKind> AtlasMissingCache = new HashSet<ZombieRoleKind>();
        static Material _sharedComicSpriteMat;
        static MaterialPropertyBlock _mpb;

        const int AtlasSize = 2048;
        const int AtlasCellSize = 204;
        const int AtlasGridCols = 10;
        const int AtlasWalkFrames = 6;
        const int AtlasAttackFrames = 4;
        const int AtlasFramesPerDir = 12;

        public readonly Transform Root;
        readonly Transform _bodyFlipRoot;
        readonly SpriteRenderer _atlasRenderer;
        readonly Sprite[] _atlasFrames;
        readonly bool _use3DAtlas;
        readonly Color _atlasBaseTint;
        readonly Transform _pelvisTr;
        readonly Transform _torsoTr;
        readonly Transform _headTr;
        readonly Transform _legBackTr;
        readonly Transform _legFrontTr;
        readonly Transform _armBackTr;
        readonly Transform _armFrontTr;
        readonly SortingGroup _sortingGroup;
        readonly MeshRenderer _castShadowMr;

        readonly List<SpriteRenderer> _partRenderers = new List<SpriteRenderer>(6);
        readonly ZombieRoleKind _role;
        readonly float _baseScale;
        float _gaitPhase;
        float _attackAnimTime;
        float _staggerKick;
        bool _facingRight = true;
        int _dirIdx = 7; // 默认朝东南 3/4 视角
        Vector2 _smoothDir = new Vector2(0.707f, -0.707f);
        int _lastAtlasSpriteIdx = -1;
        float _lastFlashCode = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearAtlasCache()
        {
            AtlasFrameCache.Clear();
            AtlasMissingCache.Clear();
        }

        public Transform ShadowTransform => _castShadowMr != null ? _castShadowMr.transform : null;

        public ForestZombiePuppet(Transform parent, ZombieRoleKind role, int seedIdx)
        {
            EnsureSharedMaterial();
            _role = role;
            _gaitPhase = (seedIdx * 1.37f) % (Mathf.PI * 2f);
            _atlasFrames = TryLoad3DAtlasFrames(role);
            _use3DAtlas = _atlasFrames != null && _atlasFrames.Length >= 8 * AtlasFramesPerDir;

            bool isBoss = role == ZombieRoleKind.MutantBoss
                       || role == ZombieRoleKind.ArmoredMechBoss
                       || role == ZombieRoleKind.BossButcher
                       || role == ZombieRoleKind.BossBio;
            // 个体微差（±6% 体型 + 3 组自然冷暖色偏），消灭 100 尸群的克隆重复感！
            float sizeJitter = isBoss ? ((role == ZombieRoleKind.ArmoredMechBoss || role == ZombieRoleKind.BossBio) ? 1.08f : 1.02f) : (0.94f + (seedIdx % 5) * 0.03f);
            bool usingFallbackTint = !_use3DAtlas || !HasDedicatedAtlas(role);
            if (usingFallbackTint && role == ZombieRoleKind.AcidSpitter)
                _atlasBaseTint = new Color32(154, 255, 146, 255);
            else if (usingFallbackTint && role == ZombieRoleKind.FuryCharger)
                _atlasBaseTint = new Color32(255, 152, 108, 255);
            else if (usingFallbackTint && role == ZombieRoleKind.ArmoredMechBoss)
                _atlasBaseTint = new Color32(192, 214, 245, 255);
            else if (usingFallbackTint && role == ZombieRoleKind.PyroFirefighter)
                _atlasBaseTint = new Color32(255, 178, 122, 255);
            else if (usingFallbackTint && role == ZombieRoleKind.HazmatElite)
                _atlasBaseTint = new Color32(138, 232, 255, 255);
            else
                _atlasBaseTint = isBoss
                    ? Color.white
                    : (seedIdx % 3 == 0 ? Color.white
                    : (seedIdx % 3 == 1 ? new Color(1.00f, 0.96f, 0.90f, 1f) : new Color(0.91f, 0.95f, 1.00f, 1f)));

            _baseScale = _use3DAtlas
                ? (role == ZombieRoleKind.FuryCharger && usingFallbackTint ? sizeJitter * 1.16f : (role == ZombieRoleKind.AcidSpitter && usingFallbackTint ? sizeJitter * 0.94f : sizeJitter))
                : (isBoss ? 1.18f
                : (role == ZombieRoleKind.BioBoomer ? 1.18f
                : (role == ZombieRoleKind.FuryCharger ? 1.24f
                : (role == ZombieRoleKind.RiotArmored ? 1.14f
                : (role == ZombieRoleKind.AcidSpitter ? 1.02f
                : (role == ZombieRoleKind.Runner ? 1.04f : 1.08f))))));

            var rootGo = new GameObject(isBoss ? "CityBossPuppet" : ("ZombiePuppet_" + seedIdx));
            rootGo.transform.SetParent(parent, false);
            Root = rootGo.transform;

            _sortingGroup = rootGo.AddComponent<SortingGroup>();

            // 1. 统一光源角度（左上阳光 -> 右下斜向投射）的晴日清透冷蓝赛璐璐投影（绝不泛脏黑！）
            float shRx = isBoss ? 0.78f : (role == ZombieRoleKind.BioBoomer || role == ZombieRoleKind.FuryCharger || role == ZombieRoleKind.HazmatElite ? 0.54f : 0.42f);
            float shRy = shRx * 0.48f;
            _castShadowMr = ForestCityVectorVfx.BuildSoftGlowEllipse(
                Root, "CelCastShadow", shRx, shRy,
                new Color(0.11f, 0.16f, 0.25f, 0.44f), -9510, additive: false);
            _castShadowMr.transform.localPosition = new Vector3(isBoss ? 0.14f : 0.08f, -0.02f, 0f);
            _castShadowMr.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);

            // 2. 躯体缩放与击飞翻滚根节点
            _bodyFlipRoot = new GameObject("BodyFlip").transform;
            _bodyFlipRoot.SetParent(Root, false);
            _bodyFlipRoot.localScale = new Vector3(_baseScale, _baseScale, 1f);

            if (_use3DAtlas)
            {
                // 方案 A：3D 预烘焙 8 向 12 帧美漫赛璐璐单体渲染器（零翻转、全向统一光影、每兵种仅 1 DrawCall 合批！）
                var atlasGo = new GameObject("Zombie3DAtlas");
                atlasGo.transform.SetParent(_bodyFlipRoot, false);
                atlasGo.transform.localPosition = Vector3.zero;
                _atlasRenderer = atlasGo.AddComponent<SpriteRenderer>();
                _atlasRenderer.sharedMaterial = _sharedComicSpriteMat;
                _atlasRenderer.color = _atlasBaseTint;
                _atlasRenderer.sortingOrder = 2;
                _atlasRenderer.sprite = _atlasFrames[_dirIdx * AtlasFramesPerDir];
                _lastAtlasSpriteIdx = _dirIdx * AtlasFramesPerDir;
                _partRenderers.Add(_atlasRenderer);
                return;
            }

            _pelvisTr = new GameObject("Pelvis").transform;
            _pelvisTr.SetParent(_bodyFlipRoot, false);
            _pelvisTr.localPosition = new Vector3(0f, isBoss ? 0.42f : 0.34f, 0f);

            // 3. 按层级从后到前组装 6 大关节部件
            float legPpu = isBoss ? 340f : 440f;
            Sprite legSp = LoadPivotSprite("zp_leg_boot", 0.46f, 0.86f, legPpu);
            Color legTint = isBoss ? (Color)new Color32(138, 102, 108, 255)
                          : (role == ZombieRoleKind.RiotArmored ? (Color)new Color32(168, 176, 190, 255) : Color.white);
            Color backLegTint = Color.Lerp(legTint, new Color(0.55f, 0.58f, 0.66f, 1f), 0.26f);

            _legBackTr = CreatePart(_pelvisTr, "LegBack", legSp, new Vector3(0.06f, 0.04f, 0f), 0, backLegTint);
            _legFrontTr = CreatePart(_pelvisTr, "LegFront", legSp, new Vector3(-0.05f, 0.03f, 0f), 3, legTint);

            // 躯干
            string torsoKey = isBoss ? "bp_torso"
                            : (role == ZombieRoleKind.BioBoomer ? "zp_boomer_body"
                            : (role == ZombieRoleKind.RiotArmored ? "zp_torso_riot" : "zp_torso_shambler"));
            float torsoPpu = isBoss ? 350f : (role == ZombieRoleKind.BioBoomer ? 345f : 390f);
            Sprite torsoSp = LoadPivotSprite(torsoKey, 0.50f, 0.20f, torsoPpu);
            _torsoTr = CreatePart(_pelvisTr, "Torso", torsoSp, new Vector3(0f, -0.04f, 0f), 2, Color.white);

            // 后侧手臂（伸向前方抓取）
            Sprite armBackSp = isBoss
                ? LoadPivotSprite("bp_arm_claw", 0.44f, 0.84f, 360f)
                : LoadPivotSprite("zp_arm_claw", 0.44f, 0.84f, 430f);
            Vector3 shBackPos = isBoss ? new Vector3(0.16f, 0.44f, 0f) : new Vector3(0.10f, 0.32f, 0f);
            _armBackTr = CreatePart(_torsoTr, "ArmBack", armBackSp, shBackPos, 1, new Color(0.82f, 0.84f, 0.88f, 1f));

            // 头颅（自爆毒胖已含连体毒囊头，无需重复挂头）
            if (role != ZombieRoleKind.BioBoomer)
            {
                string headKey = isBoss ? "bp_head"
                               : (role == ZombieRoleKind.RiotArmored ? "zp_head_riot"
                               : (role == ZombieRoleKind.Runner ? "zp_head_runner" : "zp_head_shambler"));
                float headPpu = isBoss ? 360f : 375f;
                Sprite headSp = LoadPivotSprite(headKey, 0.44f, 0.16f, headPpu);
                Vector3 neckPos = isBoss ? new Vector3(0.05f, 0.44f, 0f) : new Vector3(0.04f, 0.40f, 0f);
                _headTr = CreatePart(_torsoTr, "Head", headSp, neckPos, 4, Color.white);
            }

            // 前侧主手 / 武器手（防暴尸持锈铁管，尸王持工字钢巨锤！）
            Sprite armFrontSp;
            Vector3 shFrontPos;
            if (isBoss)
            {
                armFrontSp = LoadPivotSprite("bp_arm_hammer", 0.36f, 0.84f, 335f);
                shFrontPos = new Vector3(-0.16f, 0.44f, 0f);
            }
            else if (role == ZombieRoleKind.RiotArmored)
            {
                armFrontSp = LoadPivotSprite("zp_arm_pipe", 0.34f, 0.80f, 395f);
                shFrontPos = new Vector3(-0.11f, 0.33f, 0f);
            }
            else
            {
                armFrontSp = armBackSp;
                shFrontPos = new Vector3(-0.10f, 0.33f, 0f);
            }
            _armFrontTr = CreatePart(_torsoTr, "ArmFront", armFrontSp, shFrontPos, 5, Color.white);
        }

        Transform CreatePart(Transform parent, string name, Sprite sp, Vector3 localPos, int localOrder, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = tint;
            sr.sortingOrder = localOrder;
            sr.sharedMaterial = _sharedComicSpriteMat;
            _partRenderers.Add(sr);
            return go.transform;
        }

        public void TriggerHitStagger()
        {
            _staggerKick = 1f;
        }

        /// <summary>每帧 60FPS 骨骼步态、狂奔前倾、攻击挥爪/蓄力举锤、受击后仰顿挫与保黑边闪白。</summary>
        public void TickVisual(
            float dt,
            Vector2 worldPos,
            Vector2 vel,
            bool attacking,
            float bossSlamTelegraph01,
            float hitFlashTimer,
            float frozenTimer,
            float squashTimer,
            int? overrideSortingOrder = null)
        {
            Root.localPosition = new Vector3(worldPos.x, worldPos.y, 0f);
            _sortingGroup.sortingOrder = overrideSortingOrder ?? Mathf.RoundToInt(-worldPos.y * 100f);

            float speed = vel.magnitude;
            bool frozen = frozenTimer > 0f;

            if (_staggerKick > 0f)
                _staggerKick = Mathf.Max(0f, _staggerKick - dt * 7.5f);

            if (_use3DAtlas)
            {
                TickVisual3DAtlas(dt, vel, speed, attacking, bossSlamTelegraph01, hitFlashTimer, frozen, squashTimer);
                return;
            }

            if (Mathf.Abs(vel.x) > 0.06f)
                _facingRight = vel.x > 0f;

            if (!frozen)
            {
                float freq = _role == ZombieRoleKind.Runner ? 13.5f
                           : (_role == ZombieRoleKind.MutantBoss ? 6.8f
                           : (_role == ZombieRoleKind.RiotArmored ? 7.8f : 9.4f));
                _gaitPhase += dt * freq * Mathf.Clamp(speed * 0.95f + 0.35f, 0.4f, 1.85f);
            }

            float s = Mathf.Sin(_gaitPhase);
            float c = Mathf.Cos(_gaitPhase);
            float bob = Mathf.Abs(s) * (_role == ZombieRoleKind.MutantBoss ? 0.045f : 0.032f);

            // 挤压回弹 + 毒胖毒囊呼吸鼓胀
            float sq = squashTimer > 0f ? Mathf.Sin((squashTimer / 0.14f) * Mathf.PI) * 0.18f : 0f;
            float boomerPulse = _role == ZombieRoleKind.BioBoomer ? (1f + Mathf.Sin(_gaitPhase * 1.4f) * 0.065f) : 1f;
            float flipSign = _facingRight ? 1f : -1f;
            _bodyFlipRoot.localScale = new Vector3(
                flipSign * _baseScale * (boomerPulse + sq),
                _baseScale * (boomerPulse - sq * 0.65f),
                1f);

            float basePelvisY = (_role == ZombieRoleKind.MutantBoss ? 0.44f : 0.36f) + bob;
            _pelvisTr.localPosition = new Vector3(-_staggerKick * 0.06f, basePelvisY, 0f);

            // 1. 双腿交替迈步
            float strideDeg = _role == ZombieRoleKind.Runner ? 32f : (_role == ZombieRoleKind.MutantBoss ? 22f : 25f);
            if (_legFrontTr != null) _legFrontTr.localRotation = Quaternion.Euler(0f, 0f, s * strideDeg);
            if (_legBackTr != null) _legBackTr.localRotation = Quaternion.Euler(0f, 0f, -s * strideDeg);

            // 2. 躯干饥渴前倾 + 受击后仰硬直
            float leanDeg = (_role == ZombieRoleKind.Runner ? -16f : -9f) + c * 3.5f + _staggerKick * 18f;
            if (_torsoTr != null) _torsoTr.localRotation = Quaternion.Euler(0f, 0f, leanDeg);

            // 3. 头颅贪婪微晃
            if (_headTr != null)
            {
                float headDeg = Mathf.Sin(_gaitPhase * 1.0f + 0.6f) * 6.5f + (attacking ? -8f : 0f) + _staggerKick * 12f;
                _headTr.localRotation = Quaternion.Euler(0f, 0f, headDeg);
            }

            // 4. 双臂动作（Boss 蓄力高举巨锤砸地 vs 近身扑抓 vs 贪婪前伸摇摆）
            if (_role == ZombieRoleKind.MutantBoss && bossSlamTelegraph01 > 0.001f)
            {
                // 0 -> 0.78 蓄力高举工字钢巨锤过头顶，0.78 -> 1.0 猛力砸向地面靶心！
                float hammerAngle = bossSlamTelegraph01 < 0.78f
                    ? Mathf.Lerp(15f, 92f, bossSlamTelegraph01 / 0.78f)
                    : Mathf.Lerp(92f, -52f, (bossSlamTelegraph01 - 0.78f) / 0.22f);
                if (_armFrontTr != null) _armFrontTr.localRotation = Quaternion.Euler(0f, 0f, hammerAngle);
                if (_armBackTr != null) _armBackTr.localRotation = Quaternion.Euler(0f, 0f, hammerAngle * 0.55f);
            }
            else if (attacking)
            {
                float slash = Mathf.Sin(_gaitPhase * 2.2f);
                if (_armFrontTr != null) _armFrontTr.localRotation = Quaternion.Euler(0f, 0f, 28f + slash * 36f);
                if (_armBackTr != null) _armBackTr.localRotation = Quaternion.Euler(0f, 0f, 34f - slash * 30f);
            }
            else
            {
                float reachBase = _role == ZombieRoleKind.Runner ? 38f : (_role == ZombieRoleKind.RiotArmored ? 18f : 30f);
                if (_armFrontTr != null) _armFrontTr.localRotation = Quaternion.Euler(0f, 0f, reachBase - s * 16f);
                if (_armBackTr != null) _armBackTr.localRotation = Quaternion.Euler(0f, 0f, reachBase + 10f + s * 14f);
            }

            // 5. 保黑边材质受击闪白 / 急冻冰晶染色（仅状态变化时提交 MPB，零额外开销！）
            ApplyFlashMpb(hitFlashTimer, frozen);
        }

        void TickVisual3DAtlas(
            float dt,
            Vector2 vel,
            float speed,
            bool attacking,
            float bossSlamTelegraph01,
            float hitFlashTimer,
            bool frozen,
            float squashTimer)
        {
            // 1. 真实 8 方向平滑量化（绝不镜像 flipX，保持全城统一的左上暖光高光！）
            if (speed > 0.06f)
            {
                _smoothDir = Vector2.Lerp(_smoothDir, vel / speed, Mathf.Clamp01(dt * 14f));
                if (_smoothDir.sqrMagnitude > 0.01f)
                {
                    float deg = Mathf.Atan2(_smoothDir.y, _smoothDir.x) * Mathf.Rad2Deg;
                    if (deg < 0f) deg += 360f;
                    _dirIdx = Mathf.FloorToInt((deg + 22.5f) / 45f) & 7;
                }
            }

            // 2. 多动作状态机：Boss蓄力砸锤(6..9) > 受击后仰(10) > 近身扑撕(6..9) > 真实屈膝步态(0..5)
            int frameIdx;
            if (IsBossRole(_role) && bossSlamTelegraph01 > 0.001f)
            {
                frameIdx = bossSlamTelegraph01 < 0.36f ? 6
                         : (bossSlamTelegraph01 < 0.74f ? 7
                         : (bossSlamTelegraph01 < 0.90f ? 8 : 9));
            }
            else if (_staggerKick > 0.36f)
            {
                frameIdx = 10;
            }
            else if (attacking)
            {
                if (!frozen) _attackAnimTime += dt * (_role == ZombieRoleKind.Runner ? 12.5f : 9.8f);
                frameIdx = AtlasWalkFrames + (Mathf.FloorToInt(_attackAnimTime) % AtlasAttackFrames);
            }
            else
            {
                _attackAnimTime = 0f;
                if (!frozen)
                {
                    float fps = _role == ZombieRoleKind.Runner ? 13.5f
                              : (IsBossRole(_role) ? 7.2f
                              : (_role == ZombieRoleKind.RiotArmored || _role == ZombieRoleKind.HazmatElite ? 7.8f : 9.2f));
                    _gaitPhase += dt * fps * Mathf.Clamp(speed * 0.95f + 0.32f, 0.45f, 1.80f);
                }
                frameIdx = ((int)Mathf.Floor(_gaitPhase)) % AtlasWalkFrames;
                if (frameIdx < 0) frameIdx += AtlasWalkFrames;
            }

            int spriteIdx = _dirIdx * AtlasFramesPerDir + frameIdx;
            if (spriteIdx != _lastAtlasSpriteIdx && _atlasRenderer != null)
            {
                _lastAtlasSpriteIdx = spriteIdx;
                _atlasRenderer.sprite = _atlasFrames[spriteIdx];
            }

            // 3. 受击挤压回弹 + 毒胖酸囊呼吸脉动（保持 +X 永远为正，绝不镜像）
            float sq = squashTimer > 0f ? Mathf.Sin((squashTimer / 0.14f) * Mathf.PI) * 0.16f : 0f;
            float boomerPulse = _role == ZombieRoleKind.BioBoomer ? (1f + Mathf.Sin(_gaitPhase * 1.3f) * 0.055f) : 1f;
            _bodyFlipRoot.localScale = new Vector3(
                _baseScale * (boomerPulse + sq),
                _baseScale * (boomerPulse - sq * 0.62f),
                1f);
            _bodyFlipRoot.localPosition = new Vector3(-_smoothDir.x * _staggerKick * 0.05f, 0f, 0f);

            // 4. 保黑边受击闪白 / 冰冻着色
            ApplyFlashMpb(hitFlashTimer, frozen);
        }

        void ApplyFlashMpb(float hitFlashTimer, bool frozen)
        {
            float flashCode = hitFlashTimer > 0.055f ? 3f : (hitFlashTimer > 0f ? 2f : (frozen ? 1f : 0f));
            if (!Mathf.Approximately(flashCode, _lastFlashCode))
            {
                _lastFlashCode = flashCode;
                Color fc = flashCode > 2.5f
                    ? new Color(1f, 0.86f, 0.64f, 0.88f)
                    : (flashCode > 1.5f
                        ? new Color(1f, 0.22f, 0.20f, 0.84f)
                        : (flashCode > 0.5f ? new Color(0.38f, 0.94f, 1f, 0.62f) : new Color(1f, 1f, 1f, 0f)));
                for (int i = 0; i < _partRenderers.Count; i++)
                {
                    SpriteRenderer r = _partRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor("_FlashColor", fc);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }

        public void TickRagdoll(float dt, float fadeAlpha, float airHeight = 0f, float spinDir = 1f)
        {
            // 3D 图集模式切入第 11 帧（立体滞空四肢大字甩开姿态！）+ 空中翻滚，彻底终结扁纸片转盘！
            if (_use3DAtlas && _atlasRenderer != null)
            {
                int tumbleIdx = _dirIdx * AtlasFramesPerDir + 11;
                if (tumbleIdx != _lastAtlasSpriteIdx)
                {
                    _lastAtlasSpriteIdx = tumbleIdx;
                    _atlasRenderer.sprite = _atlasFrames[tumbleIdx];
                }
            }

            // 仅让躯体在空中翻滚抬升，保留投影紧贴地面轨迹，彻底消除“漂浮剪纸感”！
            _bodyFlipRoot.localPosition = new Vector3(0f, Mathf.Max(0f, airHeight), 0f);
            _bodyFlipRoot.Rotate(0f, 0f, 560f * spinDir * dt);
            if (_armFrontTr != null) _armFrontTr.Rotate(0f, 0f, 720f * dt);
            if (_legFrontTr != null) _legFrontTr.Rotate(0f, 0f, -640f * dt);

            if (_castShadowMr != null)
            {
                if (!_castShadowMr.gameObject.activeSelf) _castShadowMr.gameObject.SetActive(true);
                float hNorm = Mathf.Clamp01(airHeight / 2.2f);
                float shScale = Mathf.Lerp(1.0f, 0.46f, hNorm) * Mathf.Lerp(0.45f, 1f, fadeAlpha);
                _castShadowMr.transform.localScale = new Vector3(shScale, shScale, 1f);
                _castShadowMr.transform.localPosition = new Vector3(0.10f + airHeight * 0.14f, -0.02f, 0f);
            }

            if (fadeAlpha < 0.99f)
            {
                for (int i = 0; i < _partRenderers.Count; i++)
                {
                    if (_partRenderers[i] != null)
                    {
                        Color c = _partRenderers[i].color;
                        _partRenderers[i].color = new Color(c.r, c.g, c.b, fadeAlpha);
                    }
                }
            }
        }

        public void HideCastShadow()
        {
            if (_castShadowMr != null)
                _castShadowMr.gameObject.SetActive(false);
        }

        static void EnsureSharedMaterial()
        {
            if (_sharedComicSpriteMat == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/MoriComicSpriteLit")
                         ?? Shader.Find("Mori/ComicSpriteLit")
                         ?? Shader.Find("Sprites/Default");
                _sharedComicSpriteMat = new Material(sh)
                {
                    name = "SharedZombieComicSpriteMat",
                    hideFlags = HideFlags.DontUnloadUnusedAsset,
                };
                if (_sharedComicSpriteMat.HasProperty("_DayLift"))
                    _sharedComicSpriteMat.SetFloat("_DayLift", 0.28f);
                if (_sharedComicSpriteMat.HasProperty("_InkBoost"))
                    _sharedComicSpriteMat.SetFloat("_InkBoost", 0.60f);
            }
            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();
        }

        static bool IsBossRole(ZombieRoleKind role) =>
            role == ZombieRoleKind.MutantBoss
            || role == ZombieRoleKind.ArmoredMechBoss
            || role == ZombieRoleKind.BossButcher
            || role == ZombieRoleKind.BossBio;

        static bool HasDedicatedAtlas(ZombieRoleKind role)
        {
            if (role == ZombieRoleKind.AcidSpitter) return ForestArt.Tex("ZombieAtlases/zombie_spitter_8dir_atlas") != null;
            if (role == ZombieRoleKind.FuryCharger) return ForestArt.Tex("ZombieAtlases/zombie_charger_8dir_atlas") != null;
            if (role == ZombieRoleKind.ArmoredMechBoss) return ForestArt.Tex("ZombieAtlases/zombie_boss_mech_8dir_atlas") != null;
            if (role == ZombieRoleKind.BossButcher) return ForestArt.Tex("ZombieAtlases/zombie_boss_butcher_8dir_atlas") != null;
            if (role == ZombieRoleKind.BossBio) return ForestArt.Tex("ZombieAtlases/zombie_boss_bio_8dir_atlas") != null;
            if (role == ZombieRoleKind.PyroFirefighter) return ForestArt.Tex("ZombieAtlases/zombie_pyro_8dir_atlas") != null;
            if (role == ZombieRoleKind.HazmatElite) return ForestArt.Tex("ZombieAtlases/zombie_hazmat_elite_8dir_atlas") != null;
            return true;
        }

        public static Sprite[] Load3DAtlasFrames(ZombieRoleKind role) => TryLoad3DAtlasFrames(role);

        static Sprite[] TryLoad3DAtlasFrames(ZombieRoleKind role)
        {
            if (AtlasFrameCache.TryGetValue(role, out Sprite[] cached) && cached != null && cached.Length > 0 && cached[0] != null)
                return cached;
            if (AtlasMissingCache.Contains(role))
                return null;

            string atlasKey;
            float orthoPad;
            float targetWorldHeight;
            switch (role)
            {
                case ZombieRoleKind.Runner:
                    atlasKey = "ZombieAtlases/zombie_runner_8dir_atlas";
                    orthoPad = 1.44f;
                    targetWorldHeight = 0.94f;
                    break;
                case ZombieRoleKind.RiotArmored:
                    atlasKey = "ZombieAtlases/zombie_riot_8dir_atlas";
                    orthoPad = 1.40f;
                    targetWorldHeight = 1.04f;
                    break;
                case ZombieRoleKind.BioBoomer:
                    atlasKey = "ZombieAtlases/zombie_boomer_8dir_atlas";
                    orthoPad = 1.46f;
                    targetWorldHeight = 1.08f;
                    break;
                case ZombieRoleKind.AcidSpitter:
                    atlasKey = ForestArt.Tex("ZombieAtlases/zombie_spitter_8dir_atlas") != null
                        ? "ZombieAtlases/zombie_spitter_8dir_atlas"
                        : "ZombieAtlases/zombie_runner_8dir_atlas";
                    orthoPad = 1.42f;
                    targetWorldHeight = 0.96f;
                    break;
                case ZombieRoleKind.FuryCharger:
                    atlasKey = ForestArt.Tex("ZombieAtlases/zombie_charger_8dir_atlas") != null
                        ? "ZombieAtlases/zombie_charger_8dir_atlas"
                        : "ZombieAtlases/zombie_riot_8dir_atlas";
                    orthoPad = 1.48f;
                    targetWorldHeight = 1.15f;
                    break;
                case ZombieRoleKind.ArmoredMechBoss:
                    atlasKey = ForestArt.Tex("ZombieAtlases/zombie_boss_mech_8dir_atlas") != null
                        ? "ZombieAtlases/zombie_boss_mech_8dir_atlas"
                        : "ZombieAtlases/zombie_boss_8dir_atlas";
                    orthoPad = 1.78f;
                    targetWorldHeight = 1.54f;
                    break;
                case ZombieRoleKind.BossButcher:
                    atlasKey = ForestArt.Tex("ZombieAtlases/zombie_boss_butcher_8dir_atlas") != null
                        ? "ZombieAtlases/zombie_boss_butcher_8dir_atlas"
                        : "ZombieAtlases/zombie_boss_8dir_atlas";
                    orthoPad = 1.76f;
                    targetWorldHeight = 1.50f;
                    break;
                case ZombieRoleKind.BossBio:
                    atlasKey = ForestArt.Tex("ZombieAtlases/zombie_boss_bio_8dir_atlas") != null
                        ? "ZombieAtlases/zombie_boss_bio_8dir_atlas"
                        : "ZombieAtlases/zombie_boss_8dir_atlas";
                    orthoPad = 1.78f;
                    targetWorldHeight = 1.54f;
                    break;
                case ZombieRoleKind.PyroFirefighter:
                    atlasKey = ForestArt.Tex("ZombieAtlases/zombie_pyro_8dir_atlas") != null
                        ? "ZombieAtlases/zombie_pyro_8dir_atlas"
                        : "ZombieAtlases/zombie_riot_8dir_atlas";
                    orthoPad = 1.44f;
                    targetWorldHeight = 1.04f;
                    break;
                case ZombieRoleKind.HazmatElite:
                    atlasKey = ForestArt.Tex("ZombieAtlases/zombie_hazmat_elite_8dir_atlas") != null
                        ? "ZombieAtlases/zombie_hazmat_elite_8dir_atlas"
                        : "ZombieAtlases/zombie_riot_8dir_atlas";
                    orthoPad = 1.46f;
                    targetWorldHeight = 1.10f;
                    break;
                case ZombieRoleKind.MutantBoss:
                    atlasKey = "ZombieAtlases/zombie_boss_8dir_atlas";
                    orthoPad = 1.74f;
                    targetWorldHeight = 1.46f;
                    break;
                default:
                    atlasKey = "ZombieAtlases/zombie_shambler_8dir_atlas";
                    orthoPad = 1.38f;
                    targetWorldHeight = 0.96f;
                    break;
            }

            Texture2D tex = ForestArt.Tex(atlasKey);
            if (tex == null || tex.width < AtlasSize || tex.height < AtlasSize)
            {
                AtlasMissingCache.Add(role);
                return null;
            }

            // 按 Blender 30° 俯视正交相机精确推导脚底锚点（与投影严丝合缝咬合！）和统一像素密度
            float pivotY = 0.5f - (0.48f * 0.8660254f) / orthoPad;
            float ppu = (AtlasCellSize * 0.8660254f / orthoPad) / targetWorldHeight;
            var pivot = new Vector2(0.5f, Mathf.Clamp(pivotY, 0.08f, 0.40f));

            int total = 8 * AtlasFramesPerDir;
            var frames = new Sprite[total];
            for (int i = 0; i < total; i++)
            {
                int col = i % AtlasGridCols;
                int rowFromTop = i / AtlasGridCols;
                float x0 = col * AtlasCellSize;
                float y0 = AtlasSize - (rowFromTop + 1) * AtlasCellSize;
                var sp = Sprite.Create(
                    tex,
                    new Rect(x0, y0, AtlasCellSize, AtlasCellSize),
                    pivot,
                    ppu,
                    0,
                    SpriteMeshType.FullRect);
                sp.name = role + "_f" + i;
                sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                frames[i] = sp;
            }

            AtlasFrameCache[role] = frames;
            return frames;
        }

        static Sprite LoadPivotSprite(string key, float pivotX, float pivotY, float ppu)
        {
            var ck = new PivotSpriteKey(key, pivotX, pivotY, ppu);
            if (SpriteCache.TryGetValue(ck, out Sprite cached) && cached != null)
                return cached;

            Texture2D tex = ForestArt.Tex(key);
            if (tex == null)
                return ForestArt.Get("zombie_0", () => ForestPlaceholderArt.Survivor(8));

            var sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(pivotX, pivotY),
                ppu,
                0,
                SpriteMeshType.FullRect);
            sp.name = key + "_piv";
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            SpriteCache[ck] = sp;
            return sp;
        }
    }
}
