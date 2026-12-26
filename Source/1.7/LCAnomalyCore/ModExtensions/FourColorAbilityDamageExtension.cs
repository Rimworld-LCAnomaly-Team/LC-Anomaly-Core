using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.ModExtensions
{
    /// <summary>附加于 AbilityDef 的扩展，声明多段命中次数或专属四色伤害类型。</summary>
    public class FourColorAbilityDamageExtension : DefModExtension
    {
        /// <summary>技能主四色伤害类型；为 None 时继承所属 E.G.O 武器。</summary>
        public FourColorDamageType damageType = FourColorDamageType.None;
        /// <summary>可选第二四色伤害类型（如圣宣死蝶哀歌的白/黑双伤）。</summary>
        public FourColorDamageType secondaryDamageType = FourColorDamageType.None;
        /// <summary>结构化的技能多段伤害清单。</summary>
        public List<FourColorAbilityDamageStage> stages;
        /// <summary>多色或随机伤害的本地化说明，避免面板将其误标为单色。</summary>
        public string damageTypeLabelKey;
    }
}
