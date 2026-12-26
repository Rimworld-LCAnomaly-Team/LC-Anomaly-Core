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
    /// <summary>解析 E.G.O 武器附带主动技能的四色伤害阶段与图标元数据。</summary>
    internal static class FourColorSkillDamageUtility
    {
        internal struct ResolvedSkillStage
        {
            public float min;
            public float max;
            public int hitCount;
            public bool isPercent;
            public string label;
        }

        internal struct ResolvedSkillInfo
        {
            public AbilityDef abilityDef;
            public FourColorDamageType primaryType;
            public FourColorDamageType secondaryType;
            public string damageTypeLabelKey;
            public float weaponEffMultiplier;
            public float totalMin;
            public float totalMax;
            public bool isPercent;
            public List<ResolvedSkillStage> stages;
        }

        public static void ResolveSkillIcons(StatRequest req, out FourColorDamageType primary, out FourColorDamageType secondary)
        {
            if (TryResolveSkillInfo(req, out ResolvedSkillInfo info) && info.damageTypeLabelKey.NullOrEmpty())
            {
                primary = info.primaryType;
                secondary = info.secondaryType;
                return;
            }

            primary = FourColorDamageType.None;
            secondary = FourColorDamageType.None;
        }

        public static bool TryResolveSkillInfo(StatRequest req, out ResolvedSkillInfo info)
        {
            info = default;
            if (req.Empty)
            {
                return false;
            }

            AbilityDef abilityDef = null;
            FourColorDamageType primaryType = FourColorDamageType.None;
            FourColorDamageType secondaryType = FourColorDamageType.None;
            float weaponEffMult = 1f;

            if (req.Def is AbilityDef directAbility)
            {
                abilityDef = directAbility;
            }
            else if (req.Def is ThingDef weaponDef && weaponDef.IsWeapon)
            {
                CompProperties_EquippableAbility eqComp = weaponDef.comps?.OfType<CompProperties_EquippableAbility>().FirstOrDefault();
                abilityDef = eqComp?.abilityDef;
                if (FourColorOverrides.TryGetWeaponProfile(weaponDef, out FourColorOverrides.ResolvedWeaponProfile wp))
                {
                    primaryType = wp.damageType;
                    secondaryType = wp.secondaryDamageType;
                    float qualityFactor = req.HasThing ? FourColorOverrides.GetWeaponQualityFactor(req.Thing, wp.isAuthoredEgo) : 1f;
                    float blessingMult = req.HasThing ? (GameComponent_LC.Instance?.GetWeaponBlessingMultiplier(req.Thing) ?? 1f) : 1f;
                    weaponEffMult = Mathf.Max(0f, wp.damageMultiplier) * qualityFactor * blessingMult;
                }
                else
                {
                    return false;
                }
            }

            if (abilityDef == null)
            {
                return false;
            }

            FourColorAbilityDamageExtension ext = abilityDef.GetModExtension<FourColorAbilityDamageExtension>();
            if (ext != null)
            {
                if (ext.damageType != FourColorDamageType.None)
                {
                    primaryType = ext.damageType;
                }

                if (ext.secondaryDamageType != FourColorDamageType.None)
                {
                    secondaryType = ext.secondaryDamageType;
                }
            }

            var stages = new List<ResolvedSkillStage>();
            bool defaultPercent = primaryType == FourColorDamageType.Pale;

            if (ext?.stages != null && ext.stages.Count > 0)
            {
                for (int i = 0; i < ext.stages.Count; i++)
                {
                    FourColorAbilityDamageStage stage = ext.stages[i];
                    if (stage == null)
                    {
                        continue;
                    }

                    FloatRange range = stage.fallbackRange;
                    if (!stage.fieldName.NullOrEmpty() && !TryReadAbilityDamageField(abilityDef, stage.fieldName, out range))
                    {
                        range = stage.fallbackRange;
                    }

                    float factor = stage.damageFactor > 0f ? stage.damageFactor : 1f;
                    int hitCount = Mathf.Max(1, stage.hitCount);
                    float sMin = Mathf.Max(0f, range.min * factor * weaponEffMult);
                    float sMax = Mathf.Max(sMin, range.max * factor * weaponEffMult);
                    if (sMax <= 0f)
                    {
                        continue;
                    }

                    string label = !stage.labelKey.NullOrEmpty()
                        ? stage.labelKey.Translate().ToString()
                        : FormatStageFieldName(stage.fieldName);
                    stages.Add(new ResolvedSkillStage
                    {
                        min = sMin,
                        max = sMax,
                        hitCount = hitCount,
                        isPercent = stage.isPercent || defaultPercent,
                        label = label
                    });
                }
            }
            else if (abilityDef.comps != null)
            {
                for (int i = 0; i < abilityDef.comps.Count; i++)
                {
                    AbilityCompProperties compProps = abilityDef.comps[i];
                    if (compProps == null)
                    {
                        continue;
                    }

                    FieldInfo[] fields = compProps.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
                    for (int j = 0; j < fields.Length; j++)
                    {
                        FieldInfo fi = fields[j];
                        if (!IsDamageFieldName(fi.Name) || !TryExtractRange(fi.GetValue(compProps), out FloatRange range))
                        {
                            continue;
                        }

                        float sMin = Mathf.Max(0f, range.min * weaponEffMult);
                        float sMax = Mathf.Max(sMin, range.max * weaponEffMult);
                        if (sMax <= 0f)
                        {
                            continue;
                        }

                        stages.Add(new ResolvedSkillStage
                        {
                            min = sMin,
                            max = sMax,
                            hitCount = 1,
                            isPercent = defaultPercent,
                            label = FormatStageFieldName(fi.Name)
                        });
                    }
                }
            }

            if (stages.Count == 0)
            {
                return false;
            }

            float totalMin = 0f;
            float totalMax = 0f;
            bool anyPercent = false;
            for (int i = 0; i < stages.Count; i++)
            {
                totalMin += stages[i].min * stages[i].hitCount;
                totalMax += stages[i].max * stages[i].hitCount;
                if (stages[i].isPercent)
                {
                    anyPercent = true;
                }
            }

            if (totalMax <= 0f)
            {
                return false;
            }

            info = new ResolvedSkillInfo
            {
                abilityDef = abilityDef,
                damageTypeLabelKey = ext?.damageTypeLabelKey,
                primaryType = primaryType,
                secondaryType = secondaryType,
                weaponEffMultiplier = weaponEffMult,
                totalMin = totalMin,
                totalMax = totalMax,
                isPercent = anyPercent || defaultPercent,
                stages = stages
            };
            return true;
        }

        private static bool IsDamageFieldName(string name)
        {
            if (name.NullOrEmpty())
            {
                return false;
            }

            if (name.IndexOf("Damage", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            return name.IndexOf("Multiplier", StringComparison.OrdinalIgnoreCase) < 0
                && name.IndexOf("Factor", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static bool TryReadAbilityDamageField(AbilityDef abilityDef, string fieldName, out FloatRange range)
        {
            range = FloatRange.Zero;
            if (abilityDef?.comps == null || fieldName.NullOrEmpty())
            {
                return false;
            }

            for (int i = 0; i < abilityDef.comps.Count; i++)
            {
                AbilityCompProperties compProps = abilityDef.comps[i];
                if (compProps == null)
                {
                    continue;
                }

                FieldInfo fi = compProps.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (fi != null && TryExtractRange(fi.GetValue(compProps), out range))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryExtractRange(object rawValue, out FloatRange range)
        {
            if (rawValue is FloatRange fr)
            {
                range = fr;
                return true;
            }

            if (rawValue is float f)
            {
                range = new FloatRange(f, f);
                return true;
            }

            if (rawValue is int iv)
            {
                range = new FloatRange(iv, iv);
                return true;
            }

            range = FloatRange.Zero;
            return false;
        }

        private static string FormatStageFieldName(string fieldName)
        {
            string stem = null;
            if (!fieldName.NullOrEmpty())
            {
                string trimmed = fieldName;
                foreach (string suffix in new[] { "PaleDamage", "DamageRange", "Range", "Damage" })
                {
                    if (string.Equals(trimmed, suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        trimmed = string.Empty;
                        break;
                    }

                    if (trimmed.Length > suffix.Length && trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        trimmed = trimmed.Substring(0, trimmed.Length - suffix.Length);
                        break;
                    }
                }

                if (!trimmed.NullOrEmpty())
                {
                    stem = trimmed.CapitalizeFirst();
                }
            }

            if (stem.NullOrEmpty())
            {
                stem = "Hit";
            }

            string key = "LC_SkillStage_" + stem;
            return key.CanTranslate() ? key.Translate().ToString() : stem;
        }
    }
}
