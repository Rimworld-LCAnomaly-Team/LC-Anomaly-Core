using System;
using System.Collections.Generic;
using System.Linq;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace LCAnomalyCore.GameComponent
{
    /// <summary>
    /// 异想体提取深度档位。
    /// </summary>
    public enum LCExtractionTier
    {
        /// <summary>常规协议（ZAYIN / TETH / HE 均衡）</summary>
        Standard = 0,
        /// <summary>浅层共鸣（ZAYIN / TETH）</summary>
        Shallow = 1,
        /// <summary>中层共鸣（TETH / HE）</summary>
        Mid = 2,
        /// <summary>深层共鸣（HE / WAW）</summary>
        Deep = 3,
        /// <summary>深渊共振（WAW / 必含 ALEPH）</summary>
        Abyss = 4
    }
}
