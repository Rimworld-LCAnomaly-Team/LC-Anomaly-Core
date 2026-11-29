using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.Defs
{
    /// <summary>按种族分类提供的默认四色目标行为与承伤倍率。</summary>
    public class FourColorRaceCategoryDefault
    {
        public FourColorRaceCategory category = FourColorRaceCategory.Humanlike;
        public FourColorTargetKind targetKind = FourColorTargetKind.Default;
        public float red = 1f;
        public float white = 1f;
        public float black = 1f;
        public float pale = 1f;
    }
}
