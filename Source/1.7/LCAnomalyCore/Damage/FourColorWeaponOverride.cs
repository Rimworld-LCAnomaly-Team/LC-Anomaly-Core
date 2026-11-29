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
    /// <summary>用户自定义的武器四色覆写记录。</summary>
    public class FourColorWeaponOverride : IExposable
    {
        public string defName;
        public FourColorDamageType damageType = FourColorDamageType.None;
        public LCRiskLevel riskLevel = LCRiskLevel.ZAYIN;
        public float damageMultiplier = 1f;

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref damageType, "damageType", FourColorDamageType.None);
            Scribe_Values.Look(ref riskLevel, "riskLevel", LCRiskLevel.ZAYIN);
            Scribe_Values.Look(ref damageMultiplier, "damageMultiplier", 1f);
        }
    }
}
