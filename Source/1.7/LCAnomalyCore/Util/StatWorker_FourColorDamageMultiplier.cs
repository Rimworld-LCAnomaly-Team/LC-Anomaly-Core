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
    /// <summary>E.G.O / 四色武器输出倍率专用信息面板属性。</summary>
    public class StatWorker_FourColorDamageMultiplier : StatWorker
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
            if (req.Empty || !(req.Def is ThingDef td) || !FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                return 1f;
            }

            float qualityFactor = req.HasThing
                ? FourColorOverrides.GetWeaponQualityFactor(req.Thing, wp.isAuthoredEgo)
                : 1f;
            float blessingMult = req.HasThing
                ? (GameComponent_LC.Instance?.GetWeaponBlessingMultiplier(req.Thing) ?? 1f)
                : 1f;
            return wp.damageMultiplier * qualityFactor * blessingMult;
        }

        public override string GetStatDrawEntryLabel(StatDef stat, float value, ToStringNumberSense numberSense, StatRequest optionalReq, bool finalized = true)
        {
            return $"x{value:0.##}";
        }

        public override string ValueToString(float val, bool finalized, ToStringNumberSense numberSense = ToStringNumberSense.Absolute)
        {
            return $"x{val:0.##}";
        }

        public override string GetExplanationUnfinalized(StatRequest req, ToStringNumberSense numberSense)
        {
            if (req.Empty || !(req.Def is ThingDef td) || !FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            sb.AppendLine("LC_Stat_WeaponBaseMultiplier".Translate(wp.damageMultiplier.ToString("0.##")));
            if (req.HasThing)
            {
                float qualityFactor = FourColorOverrides.GetWeaponQualityFactor(req.Thing, wp.isAuthoredEgo);
                sb.AppendLine("LC_Stat_QualityFactor".Translate(qualityFactor.ToString("0.##")));
                float blessingMult = GameComponent_LC.Instance?.GetWeaponBlessingMultiplier(req.Thing) ?? 1f;
                if (blessingMult > 1.0001f)
                {
                    string bonusPct = $"+{(blessingMult - 1f) * 100f:0.#}%";
                    sb.AppendLine("LC_Stat_WeaponBlessingLine".Translate(bonusPct));
                }
            }
            sb.AppendLine("LC_Stat_ProfileSource".Translate(FourColorDisplayHelper.FormatSource(wp.source)));
            return sb.ToString().TrimEndNewlines();
        }

        public override string GetExplanationFinalizePart(StatRequest req, ToStringNumberSense numberSense, float finalVal)
        {
            return "LC_Stat_FinalDamageMultiplier".Translate(finalVal.ToString("0.##"));
        }
    }
}
