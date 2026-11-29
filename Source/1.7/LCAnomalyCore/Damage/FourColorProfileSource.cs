using System;
using System.Collections.Generic;
using System.Linq;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Defs;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Damage
{
    /// <summary>四色配置来源。</summary>
    public enum FourColorProfileSource
    {
        None,
        Authored,
        DefaultTable,
        AutoInferred,
        UserOverride
    }
}
