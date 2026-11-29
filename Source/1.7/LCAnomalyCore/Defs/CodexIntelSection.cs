using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using LCAnomalyCore.Comp;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Defs
{
    /// <summary>脑叶图鉴可渐进解锁的情报模块位掩码。</summary>
    [Flags]
    public enum CodexIntelSection
    {
        None = 0,
        BasicInfo = 1,
        WorkPreferences = 2,
        ManagementTips = 4,
        EscapeCombat = 8,
        All = BasicInfo | WorkPreferences | ManagementTips | EscapeCombat
    }
}
