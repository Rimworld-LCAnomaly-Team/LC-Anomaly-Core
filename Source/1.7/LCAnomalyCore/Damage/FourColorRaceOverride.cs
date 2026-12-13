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
    /// <summary>用户自定义的种族四色覆写记录。</summary>
    public class FourColorRaceOverride : IExposable
    {
        public string defName;
        public FourColorTargetKind targetKind = FourColorTargetKind.Default;
        public int hitRiskLevel; // 0 表示自动
        public float red = 1f;
        public float white = 1f;
        public float black = 1f;
        public float pale = 1f;

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref targetKind, "targetKind", FourColorTargetKind.Default);
            Scribe_Values.Look(ref hitRiskLevel, "hitRiskLevel", 0);
            if (hitRiskLevel is < 0 or > 5) hitRiskLevel = 0;
            Scribe_Values.Look(ref red, "red", 1f);
            Scribe_Values.Look(ref white, "white", 1f);
            Scribe_Values.Look(ref black, "black", 1f);
            Scribe_Values.Look(ref pale, "pale", 1f);
        }
    }
}
