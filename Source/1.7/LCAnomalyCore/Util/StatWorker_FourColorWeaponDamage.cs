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
    /// <summary>E.G.O 武器常规攻击的四色伤害数值信息面板属性。</summary>
    public class StatWorker_FourColorWeaponDamage : StatWorker
    {
        public override bool ShouldShowFor(StatRequest req)
        {
            return !req.Empty
                && req.Def is ThingDef td
                && td.IsWeapon
                && FourColorOverrides.TryGetWeaponProfile(td, out _);
        }

        public override float GetValueUnfinalized(StatRequest req, bool applyPostProcess = true)
        {
            if (!TryComputeWeaponDamage(req, out _, out _, out _, out float avgOrMaxValue, out _, out _))
            {
                return 0f;
            }

            return avgOrMaxValue;
        }

        public override string GetStatDrawEntryLabel(StatDef stat, float value, ToStringNumberSense numberSense, StatRequest optionalReq, bool finalized = true)
        {
            if (TryComputeWeaponDamage(optionalReq, out FourColorOverrides.ResolvedWeaponProfile wp, out _, out string displayText, out _, out _, out _))
            {
                return FourColorDisplayHelper.FormatColoredDamageValue(displayText, wp.damageType);
            }

            return ValueToString(value, finalized, numberSense);
        }

        public override string ValueToString(float val, bool finalized, ToStringNumberSense numberSense = ToStringNumberSense.Absolute)
        {
            return FourColorDisplayHelper.FormatDamageNumber(val);
        }

        public override string GetExplanationUnfinalized(StatRequest req, ToStringNumberSense numberSense)
        {
            if (!TryComputeWeaponDamage(req, out FourColorOverrides.ResolvedWeaponProfile wp, out float effMult, out _, out _, out VerbProperties primaryVerb, out ThingDef td))
            {
                return string.Empty;
            }

            bool isPale = wp.damageType == FourColorDamageType.Pale;
            var sb = new StringBuilder();
            string typeText = wp.secondaryDamageType != FourColorDamageType.None && wp.secondaryDamageType != wp.damageType
                ? $"{FourColorDisplayHelper.FormatDamageType(wp.damageType)} / {FourColorDisplayHelper.FormatDamageType(wp.secondaryDamageType)}"
                : FourColorDisplayHelper.FormatDamageType(wp.damageType);
            sb.AppendLine("LC_Stat_WeaponDamageType".Translate(typeText));

            if (primaryVerb != null && primaryVerb.defaultProjectile?.projectile != null)
            {
                ProjectileProperties proj = primaryVerb.defaultProjectile.projectile;
                float baseShot = req.HasThing
                    ? proj.GetDamageAmount(req.Thing)
                    : proj.GetDamageAmount(td, req.StuffDef);
                float effShot = baseShot * effMult;
                int burst = Mathf.Max(1, primaryVerb.burstShotCount);
                float ap = proj.GetArmorPenetration(req.Thing);

                sb.AppendLine("LC_Stat_WeaponModeRanged".Translate());
                sb.AppendLine("LC_Stat_WeaponProjDamageLine".Translate(
                    FourColorDisplayHelper.FormatDamageNumber(effShot, isPale),
                    FourColorDisplayHelper.FormatDamageNumber(baseShot, isPale)));
                if (burst > 1)
                {
                    sb.AppendLine("LC_Stat_WeaponBurstLine".Translate(
                        burst.ToString(),
                        FourColorDisplayHelper.FormatDamageNumber(effShot * burst, isPale)));
                }
                sb.AppendLine("LC_Stat_WeaponApRangeLine".Translate($"{ap * 100f:0.#}%", $"{primaryVerb.range:0.#}"));
            }
            else
            {
                sb.AppendLine("LC_Stat_WeaponModeMelee".Translate());
            }

            if (!td.tools.NullOrEmpty())
            {
                float meleeMult = req.HasThing
                    ? req.Thing.GetStatValue(RimWorld.StatDefOf.MeleeWeapon_DamageMultiplier)
                    : td.GetStatValueAbstract(RimWorld.StatDefOf.MeleeWeapon_DamageMultiplier, req.StuffDef);
                if (meleeMult <= 0f)
                {
                    meleeMult = 1f;
                }

                for (int i = 0; i < td.tools.Count; i++)
                {
                    Tool tool = td.tools[i];
                    if (tool == null)
                    {
                        continue;
                    }

                    float effTool = tool.power * meleeMult * effMult;
                    float ap = tool.armorPenetration >= 0f ? tool.armorPenetration : tool.power * 0.015f;
                    string toolLabel = !tool.LabelCap.NullOrEmpty() ? tool.LabelCap.ToString() : (tool.label ?? "Melee");
                    sb.AppendLine("LC_Stat_WeaponMeleeToolLine".Translate(
                        toolLabel,
                        FourColorDisplayHelper.FormatDamageNumber(effTool, isPale),
                        tool.cooldownTime.ToString("0.##"),
                        $"{ap * 100f:0.#}%"));
                }
            }

            if (isPale)
            {
                sb.AppendLine("LC_Stat_PalePercentNote".Translate());
            }

            if (wp.guaranteedHit)
            {
                sb.AppendLine("LC_Stat_WeaponGuaranteedHit".Translate());
            }

            sb.AppendLine();
            sb.AppendLine("LC_Stat_WeaponMultiplier".Translate(wp.damageMultiplier.ToString("0.##"), effMult.ToString("0.##")));
            if (req.HasThing)
            {
                float qualityFactor = FourColorOverrides.GetWeaponQualityFactor(req.Thing, wp.isAuthoredEgo);
                sb.AppendLine("LC_Stat_QualityFactor".Translate(qualityFactor.ToString("0.##")));
                float blessingMult = GameComponent_LC.Instance?.GetWeaponBlessingMultiplier(req.Thing) ?? 1f;
                if (blessingMult > 1.0001f)
                {
                    sb.AppendLine("LC_Stat_WeaponBlessingLine".Translate($"+{(blessingMult - 1f) * 100f:0.#}%"));
                }
            }
            sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(wp.source)));
            return sb.ToString().TrimEndNewlines();
        }

        public override string GetExplanationFinalizePart(StatRequest req, ToStringNumberSense numberSense, float finalVal)
        {
            if (TryComputeWeaponDamage(req, out _, out _, out string displayText, out _, out _, out _))
            {
                return "LC_Stat_FinalWeaponDamage".Translate(displayText);
            }

            return "LC_Stat_FinalWeaponDamage".Translate(FourColorDisplayHelper.FormatDamageNumber(finalVal));
        }

        private static bool TryComputeWeaponDamage(
            StatRequest req,
            out FourColorOverrides.ResolvedWeaponProfile wp,
            out float effMult,
            out string displayText,
            out float numericValue,
            out VerbProperties primaryVerb,
            out ThingDef weaponDef)
        {
            wp = default;
            effMult = 1f;
            displayText = string.Empty;
            numericValue = 0f;
            primaryVerb = null;
            weaponDef = req.Def as ThingDef;

            if (req.Empty || weaponDef == null || !weaponDef.IsWeapon || !FourColorOverrides.TryGetWeaponProfile(weaponDef, out wp))
            {
                return false;
            }

            float qualityFactor = req.HasThing ? FourColorOverrides.GetWeaponQualityFactor(req.Thing, wp.isAuthoredEgo) : 1f;
            float blessingMult = req.HasThing ? (GameComponent_LC.Instance?.GetWeaponBlessingMultiplier(req.Thing) ?? 1f) : 1f;
            effMult = Mathf.Max(0f, wp.damageMultiplier) * qualityFactor * blessingMult;
            bool isPale = wp.damageType == FourColorDamageType.Pale;

            primaryVerb = weaponDef.Verbs?.FirstOrDefault(v => v != null && v.defaultProjectile?.projectile != null);
            if (primaryVerb != null)
            {
                ProjectileProperties proj = primaryVerb.defaultProjectile.projectile;
                float baseShot = req.HasThing
                    ? proj.GetDamageAmount(req.Thing)
                    : proj.GetDamageAmount(weaponDef, req.StuffDef);
                float effShot = Mathf.Max(0f, baseShot * effMult);
                int burst = Mathf.Max(1, primaryVerb.burstShotCount);
                numericValue = effShot * burst;
                string shotText = FourColorDisplayHelper.FormatDamageNumber(effShot, isPale);
                displayText = burst > 1 ? $"{shotText} × {burst}" : shotText;
                return true;
            }

            if (!weaponDef.tools.NullOrEmpty())
            {
                float meleeMult = req.HasThing
                    ? req.Thing.GetStatValue(RimWorld.StatDefOf.MeleeWeapon_DamageMultiplier)
                    : weaponDef.GetStatValueAbstract(RimWorld.StatDefOf.MeleeWeapon_DamageMultiplier, req.StuffDef);
                if (meleeMult <= 0f)
                {
                    meleeMult = 1f;
                }

                float min = float.MaxValue;
                float max = 0f;
                for (int i = 0; i < weaponDef.tools.Count; i++)
                {
                    Tool tool = weaponDef.tools[i];
                    if (tool == null || tool.power <= 0f)
                    {
                        continue;
                    }

                    float effTool = tool.power * meleeMult * effMult;
                    if (effTool < min) min = effTool;
                    if (effTool > max) max = effTool;
                }

                if (max > 0f && min <= max)
                {
                    numericValue = max;
                    displayText = FourColorDisplayHelper.FormatDamageRange(min, max, isPale);
                    return true;
                }
            }

            return false;
        }
    }
}
