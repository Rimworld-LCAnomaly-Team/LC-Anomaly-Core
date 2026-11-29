using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.ModExtensions
{
    /// <summary>表示 <c>FourColorDamageExtension</c> 类型。</summary>
    public class FourColorDamageExtension : DefModExtension
    {
        /// <summary>表示 <c>damageType</c>。</summary>
        public FourColorDamageType damageType;
        /// <summary>表示 <c>riskLevel</c>。</summary>
        public LCRiskLevel riskLevel = LCRiskLevel.ZAYIN;
    }
}
