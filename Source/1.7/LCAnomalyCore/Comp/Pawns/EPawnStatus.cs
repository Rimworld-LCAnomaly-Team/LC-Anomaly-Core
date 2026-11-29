using LCAnomalyCore.Buildings;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Singleton;
using LCAnomalyCore.Util;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Comp.Pawns
{
    /// <summary>
    /// LC员工基本属性类型
    /// </summary>
    public enum EPawnStatus
    {
        /// <summary>
        /// 勇气
        /// </summary>
        Fortitude = 0,

        /// <summary>
        /// 谨慎
        /// </summary>
        Prudence,

        /// <summary>
        /// 自律
        /// </summary>
        Temperance,

        /// <summary>
        /// 正义
        /// </summary>
        Justice
    }
}
