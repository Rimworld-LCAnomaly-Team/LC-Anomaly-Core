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
    /// <summary>四色单通道抗性通用 StatWorker 基类（适用于 E.G.O 护甲、四色护甲及角色/异想体）。</summary>
    public abstract class StatWorker_FourColorResistanceBase : StatWorker
    {
        protected abstract FourColorDamageType DamageType { get; }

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

            return req.Thing is Pawn || td.race != null;
        }

        public override float GetValueUnfinalized(StatRequest req, bool applyPostProcess = true)
        {
            if (req.Empty || !(req.Def is ThingDef td))
            {
                return 1f;
            }

            if (td.IsApparel && FourColorOverrides.TryGetApparelProfile(td, out FourColorOverrides.ResolvedApparelProfile ap))
            {
                float configured = ap.ResistanceFor(DamageType);
                Pawn wearer = req.HasThing ? (req.Thing as Apparel)?.Wearer : null;
                float baseRes = Mathf.Max(0f, td.GetModExtension<FourColorApparelExtension>()?.WornResistance(wearer, DamageType, configured) ?? configured);
                return req.HasThing
                    ? Mathf.Max(0f, FourColorOverrides.ApplyApparelQuality(baseRes, req.Thing, ap.isAuthoredEgo))
                    : baseRes;
            }

            if (req.Thing is Pawn pawn)
            {
                return FourColorDisplayHelper.ComputeEffectivePawnResistance(
                    pawn, DamageType, out _, out _, out _, out _, out _);
            }

            if (td.race != null)
            {
                return Mathf.Max(0f, FourColorOverrides.GetRaceResistance(td, DamageType));
            }

            return 1f;
        }

        public override string GetStatDrawEntryLabel(StatDef stat, float value, ToStringNumberSense numberSense, StatRequest optionalReq, bool finalized = true)
        {
            return FourColorDisplayHelper.FormatResistanceValue(value, DamageType);
        }

        public override string ValueToString(float val, bool finalized, ToStringNumberSense numberSense = ToStringNumberSense.Absolute)
        {
            return FourColorDisplayHelper.FormatResistanceValue(val, DamageType);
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
                float configured = ap.ResistanceFor(DamageType);
                Pawn wearer = req.HasThing ? (req.Thing as Apparel)?.Wearer : null;
                float baseRes = Mathf.Max(0f, td.GetModExtension<FourColorApparelExtension>()?.WornResistance(wearer, DamageType, configured) ?? configured);
                sb.AppendLine("LC_Stat_ApparelBaseResist".Translate(baseRes.ToString("0.##")));
                if (req.HasThing)
                {
                    float qualityFactor = FourColorOverrides.GetApparelQualityFactor(req.Thing, ap.isAuthoredEgo);
                    sb.AppendLine("LC_Stat_QualityFactor".Translate(qualityFactor.ToString("0.##")));
                }
                sb.AppendLine("LC_Stat_RiskLevel".Translate(ap.riskLevel.ToString()));
                sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(ap.source)));
            }
            else if (req.Thing is Pawn pawn)
            {
                FourColorOverrides.ResolvedRaceProfile raceProfile = FourColorOverrides.GetRaceProfile(td);
                FourColorDisplayHelper.ComputeEffectivePawnResistance(
                    pawn, DamageType,
                    out float raceOrDynResist,
                    out bool isDynamic,
                    out float apparelResist,
                    out string apparelLabel,
                    out LCRiskLevel armorLevel);

                bool hasEntityCat = FourColorDisplayHelper.TryResolveEntityCategoryRiskLevel(td, out LCRiskLevel entityLevel);
                bool hasWornArmor = FourColorDisplayHelper.HasWornFourColorArmor(pawn);

                sb.AppendLine("LC_Stat_PawnTargetKind".Translate(FourColorDisplayHelper.FormatTargetKind(raceProfile.targetKind)));
                if (hasEntityCat)
                {
                    sb.AppendLine("LC_Stat_PawnEntityRiskLevel".Translate(entityLevel.ToString()));
                }
                sb.AppendLine(isDynamic
                    ? "LC_Stat_PawnDynamicRaceResist".Translate(raceOrDynResist.ToString("0.##"))
                    : "LC_Stat_PawnRaceBaseResist".Translate(raceOrDynResist.ToString("0.##")));
                if (!hasEntityCat || hasWornArmor)
                {
                    sb.AppendLine("LC_Stat_PawnArmorResist".Translate(apparelResist.ToString("0.##"), apparelLabel));
                    sb.AppendLine("LC_Stat_PawnArmorRiskLevel".Translate(armorLevel.ToString()));
                }

                if (DamageType == FourColorDamageType.White || DamageType == FourColorDamageType.Black)
                {
                    sb.AppendLine("LC_Stat_PawnMentalSusceptible".Translate(DamageUtils.CanTakeMentalDamage(pawn) ? "Yes".Translate() : "No".Translate()));
                }

                sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(raceProfile.source)));
            }
            else if (td.race != null)
            {
                FourColorOverrides.ResolvedRaceProfile raceProfile = FourColorOverrides.GetRaceProfile(td);
                float raceRes = Mathf.Max(0f, raceProfile.ResistanceFor(DamageType));
                sb.AppendLine("LC_Stat_PawnTargetKind".Translate(FourColorDisplayHelper.FormatTargetKind(raceProfile.targetKind)));
                if (FourColorDisplayHelper.TryResolveEntityCategoryRiskLevel(td, out LCRiskLevel raceEntityLevel))
                {
                    sb.AppendLine("LC_Stat_PawnEntityRiskLevel".Translate(raceEntityLevel.ToString()));
                }
                sb.AppendLine("LC_Stat_PawnRaceBaseResist".Translate(raceRes.ToString("0.##")));
                sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(raceProfile.source)));
            }

            return sb.ToString().TrimEndNewlines();
        }

        public override string GetExplanationFinalizePart(StatRequest req, ToStringNumberSense numberSense, float finalVal)
        {
            FourColorResistanceTier tier = DamageUtils.ClassifyResistanceTier(finalVal);
            return "LC_Stat_FinalResistance".Translate(finalVal.ToString("0.##"), FourColorDisplayHelper.FormatResistanceTier(tier));
        }
    }
}
