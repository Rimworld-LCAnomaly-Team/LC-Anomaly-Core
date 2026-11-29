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
    /// <summary>E.G.O / 四色武器伤害类型专用信息面板属性。</summary>
    public class StatWorker_FourColorDamageType : StatWorker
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
            if (req.Def is ThingDef td && FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                return (float)wp.damageType;
            }

            return 0f;
        }

        public override string GetStatDrawEntryLabel(StatDef stat, float value, ToStringNumberSense numberSense, StatRequest optionalReq, bool finalized = true)
        {
            if (!optionalReq.Empty
                && optionalReq.Def is ThingDef td
                && FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                return FourColorDisplayHelper.FormatColoredWeaponDamageTypes(wp.damageType, wp.secondaryDamageType);
            }

            return ValueToString(value, finalized, numberSense);
        }

        public override string ValueToString(float val, bool finalized, ToStringNumberSense numberSense = ToStringNumberSense.Absolute)
        {
            int raw = Mathf.Clamp(Mathf.RoundToInt(val), (int)FourColorDamageType.None, (int)FourColorDamageType.Pale);
            return FourColorDisplayHelper.FormatColoredDamageType((FourColorDamageType)raw);
        }

        public override string GetExplanationUnfinalized(StatRequest req, ToStringNumberSense numberSense)
        {
            if (req.Empty || !(req.Def is ThingDef td) || !FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            string primaryLabel = FourColorDisplayHelper.FormatDamageType(wp.damageType);
            sb.AppendLine("LC_Stat_WeaponDamageType".Translate(primaryLabel));
            sb.AppendLine(FourColorDisplayHelper.FormatDamageTypeMechanism(wp.damageType));

            if (wp.secondaryDamageType != FourColorDamageType.None && wp.secondaryDamageType != wp.damageType)
            {
                sb.AppendLine();
                sb.AppendLine("LC_Stat_WeaponSecondaryDamageType".Translate(FourColorDisplayHelper.FormatDamageType(wp.secondaryDamageType)));
                sb.AppendLine(FourColorDisplayHelper.FormatDamageTypeMechanism(wp.secondaryDamageType));
            }

            sb.AppendLine();
            sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(wp.source)));
            return sb.ToString().TrimEndNewlines();
        }

        public override string GetExplanationFinalizePart(StatRequest req, ToStringNumberSense numberSense, float finalVal)
        {
            if (!req.Empty
                && req.Def is ThingDef td
                && FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                string typeText = wp.secondaryDamageType != FourColorDamageType.None && wp.secondaryDamageType != wp.damageType
                    ? $"{FourColorDisplayHelper.FormatDamageType(wp.damageType)} / {FourColorDisplayHelper.FormatDamageType(wp.secondaryDamageType)}"
                    : FourColorDisplayHelper.FormatDamageType(wp.damageType);
                return "LC_Stat_FinalDamageType".Translate(typeText);
            }

            int raw = Mathf.Clamp(Mathf.RoundToInt(finalVal), (int)FourColorDamageType.None, (int)FourColorDamageType.Pale);
            return "LC_Stat_FinalDamageType".Translate(FourColorDisplayHelper.FormatDamageType((FourColorDamageType)raw));
        }
    }
}
