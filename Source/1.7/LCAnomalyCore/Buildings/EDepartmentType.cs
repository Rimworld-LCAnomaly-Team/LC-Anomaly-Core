using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Buildings
{
    /// <summary>
    /// 部门类型枚举
    /// </summary>
    public enum EDepartmentType
    {
        /// <summary>
        /// null
        /// </summary>
        Null = 0,
        /// <summary>
        /// 控制部
        /// </summary>
        ControlTeam = 1,
        /// <summary>
        /// 情报部
        /// </summary>
        InformationTeam,
        /// <summary>
        /// 培训部
        /// </summary>
        TrainingTeam,
        /// <summary>
        /// 安保部
        /// </summary>
        SafetyTeam,
        /// <summary>
        /// 中央本部
        /// </summary>
        CentralCommandTeam,
        /// <summary>
        /// 福利部
        /// </summary>
        WelfareTeam,
        /// <summary>
        /// 惩戒部
        /// </summary>
        DisciplinaryTeam,
        /// <summary>
        /// 记录部
        /// </summary>
        RecordTeam,
        /// <summary>
        /// 研发部
        /// </summary>
        ExtractionTeam,
        /// <summary>
        /// 构筑部
        /// </summary>
        ArchitectureTeam
    }
}
