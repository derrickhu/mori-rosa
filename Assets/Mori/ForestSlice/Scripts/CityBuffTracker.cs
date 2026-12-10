using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 沦陷都市局内统一状态/Buff/Debuff 标识符（新增任何主动技、信标、环境效果或阵营被动只需加枚举并注册元数据）。
    /// </summary>
    public enum CityBuffId
    {
        NitroBoost = 0,       // 氮气冲撞霸体加速
        SalvoOverdrive = 1,   // 全弹超载号角
        NanoShield = 2,       // 纳米快修免疫护盾
        TeslaStorm = 3,       // 3D 信标：高压磁暴电网
        GoldDozer = 4,        // 3D 信标：黄金无敌推土铲
        HellfireTrail = 5,    // 地狱火漂移火墙
        IronGuardBastion = 6, // 副驾铁卫团：驻圈铁壁免伤
        ToxicHazard = 7,      // 负面 Debuff：生化毒雾腐蚀
        OilSlick = 8,         // 负面 Debuff：机油打滑减速
        OrbOverdrive = 9,     // 连续吃信标超载连击
        SideSawBoost = 10,    // 公路射门：双侧旋转电锯强化
    }

    public sealed class CityBuffMeta
    {
        public CityBuffId id;
        public string shortName;
        public string desc;
        public string iconKey;
        public Color32 accentColor;
        public bool isDebuff;
    }

    public struct ActiveCityBuffView
    {
        public CityBuffId id;
        public string shortName;
        public string iconKey;
        public Color32 accentColor;
        public float remainingSec;
        public float maxSec;
        public int stacks;
        public bool isDebuff;
        public bool isTimed;
    }

    /// <summary>
    /// 统一局内 Buff / Debuff 状态追踪器：
    /// - 集中维护所有限时状态与环境持续状态，彻底消除零散计时器与“生效了却看不到状态图标”的黑盒问题；
    /// - 每次状态发生增删或持续性切换时置脏，通知 CityCombatStatSheet 按需重算（60FPS 零 GC）。
    /// </summary>
    public sealed class CityBuffTracker
    {
        static readonly CityBuffMeta[] Metas =
        {
            new CityBuffMeta { id = CityBuffId.NitroBoost,       shortName = "氮气", desc = "霸体无敌·极速冲撞",   iconKey = "ico_nitro",           accentColor = new Color32(255, 178, 46, 255),  isDebuff = false },
            new CityBuffMeta { id = CityBuffId.SalvoOverdrive,   shortName = "超载", desc = "全武器射速爆发+移速", iconKey = "ico_skill_overdrive", accentColor = new Color32(255, 118, 62, 255),  isDebuff = false },
            new CityBuffMeta { id = CityBuffId.NanoShield,       shortName = "护盾", desc = "纳米免疫护盾保护",     iconKey = "ico_skill_nanowrench",accentColor = new Color32(66, 232, 146, 255),  isDebuff = false },
            new CityBuffMeta { id = CityBuffId.TeslaStorm,       shortName = "磁暴", desc = "高压连锁闪电清潮",     iconKey = "orb_tesla_storm",     accentColor = new Color32(64, 232, 255, 255),  isDebuff = false },
            new CityBuffMeta { id = CityBuffId.GoldDozer,        shortName = "金铲", desc = "黄金推土铲无敌冲撞",   iconKey = "orb_gold_dozer",      accentColor = new Color32(255, 218, 56, 255),  isDebuff = false },
            new CityBuffMeta { id = CityBuffId.HellfireTrail,    shortName = "火墙", desc = "车尾灼烧火海",         iconKey = "orb_hellfire_trail",  accentColor = new Color32(255, 92, 38, 255),   isDebuff = false },
            new CityBuffMeta { id = CityBuffId.IronGuardBastion, shortName = "铁壁", desc = "副驾驻圈免伤生效",     iconKey = "ico_faction_iron",    accentColor = new Color32(92, 186, 255, 255),  isDebuff = false },
            new CityBuffMeta { id = CityBuffId.ToxicHazard,      shortName = "毒雾", desc = "生化毒雾持续损甲",     iconKey = "city_hazard_toxic",   accentColor = new Color32(126, 244, 72, 255),  isDebuff = true  },
            new CityBuffMeta { id = CityBuffId.OilSlick,         shortName = "打滑", desc = "机油路面减速失控",     iconKey = "city_hazard_oil",     accentColor = new Color32(198, 134, 255, 255), isDebuff = true  },
            new CityBuffMeta { id = CityBuffId.OrbOverdrive,     shortName = "狂飙", desc = "连续激活信标增威",     iconKey = "orb_ricochet_saw",    accentColor = new Color32(255, 196, 68, 255),  isDebuff = false },
            new CityBuffMeta { id = CityBuffId.SideSawBoost,     shortName = "电锯", desc = "双侧高速旋转电锯绞杀", iconKey = "mod_side_saw",        accentColor = new Color32(255, 212, 58, 255),  isDebuff = false },
        };

        struct Slot
        {
            public bool active;
            public bool isTimed;
            public float remaining;
            public float maxDur;
            public int stacks;
        }

        readonly Slot[] _slots = new Slot[11];
        public bool IsDirty { get; private set; }

        public static CityBuffMeta GetMeta(CityBuffId id) => Metas[(int)id];

        public void Reset()
        {
            for (int i = 0; i < _slots.Length; i++) _slots[i] = default;
            IsDirty = true;
        }

        public void ClearDirty() => IsDirty = false;

        public void SetTimed(CityBuffId id, float duration, int stacks = 1)
        {
            int idx = (int)id;
            bool wasActive = _slots[idx].active;
            int prevStacks = _slots[idx].stacks;
            if (duration <= 0.01f)
            {
                if (wasActive)
                {
                    _slots[idx] = default;
                    IsDirty = true;
                }
                return;
            }
            _slots[idx].active = true;
            _slots[idx].isTimed = true;
            _slots[idx].remaining = duration;
            _slots[idx].maxDur = Mathf.Max(duration, _slots[idx].maxDur);
            _slots[idx].stacks = Mathf.Max(1, stacks);
            if (!wasActive || prevStacks != _slots[idx].stacks) IsDirty = true;
        }

        public void SetCondition(CityBuffId id, bool active, int stacks = 1)
        {
            int idx = (int)id;
            if (_slots[idx].active == active && _slots[idx].stacks == stacks) return;
            _slots[idx].active = active;
            _slots[idx].isTimed = false;
            _slots[idx].remaining = active ? 1f : 0f;
            _slots[idx].maxDur = 1f;
            _slots[idx].stacks = active ? Mathf.Max(1, stacks) : 0;
            IsDirty = true;
        }

        public bool IsActive(CityBuffId id) => _slots[(int)id].active;

        public float Remaining(CityBuffId id) => _slots[(int)id].active ? _slots[(int)id].remaining : 0f;

        public int Stacks(CityBuffId id) => _slots[(int)id].active ? _slots[(int)id].stacks : 0;

        public void Tick(float dt)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].active || !_slots[i].isTimed) continue;
                _slots[i].remaining -= dt;
                if (_slots[i].remaining <= 0f)
                {
                    _slots[i] = default;
                    IsDirty = true;
                }
            }
        }

        public void FillActiveViews(List<ActiveCityBuffView> outList, int maxCount = 6)
        {
            outList.Clear();
            // 优先显示高危 Debuff 与核心爆发 Buff
            for (int pass = 0; pass < 2; pass++)
            {
                bool wantDebuff = (pass == 0);
                for (int i = 0; i < _slots.Length && outList.Count < maxCount; i++)
                {
                    if (!_slots[i].active) continue;
                    CityBuffMeta m = Metas[i];
                    if (m.isDebuff != wantDebuff) continue;
                    outList.Add(new ActiveCityBuffView
                    {
                        id = m.id,
                        shortName = m.shortName,
                        iconKey = m.iconKey,
                        accentColor = m.accentColor,
                        remainingSec = _slots[i].remaining,
                        maxSec = Mathf.Max(0.01f, _slots[i].maxDur),
                        stacks = _slots[i].stacks,
                        isDebuff = m.isDebuff,
                        isTimed = _slots[i].isTimed,
                    });
                }
            }
        }
    }
}
