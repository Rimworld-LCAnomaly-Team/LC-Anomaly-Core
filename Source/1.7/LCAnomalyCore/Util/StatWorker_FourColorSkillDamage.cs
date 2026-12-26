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
    /// <summary>E.G.O 武器附带主动技能的四色总伤害与分段明细信息面板属性。</summary>
    public class StatWorker_FourColorSkillDamage : StatWorker
    {
        public override bool ShouldShowFor(StatRequest req)
        {
            return FourColorSkillDamageUtility.TryResolveSkillInfo(req, out _);
        }

        public override float GetValueUnfinalized(StatRequest req, bool applyPostProcess = true)
        {
            if (!FourColorSkillDamageUtility.TryResolveSkillInfo(req, out FourColorSkillDamageUtility.ResolvedSkillInfo info))
            {
                return 0f;
            }

            return (info.totalMin + info.totalMax) * 0.5f;
        }

        public override string GetStatDrawEntryLabel(StatDef stat, float value, ToStringNumberSense numberSense, StatRequest optionalReq, bool finalized = true)
        {
            if (FourColorSkillDamageUtility.TryResolveSkillInfo(optionalReq, out FourColorSkillDamageUtility.ResolvedSkillInfo info))
            {
                string rangeText = Total(info);
                return info.damageTypeLabelKey.NullOrEmpty()
                    ? FourColorDisplayHelper.FormatColoredDamageValue(rangeText, info.primaryType) : rangeText;
            }

            return ValueToString(value, finalized, numberSense);
        }

        private static string Total(FourColorSkillDamageUtility.ResolvedSkillInfo info)
        {
            // 苍白伤害按百分比结算，不能和固定点数直接求和。
            if (!info.isPercent || info.stages.All(stage => stage.isPercent))
                return FourColorDisplayHelper.FormatDamageRange(info.totalMin, info.totalMax, info.isPercent);
            return string.Join(" + ", info.stages.GroupBy(stage => stage.isPercent)
                .Select(group => FourColorDisplayHelper.FormatDamageRange(
                    group.Sum(stage => stage.min * stage.hitCount),
                    group.Sum(stage => stage.max * stage.hitCount), group.Key)));
        }

        public override string ValueToString(float val, bool finalized, ToStringNumberSense numberSense = ToStringNumberSense.Absolute)
        {
            return FourColorDisplayHelper.FormatDamageNumber(val);
        }

        public override string GetExplanationUnfinalized(StatRequest req, ToStringNumberSense numberSense)
        {
            if (!FourColorSkillDamageUtility.TryResolveSkillInfo(req, out FourColorSkillDamageUtility.ResolvedSkillInfo info))
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            AbilityDef ab = info.abilityDef;
            sb.AppendLine("LC_Stat_SkillNameLine".Translate(ab.LabelCap));

            string typeText = info.secondaryType != FourColorDamageType.None && info.secondaryType != info.primaryType
                ? $"{FourColorDisplayHelper.FormatDamageType(info.primaryType)} / {FourColorDisplayHelper.FormatDamageType(info.secondaryType)}"
                : FourColorDisplayHelper.FormatDamageType(info.primaryType);
            if (!info.damageTypeLabelKey.NullOrEmpty()) typeText = info.damageTypeLabelKey.Translate();
            sb.AppendLine("LC_Stat_WeaponDamageType".Translate(typeText));

            float cdSecs = ab.cooldownTicksRange.max / 60f;
            float range = ab.verbProperties != null ? ab.verbProperties.range : -1f;
            if (cdSecs > 0f)
            {
                string rangeText = range > 0f ? range.ToString("0.#") : "LC_Stat_SkillRangeMelee".Translate().ToString();
                sb.AppendLine("LC_Stat_SkillCooldownRangeLine".Translate(cdSecs.ToString("0.#"), rangeText));
            }

            sb.AppendLine();
            for (int i = 0; i < info.stages.Count; i++)
            {
                FourColorSkillDamageUtility.ResolvedSkillStage st = info.stages[i];
                string dmgStr = FourColorDisplayHelper.FormatDamageRange(st.min, st.max, st.isPercent);
                string hitStr = st.hitCount > 1 ? $"{dmgStr} × {st.hitCount}" : dmgStr;
                sb.AppendLine("LC_Stat_SkillStageLine".Translate(st.label, hitStr));
            }

            if (info.isPercent)
            {
                sb.AppendLine("LC_Stat_PalePercentNote".Translate());
            }

            if (!Mathf.Approximately(info.weaponEffMultiplier, 1f))
            {
                sb.AppendLine("LC_Stat_SkillMultiplierLine".Translate(info.weaponEffMultiplier.ToString("0.##")));
            }

            return sb.ToString().TrimEndNewlines();
        }

        public override string GetExplanationFinalizePart(StatRequest req, ToStringNumberSense numberSense, float finalVal)
        {
            if (FourColorSkillDamageUtility.TryResolveSkillInfo(req, out FourColorSkillDamageUtility.ResolvedSkillInfo info))
            {
                return "LC_Stat_FinalSkillDamage".Translate(Total(info));
            }

            return "LC_Stat_FinalSkillDamage".Translate(FourColorDisplayHelper.FormatDamageNumber(finalVal));
        }
    }
}
