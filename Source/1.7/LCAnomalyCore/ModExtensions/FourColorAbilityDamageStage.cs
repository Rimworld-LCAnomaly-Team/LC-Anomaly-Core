using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.ModExtensions
{
    /// <summary>描述 E.G.O 主动技能的单个伤害阶段，用于在信息面板精确展示总伤害与分段明细。</summary>
    public class FourColorAbilityDamageStage
    {
        /// <summary>在 AbilityDef 的 CompProperties 上反射读取的 FloatRange 或 float 字段名；为空时使用 fallbackRange。</summary>
        public string fieldName;
        /// <summary>该阶段在一轮技能释放中命中的次数。</summary>
        public int hitCount = 1;
        /// <summary>相对字段数值的倍率修正（例如斩击后续段 1.12 倍）。</summary>
        public float damageFactor = 1f;
        /// <summary>当 fieldName 未指定时直接使用的回退伤害范围。</summary>
        public FloatRange fallbackRange = FloatRange.Zero;
        /// <summary>是否按核心最大生命百分比（蓝伤/苍白机制）显示。</summary>
        public bool isPercent = false;
        /// <summary>可选阶段标签翻译键或文本。</summary>
        public string labelKey;
    }
}
