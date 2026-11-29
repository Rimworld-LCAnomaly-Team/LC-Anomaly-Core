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
    /// <summary>用户自定义的护甲四色覆写记录。</summary>
    public class FourColorApparelOverride : IExposable
    {
        public string defName;
        public bool enabled = true;
        public LCRiskLevel riskLevel = LCRiskLevel.TETH;
        public float red = 1f;
        public float white = 1f;
        public float black = 1f;
        public float pale = 1f;

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref riskLevel, "riskLevel", LCRiskLevel.TETH);
            Scribe_Values.Look(ref red, "red", 1f);
            Scribe_Values.Look(ref white, "white", 1f);
            Scribe_Values.Look(ref black, "black", 1f);
            Scribe_Values.Look(ref pale, "pale", 1f);
        }
    }
}
