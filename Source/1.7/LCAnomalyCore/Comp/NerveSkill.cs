using RimWorld;
using System.Collections.Generic;
using System.Text;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>表示 <c>NerveSkill</c> 类型。</summary>
    public struct NerveSkill : IExposable
    {
        /// <summary>表示 <c>def</c>。</summary>
        public SkillDef def;
        /// <summary>表示 <c>level</c>。</summary>
        public int level;

        /// <summary>执行 <c>ExposeData</c> 定义的操作。</summary>
        public void ExposeData()
        {
            Scribe_Defs.Look<SkillDef>(ref def, "def");
            Scribe_Values.Look<int>(ref level, "level");
        }
    }
}
