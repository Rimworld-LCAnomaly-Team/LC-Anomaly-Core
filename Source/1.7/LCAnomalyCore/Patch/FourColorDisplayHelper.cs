using System;
using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Damage;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Interface;
using LCAnomalyCore.Misc;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    internal static class FourColorDisplayHelper
    {
        public static string FormatSource(FourColorProfileSource source)
        {
            switch (source)
            {
                case FourColorProfileSource.Authored: return "LC_FourColorSource_Authored".Translate();
                case FourColorProfileSource.DefaultTable: return "LC_FourColorSource_DefaultTable".Translate();
                case FourColorProfileSource.AutoInferred: return "LC_FourColorSource_AutoInferred".Translate();
                case FourColorProfileSource.UserOverride: return "LC_FourColorSource_UserOverride".Translate();
                default: return "LC_FourColorSource_None".Translate();
            }
        }

        public static string FormatDamageType(FourColorDamageType damageType)
        {
            switch (damageType)
            {
                case FourColorDamageType.Red: return "LC_DamageType_Red".Translate();
                case FourColorDamageType.White: return "LC_DamageType_White".Translate();
                case FourColorDamageType.Black: return "LC_DamageType_Black".Translate();
                case FourColorDamageType.Pale: return "LC_DamageType_Pale".Translate();
                default: return "LC_DamageType_None".Translate();
            }
        }

        public static string FormatTargetKind(FourColorTargetKind kind)
        {
            switch (kind)
            {
                case FourColorTargetKind.Employee: return "LC_TargetKind_Employee".Translate();
                case FourColorTargetKind.Abnormality: return "LC_TargetKind_Abnormality".Translate();
                default: return "LC_TargetKind_Default".Translate();
            }
        }

        public static string GetDamageTypeHex(FourColorDamageType damageType)
        {
            switch (damageType)
            {
                case FourColorDamageType.Red: return "#F24747";
                case FourColorDamageType.White: return "#F8F3D0";
                case FourColorDamageType.Black: return "#B866F5";
                case FourColorDamageType.Pale: return "#66E6F2";
                default: return "#D0D0D0";
            }
        }

        public static string GetRiskLevelHex(LCRiskLevel level)
        {
            switch (level)
            {
                case LCRiskLevel.ZAYIN: return "#5CE65C";
                case LCRiskLevel.TETH: return "#4DA6FF";
                case LCRiskLevel.HE: return "#FFD23F";
                case LCRiskLevel.WAW: return "#C47DFF";
                case LCRiskLevel.ALEPH: return "#FF4747";
                default: return "#D0D0D0";
            }
        }

        public static string FormatColoredDamageType(FourColorDamageType damageType)
        {
            string label = FormatDamageType(damageType);
            if (damageType == FourColorDamageType.None)
            {
                return label;
            }

            return $"<color={GetDamageTypeHex(damageType)}>{label}</color>";
        }

        public static string FormatColoredWeaponDamageTypes(FourColorDamageType primary, FourColorDamageType secondary)
        {
            if (secondary != FourColorDamageType.None && secondary != primary)
            {
                return $"{FormatColoredDamageType(primary)} / {FormatColoredDamageType(secondary)}";
            }

            return FormatColoredDamageType(primary);
        }

        public static string FormatDamageTypeMechanism(FourColorDamageType damageType)
        {
            switch (damageType)
            {
                case FourColorDamageType.Red: return "LC_Stat_DamageMechanic_Red".Translate();
                case FourColorDamageType.White: return "LC_Stat_DamageMechanic_White".Translate();
                case FourColorDamageType.Black: return "LC_Stat_DamageMechanic_Black".Translate();
                case FourColorDamageType.Pale: return "LC_Stat_DamageMechanic_Pale".Translate();
                default: return "LC_Stat_DamageMechanic_None".Translate();
            }
        }

        public static string FormatColoredRiskLevel(LCRiskLevel level)
        {
            return $"<color={GetRiskLevelHex(level)}>{level}</color>";
        }

        public static string FormatResistanceTier(FourColorResistanceTier tier)
        {
            switch (tier)
            {
                case FourColorResistanceTier.Immune: return "LC_ResistTier_Immune".Translate();
                case FourColorResistanceTier.Resist: return "LC_ResistTier_Resist".Translate();
                case FourColorResistanceTier.Endure: return "LC_ResistTier_Endure".Translate();
                case FourColorResistanceTier.Weak: return "LC_ResistTier_Weak".Translate();
                case FourColorResistanceTier.Fatal: return "LC_ResistTier_Fatal".Translate();
                default: return "LC_ResistTier_Normal".Translate();
            }
        }

        public static string FormatResistanceValue(float value, FourColorDamageType channel)
        {
            FourColorResistanceTier tier = DamageUtils.ClassifyResistanceTier(value);
            string coloredNum = $"<color={GetDamageTypeHex(channel)}>x{value:0.##}</color>";
            return "LC_Stat_ResistDisplay".Translate(coloredNum, FormatResistanceTier(tier));
        }

        public static string FormatDamageNumber(float value, bool isPercent = false)
        {
            string formatted = value >= 10f ? value.ToString("0.#") : value.ToString("0.##");
            return isPercent ? $"{formatted}%" : formatted;
        }

        public static string FormatDamageRange(float min, float max, bool isPercent = false)
        {
            string minStr = FormatDamageNumber(min, isPercent: false);
            string maxStr = FormatDamageNumber(max, isPercent: false);
            if (Mathf.Approximately(min, max) || minStr == maxStr)
            {
                return isPercent ? $"{maxStr}%" : maxStr;
            }

            return isPercent ? $"{minStr}~{maxStr}%" : $"{minStr}~{maxStr}";
        }

        public static string FormatColoredDamageValue(string text, FourColorDamageType damageType)
        {
            if (damageType == FourColorDamageType.None)
            {
                return text;
            }

            return $"<color={GetDamageTypeHex(damageType)}>{text}</color>";
        }

        public static bool TryResolveEntityCategoryRiskLevel(ThingDef def, out LCRiskLevel level)
        {
            return DamageUtils.TryGetEntityRiskLevel(def, out level);
        }

        public static bool HasWornFourColorArmor(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return false;
            }

            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel != null && FourColorOverrides.TryGetApparelProfile(apparel.def, out _))
                {
                    return true;
                }
            }

            return false;
        }

        public static LCRiskLevel GetPawnHighestArmorRiskLevel(Pawn pawn)
        {
            LCRiskLevel highest = LCRiskLevel.ZAYIN;
            if (pawn?.apparel == null)
            {
                return highest;
            }

            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel != null && FourColorOverrides.TryGetApparelProfile(apparel.def, out FourColorOverrides.ResolvedApparelProfile ap))
                {
                    if (ap.riskLevel > highest)
                    {
                        highest = ap.riskLevel;
                    }
                }
            }

            return highest;
        }

        public static LCRiskLevel GetPawnDisplayRiskLevel(
            Pawn pawn,
            out LCRiskLevel armorLevel,
            out bool hasEntityCategory,
            out LCRiskLevel entityLevel)
        {
            armorLevel = GetPawnHighestArmorRiskLevel(pawn);
            entityLevel = LCRiskLevel.ZAYIN;
            hasEntityCategory = pawn != null && TryResolveEntityCategoryRiskLevel(pawn.def, out entityLevel);
            if (!hasEntityCategory)
            {
                return armorLevel;
            }

            return entityLevel > armorLevel ? entityLevel : armorLevel;
        }

        public static float ComputeEffectivePawnResistance(
            Pawn pawn,
            FourColorDamageType damageType,
            out float baseRaceResist,
            out bool isDynamic,
            out float apparelResist,
            out string sourceApparelLabel,
            out LCRiskLevel highestApparelLevel)
        {
            FourColorOverrides.ResolvedRaceProfile raceProfile = FourColorOverrides.GetRaceProfile(pawn.def);
            ILCFourColorDynamicResistance dynResist = pawn as ILCFourColorDynamicResistance;
            if (dynResist != null && dynResist.TryGetDynamicFourColorResistance(damageType, out float dynVal))
            {
                baseRaceResist = Mathf.Max(0f, dynVal);
                isDynamic = true;
            }
            else
            {
                baseRaceResist = Mathf.Max(0f, raceProfile.ResistanceFor(damageType));
                isDynamic = false;
            }

            apparelResist = 1f;
            highestApparelLevel = LCRiskLevel.ZAYIN;
            sourceApparelLabel = "None".Translate();

            float bestScore = float.MaxValue;
            if (pawn.apparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                {
                    Apparel apparel = worn[i];
                    if (apparel == null || !FourColorOverrides.TryGetApparelProfile(apparel.def, out FourColorOverrides.ResolvedApparelProfile ap))
                    {
                        continue;
                    }

                    if (ap.riskLevel > highestApparelLevel)
                    {
                        highestApparelLevel = ap.riskLevel;
                    }

                    float configured = ap.ResistanceFor(damageType);
                    float effective = apparel.def.GetModExtension<FourColorApparelExtension>()?.WornResistance(pawn, damageType, configured) ?? configured;
                    float eff = Mathf.Max(0f, FourColorOverrides.ApplyApparelQuality(effective, apparel, ap.isAuthoredEgo));
                    float score = eff * DamageUtils.GetDamageLevelFactor((int)LCRiskLevel.ZAYIN, (int)ap.riskLevel);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        apparelResist = eff;
                        sourceApparelLabel = apparel.LabelCap;
                    }
                }
            }

            return Mathf.Max(0f, apparelResist * baseRaceResist);
        }
    }
}
