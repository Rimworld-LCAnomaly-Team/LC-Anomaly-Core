using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.Defs
{
    /// <summary>按 defName 字符串映射的原版/DLC/三方护甲默认四色等级与抗性。</summary>
    public class FourColorApparelDefault
    {
        public string thingDef;
        public LCRiskLevel riskLevel = LCRiskLevel.TETH;
        public float red = 1f;
        public float white = 1f;
        public float black = 1f;
        public float pale = 1f;
    }
}
