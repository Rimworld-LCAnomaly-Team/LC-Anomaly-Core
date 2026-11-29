using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Interface;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Util
{
    /// <summary>
    /// 研究质量枚举
    /// </summary>
    public enum LC_StudyResult
    {
        /// <summary>
        /// 良好
        /// </summary>
        Good,

        /// <summary>
        /// 一般
        /// </summary>
        Normal,

        /// <summary>
        /// 差
        /// </summary>
        Bad
    }
}
