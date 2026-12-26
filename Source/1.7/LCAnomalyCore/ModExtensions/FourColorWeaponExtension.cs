using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.ModExtensions
{
    /// <summary>表示 <c>FourColorWeaponExtension</c> 类型。</summary>
    public class FourColorWeaponExtension : DefModExtension
    {
        /// <summary>表示 <c>damageType</c>。</summary>
        public FourColorDamageType damageType;
        /// <summary>可选的第二四色伤害类型（如圣宣的白/黑双伤）。</summary>
        public FourColorDamageType secondaryDamageType = FourColorDamageType.None;
        /// <summary>表示 <c>riskLevel</c>。</summary>
        public LCRiskLevel riskLevel = LCRiskLevel.ZAYIN;
        /// <summary>表示 <c>damageMultiplier</c>。</summary>
        public float damageMultiplier = 1f;
        /// <summary>若为 true，则该武器攻击无视掩体、天气与精度惩罚，必定命中目标。</summary>
        public bool guaranteedHit = false;
        public bool preventDepartmentHealing;
        public bool requireAllVirtues;
    }
}
