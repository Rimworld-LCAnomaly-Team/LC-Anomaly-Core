using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.Defs
{
    /// <summary>
    /// Def-driven 默认四色抗性与危险等级映射表（无硬 DLC 依赖）。
    /// </summary>
    public class FourColorDefaultsDef : Def
    {
        public bool enabled = true;
        public List<FourColorRaceCategoryDefault> raceCategories = new List<FourColorRaceCategoryDefault>();
        public List<FourColorApparelDefault> apparelEntries = new List<FourColorApparelDefault>();
    }
}
