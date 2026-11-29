using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Patch;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>E.G.O / 四色风险等级（ZAYIN ~ ALEPH）专用信息面板属性。</summary>
    public class StatWorker_FourColorRiskLevel : StatWorker
    {
        public override bool ShouldShowFor(StatRequest req)
        {
            if (req.Empty || !(req.Def is ThingDef td))
            {
                return false;
            }

            if (td.IsApparel && FourColorOverrides.TryGetApparelProfile(td, out _))
            {
                return true;
            }

            if (td.IsWeapon && FourColorOverrides.TryGetWeaponProfile(td, out _))
            {
                return true;
            }

            if (req.Thing is Pawn)
            {
                return true;
            }

            return td.race != null && FourColorDisplayHelper.TryResolveEntityCategoryRiskLevel(td, out _);
        }

        public override float GetValueUnfinalized(StatRequest req, bool applyPostProcess = true)
        {
            return (float)ResolveRiskLevel(req);
        }

        public override string GetStatDrawEntryLabel(StatDef stat, float value, ToStringNumberSense numberSense, StatRequest optionalReq, bool finalized = true)
        {
            LCRiskLevel level = !optionalReq.Empty
                ? ResolveRiskLevel(optionalReq)
                : ClampRiskLevel(Mathf.RoundToInt(value));
            return FourColorDisplayHelper.FormatColoredRiskLevel(level);
        }

        public override string ValueToString(float val, bool finalized, ToStringNumberSense numberSense = ToStringNumberSense.Absolute)
        {
            return FourColorDisplayHelper.FormatColoredRiskLevel(ClampRiskLevel(Mathf.RoundToInt(val)));
        }

        public override string GetExplanationUnfinalized(StatRequest req, ToStringNumberSense numberSense)
        {
            if (req.Empty || !(req.Def is ThingDef td))
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            if (td.IsApparel && FourColorOverrides.TryGetApparelProfile(td, out FourColorOverrides.ResolvedApparelProfile ap))
            {
                sb.AppendLine("LC_Stat_RiskLevel".Translate(ap.riskLevel.ToString()));
                if (EgoRequirementUtility.TryGetRequiredEmployeeLevel(td, out EPawnLevel reqLvl, out _))
                {
                    sb.AppendLine("LC_Stat_EgoRequiredGrade".Translate(reqLvl.ToString()));
                }
                sb.AppendLine("LC_Stat_RiskLevelSuppressedNote".Translate());
                sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(ap.source)));
            }
            else if (td.IsWeapon && FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                sb.AppendLine("LC_Stat_RiskLevel".Translate(wp.riskLevel.ToString()));
                if (EgoRequirementUtility.TryGetRequiredEmployeeLevel(td, out EPawnLevel reqLvl, out _))
                {
                    sb.AppendLine("LC_Stat_EgoRequiredGrade".Translate(reqLvl.ToString()));
                }
                sb.AppendLine("LC_Stat_RiskLevelSuppressedNote".Translate());
                sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(wp.source)));
            }
            else if (req.Thing is Pawn pawn)
            {
                FourColorDisplayHelper.GetPawnDisplayRiskLevel(pawn, out LCRiskLevel armorLevel, out bool hasEntityCat, out LCRiskLevel entityLevel);
                bool hasWornArmor = FourColorDisplayHelper.HasWornFourColorArmor(pawn);
                if (hasEntityCat)
                {
                    sb.AppendLine("LC_Stat_PawnEntityRiskLevel".Translate(entityLevel.ToString()));
                }
                if (!hasEntityCat || hasWornArmor)
                {
                    sb.AppendLine("LC_Stat_PawnArmorRiskLevel".Translate(armorLevel.ToString()));
                }
                FourColorOverrides.ResolvedRaceProfile raceProfile = FourColorOverrides.GetRaceProfile(td);
                sb.AppendLine("LC_Stat_PawnTargetKind".Translate(FourColorDisplayHelper.FormatTargetKind(raceProfile.targetKind)));
                sb.AppendLine("LC_Stat_PawnMentalSusceptible".Translate(DamageUtils.CanTakeMentalDamage(pawn) ? "Yes".Translate() : "No".Translate()));
                sb.AppendLine("LC_Stat_RiskLevelSuppressedNote".Translate());
                sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(raceProfile.source)));
            }
            else if (td.race != null && FourColorDisplayHelper.TryResolveEntityCategoryRiskLevel(td, out LCRiskLevel raceEntityLevel))
            {
                FourColorOverrides.ResolvedRaceProfile raceProfile = FourColorOverrides.GetRaceProfile(td);
                sb.AppendLine("LC_Stat_PawnEntityRiskLevel".Translate(raceEntityLevel.ToString()));
                sb.AppendLine("LC_Stat_PawnTargetKind".Translate(FourColorDisplayHelper.FormatTargetKind(raceProfile.targetKind)));
                sb.AppendLine("LC_Stat_RiskLevelSuppressedNote".Translate());
            }

            return sb.ToString().TrimEndNewlines();
        }

        public override string GetExplanationFinalizePart(StatRequest req, ToStringNumberSense numberSense, float finalVal)
        {
            LCRiskLevel level = !req.Empty
                ? ResolveRiskLevel(req)
                : ClampRiskLevel(Mathf.RoundToInt(finalVal));
            return "LC_Stat_FinalRiskLevel".Translate(level.ToString());
        }

        private static LCRiskLevel ResolveRiskLevel(StatRequest req)
        {
            if (req.Def is ThingDef td)
            {
                if (td.IsApparel && FourColorOverrides.TryGetApparelProfile(td, out FourColorOverrides.ResolvedApparelProfile ap))
                {
                    return ap.riskLevel;
                }

                if (td.IsWeapon && FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
                {
                    return wp.riskLevel;
                }

                if (req.Thing is Pawn pawn)
                {
                    return FourColorDisplayHelper.GetPawnDisplayRiskLevel(pawn, out _, out _, out _);
                }

                if (FourColorDisplayHelper.TryResolveEntityCategoryRiskLevel(td, out LCRiskLevel entityLevel))
                {
                    return entityLevel;
                }
            }

            return LCRiskLevel.ZAYIN;
        }

        private static LCRiskLevel ClampRiskLevel(int raw)
        {
            if (raw < (int)LCRiskLevel.ZAYIN) return LCRiskLevel.ZAYIN;
            if (raw > (int)LCRiskLevel.ALEPH) return LCRiskLevel.ALEPH;
            return (LCRiskLevel)raw;
        }
    }
}
