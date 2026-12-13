using System;
using System.Collections.Generic;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Hediffs;
using LCAnomalyCore.Patch;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>
    /// E.G.O 成套穿戴共鸣系统：识别同名异想体的武器 / 护甲 / 饰品组合（2件/3件），
    /// 提供基础战斗与移速/工作速度加成，并在 3 件齐备时触发对应 WAW/ALEPH/常规高阶特效。
    /// </summary>
    public static class EgoSetResonanceUtility
    {
        private const string WeaponPrefix = "EgoWeapon_";
        private const string ApparelPrefix = "Apparel_";
        private const string SuitSuffix = "Suit";
        private const string AccessoryPrefix = "Accessory_";

        private static readonly Dictionary<int, int> DerFreischutzShotCounters = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> LastCalmTickByPawn = new Dictionary<int, int>();

        private sealed class SetAccumulator
        {
            public bool HasWeapon;
            public bool HasSuit;
            public bool HasGift;
            public LCRiskLevel HighestRisk = LCRiskLevel.ZAYIN;
        }

        /// <summary>清空跨存档的静态战斗触发计数缓存。</summary>
        public static void ClearRuntimeCaches()
        {
            DerFreischutzShotCounters.Clear();
            LastCalmTickByPawn.Clear();
        }

        /// <summary>从装备定义名提取所属异想体套装键与部位标记。</summary>
        public static bool TryExtractSetKey(ThingDef def, out string setKey, out bool isWeapon, out bool isSuit, out bool isGift)
        {
            setKey = null;
            isWeapon = false;
            isSuit = false;
            isGift = false;

            string defName = def?.defName;
            if (string.IsNullOrEmpty(defName))
            {
                return false;
            }

            if (defName.StartsWith(WeaponPrefix, StringComparison.Ordinal))
            {
                setKey = defName.Substring(WeaponPrefix.Length);
                isWeapon = setKey.Length > 0;
                return isWeapon;
            }

            if (defName.StartsWith(ApparelPrefix, StringComparison.Ordinal)
                && defName.EndsWith(SuitSuffix, StringComparison.Ordinal)
                && defName.Length > ApparelPrefix.Length + SuitSuffix.Length)
            {
                setKey = defName.Substring(ApparelPrefix.Length, defName.Length - ApparelPrefix.Length - SuitSuffix.Length);
                isSuit = setKey.Length > 0;
                return isSuit;
            }

            if (defName.StartsWith(AccessoryPrefix, StringComparison.Ordinal))
            {
                setKey = defName.Substring(AccessoryPrefix.Length);
                isGift = setKey.Length > 0;
                return isGift;
            }

            return false;
        }

        /// <summary>评估指定角色当前激活的最高阶 E.G.O 套装共鸣档案。</summary>
        public static EgoResonanceProfile Evaluate(Pawn pawn)
        {
            if (pawn == null || pawn.Dead)
            {
                return default;
            }

            var buckets = new Dictionary<string, SetAccumulator>(StringComparer.Ordinal);
            Thing primary = pawn.equipment?.Primary;
            if (primary != null)
            {
                AccumulateItem(primary.def, buckets);
            }

            List<Apparel> worn = pawn.apparel?.WornApparel;
            if (worn != null)
            {
                for (int i = 0; i < worn.Count; i++)
                {
                    if (worn[i] != null)
                    {
                        AccumulateItem(worn[i].def, buckets);
                    }
                }
            }

            string bestKey = null;
            SetAccumulator bestAcc = null;
            int bestTier = 0;

            foreach (KeyValuePair<string, SetAccumulator> kv in buckets)
            {
                SetAccumulator acc = kv.Value;
                int tier = (acc.HasWeapon ? 1 : 0) + (acc.HasSuit ? 1 : 0) + (acc.HasGift ? 1 : 0);
                if (tier < 2)
                {
                    continue;
                }

                if (tier > bestTier
                    || (tier == bestTier && bestAcc != null && acc.HighestRisk > bestAcc.HighestRisk))
                {
                    bestKey = kv.Key;
                    bestAcc = acc;
                    bestTier = tier;
                }
            }

            if (bestAcc == null || bestTier < 2)
            {
                return default;
            }

            bool highRisk = bestAcc.HighestRisk >= LCRiskLevel.WAW;
            float outMult = bestTier >= 3
                ? (highRisk ? 1.22f : 1.18f)
                : (bestAcc.HasWeapon ? 1.10f : 1.0f);
            float inFactor = bestTier >= 3
                ? (highRisk ? 0.85f : 0.88f)
                : (bestAcc.HasSuit ? 0.90f : 1.0f);
            float moveOffset = bestTier >= 3 ? 0.10f : 0.06f;
            float workOffset = bestTier >= 3 ? 0.10f : 0.06f;
            string signatureKey = bestTier >= 3 ? ResolveSignatureKey(bestKey) : string.Empty;

            return new EgoResonanceProfile(
                bestKey,
                bestTier,
                bestAcc.HighestRisk,
                bestAcc.HasWeapon,
                bestAcc.HasSuit,
                bestAcc.HasGift,
                outMult,
                inFactor,
                moveOffset,
                workOffset,
                signatureKey);
        }

        /// <summary>向员工动态 Hediff 属性列表追加 E.G.O 共鸣的移速与工作速度修正。</summary>
        public static void ApplyResonanceStatModifiers(Pawn pawn, List<StatModifier> offsets, List<StatModifier> factors)
        {
            if (pawn == null || offsets == null)
            {
                return;
            }

            EgoResonanceProfile profile = Evaluate(pawn);
            if (!profile.IsActive)
            {
                return;
            }

            if (profile.MoveSpeedOffset > 0.001f)
            {
                offsets.Add(new StatModifier { stat = RimWorld.StatDefOf.MoveSpeed, value = profile.MoveSpeedOffset });
            }

            if (profile.WorkSpeedOffset > 0.001f)
            {
                offsets.Add(new StatModifier { stat = RimWorld.StatDefOf.WorkSpeedGlobal, value = profile.WorkSpeedOffset });
            }
        }

        /// <summary>获取攻击者的四色伤害套装共鸣输出倍率。</summary>
        public static float GetOutgoingDamageMultiplier(Pawn attacker, ThingDef weaponDef)
        {
            if (attacker == null || weaponDef == null)
            {
                return 1f;
            }

            EgoResonanceProfile profile = Evaluate(attacker);
            if (!profile.IsActive || !profile.HasWeapon)
            {
                return 1f;
            }

            if (!TryExtractSetKey(weaponDef, out string weaponKey, out bool isWeapon, out _, out _)
                || !isWeapon
                || !string.Equals(weaponKey, profile.SetKey, StringComparison.Ordinal))
            {
                return 1f;
            }

            return profile.OutgoingDamageMultiplier;
        }

        /// <summary>获取受击者的四色伤害套装共鸣减伤系数。</summary>
        public static float GetIncomingDamageFactor(Pawn defender)
        {
            if (defender == null)
            {
                return 1f;
            }

            EgoResonanceProfile profile = Evaluate(defender);
            return profile.IsActive ? profile.IncomingDamageFactor : 1f;
        }

        /// <summary>在四色攻击命中后触发 3 件套 E.G.O 专属高阶联动特效。</summary>
        public static void TriggerPostHitResonanceEffect(
            DamageInfo dinfo,
            Thing victim,
            float adjustedAmount,
            Map hitMap,
            Vector3 hitPos)
        {
            if (Patch_Pawn_PreApplyDamage.IsInRedirect
                || adjustedAmount <= 0f
                || hitMap == null
                || dinfo.Weapon == null
                || !(dinfo.Instigator is Pawn attacker)
                || attacker.Dead
                || !attacker.Spawned)
            {
                return;
            }

            EgoResonanceProfile profile = Evaluate(attacker);
            if (profile.Tier < 3)
            {
                return;
            }

            if (!TryExtractSetKey(dinfo.Weapon, out string weaponKey, out bool isWeapon, out _, out _)
                || !isWeapon
                || !string.Equals(weaponKey, profile.SetKey, StringComparison.Ordinal))
            {
                return;
            }

            switch (profile.SetKey)
            {
                case "NothingThere":
                    HealAttackerInjuries(attacker, Mathf.Min(8f, adjustedAmount * 0.22f));
                    FleckMaker.ThrowDustPuffThick(attacker.DrawPos, hitMap, 0.9f, new Color(0.85f, 0.14f, 0.18f));
                    break;

                case "JudgementBird":
                    ApplyBonusTypedDamage(victim, attacker, dinfo.Weapon, Defs.DamageDefOf.LC_PaleDamage, adjustedAmount * 0.10f);
                    FleckMaker.ThrowLightningGlow(hitPos, hitMap, 0.85f);
                    break;

                case "BigBird":
                    if (victim is Pawn bigBirdTarget && !bigBirdTarget.Dead)
                    {
                        bigBirdTarget.stances?.stagger?.StaggerFor(45);
                    }
                    FleckMaker.ThrowDustPuffThick(hitPos, hitMap, 0.95f, new Color(0.96f, 0.82f, 0.25f));
                    break;

                case "BurrowingHeaven":
                    ApplyBonusTypedDamage(victim, attacker, dinfo.Weapon, RimWorld.DamageDefOf.Cut, adjustedAmount * 0.12f);
                    FleckMaker.ThrowMicroSparks(hitPos, hitMap);
                    break;

                case "DerFreischutz":
                    TriggerSeventhMagicBulletIfDue(attacker, dinfo.Weapon, victim, hitMap, hitPos, adjustedAmount);
                    break;

                case "LittleRedRidingHoodedMercenary":
                    if (victim is Pawn executeTarget
                        && !executeTarget.Dead
                        && (executeTarget.health?.summaryHealth?.SummaryHealthPercent ?? 1f) < 0.50f)
                    {
                        ApplyBonusTypedDamage(executeTarget, attacker, dinfo.Weapon, Defs.DamageDefOf.LC_RedDamage, adjustedAmount * 0.25f);
                        FleckMaker.ThrowDustPuffThick(hitPos, hitMap, 1.05f, new Color(0.92f, 0.12f, 0.12f));
                    }
                    break;

                case "FuneralOfDeadButterflies":
                    if (victim is Pawn mindTarget && !mindTarget.Dead && DamageUtils.CanTakeMentalDamage(mindTarget))
                    {
                        DamageUtils.ApplyMentalDamage(mindTarget, adjustedAmount * 0.10f, dinfo);
                    }
                    FleckMaker.ThrowDustPuffThick(hitPos, hitMap, 0.85f, new Color(0.82f, 0.86f, 0.96f));
                    break;

                default:
                    TryRestoreAttackerSanity(attacker, 0.02f);
                    FleckMaker.ThrowMicroSparks(hitPos, hitMap);
                    break;
            }
        }

        private static void TriggerSeventhMagicBulletIfDue(
            Pawn attacker,
            ThingDef weaponDef,
            Thing primaryVictim,
            Map hitMap,
            Vector3 hitPos,
            float adjustedAmount)
        {
            int key = attacker.thingIDNumber;
            DerFreischutzShotCounters.TryGetValue(key, out int count);
            count++;
            if (count < 7)
            {
                DerFreischutzShotCounters[key] = count;
                return;
            }

            DerFreischutzShotCounters[key] = 0;
            FleckMaker.ThrowLightningGlow(hitPos, hitMap, 1.8f);
            FleckMaker.ThrowDustPuffThick(hitPos, hitMap, 1.4f, new Color(0.28f, 0.42f, 0.96f));

            IntVec3 center = hitPos.ToIntVec3();
            float surgeAmount = Mathf.Max(4f, adjustedAmount * 0.75f);
            DamageDef blackDef = Defs.DamageDefOf.LC_BlackDamage ?? RimWorld.DamageDefOf.Burn;

            Patch_Pawn_PreApplyDamage.RunWithRedirectGuard(() =>
            {
                if (primaryVictim != null && !primaryVictim.Destroyed)
                {
                    DamageInfo mainDinfo = new DamageInfo(blackDef, surgeAmount, 0.45f, -1f, attacker, null, weaponDef);
                    primaryVictim.TakeDamage(mainDinfo);
                }

                if (!center.InBounds(hitMap))
                {
                    return;
                }

                foreach (IntVec3 c in GenRadial.RadialCellsAround(center, 2.2f, true))
                {
                    if (!c.InBounds(hitMap))
                    {
                        continue;
                    }

                    List<Thing> things = c.GetThingList(hitMap);
                    for (int i = things.Count - 1; i >= 0; i--)
                    {
                        if (things[i] is Pawn p && p != attacker && p != primaryVictim && !p.Dead && p.HostileTo(attacker))
                        {
                            DamageInfo splashDinfo = new DamageInfo(blackDef, surgeAmount * 0.75f, 0.35f, -1f, attacker, null, weaponDef);
                            p.TakeDamage(splashDinfo);
                        }
                    }
                }
            });
        }

        private static void ApplyBonusTypedDamage(Thing victim, Pawn attacker, ThingDef weaponDef, DamageDef dmgDef, float amount)
        {
            if (victim == null || victim.Destroyed || dmgDef == null || amount < 0.25f)
            {
                return;
            }

            Patch_Pawn_PreApplyDamage.RunWithRedirectGuard(() =>
            {
                DamageInfo bonus = new DamageInfo(dmgDef, amount, 0.25f, -1f, attacker, null, weaponDef);
                victim.TakeDamage(bonus);
            });
        }

        private static void HealAttackerInjuries(Pawn pawn, float totalHeal)
        {
            if (pawn?.health?.hediffSet == null || totalHeal <= 0.1f)
            {
                return;
            }

            List<Hediff_Injury> injuries = new List<Hediff_Injury>();
            pawn.health.hediffSet.GetHediffs(ref injuries, h => h.CanHealNaturally() && h.Severity > 0f);
            if (injuries.Count == 0)
            {
                return;
            }

            float remaining = totalHeal;
            for (int i = 0; i < injuries.Count && remaining > 0.05f; i++)
            {
                float heal = Mathf.Min(remaining, injuries[i].Severity);
                injuries[i].Heal(heal);
                remaining -= heal;
            }
        }

        private static void TryRestoreAttackerSanity(Pawn pawn, float severityReduction)
        {
            if (pawn?.health?.hediffSet == null || severityReduction <= 0f)
            {
                return;
            }

            int now = Find.TickManager?.TicksGame ?? 0;
            if (LastCalmTickByPawn.TryGetValue(pawn.thingIDNumber, out int lastTick) && now - lastTick < 60)
            {
                return;
            }

            LastCalmTickByPawn[pawn.thingIDNumber] = now;
            Hediff mental = pawn.health.hediffSet.GetFirstHediffOfDef(Defs.HediffDefOf.LC_MentalDamage);
            if (mental != null && mental.Severity > 0f)
            {
                mental.Severity = Mathf.Max(0f, mental.Severity - severityReduction);
            }
        }

        private static void AccumulateItem(ThingDef def, Dictionary<string, SetAccumulator> buckets)
        {
            if (!TryExtractSetKey(def, out string setKey, out bool isWeapon, out bool isSuit, out bool isGift))
            {
                return;
            }

            if (!buckets.TryGetValue(setKey, out SetAccumulator acc))
            {
                acc = new SetAccumulator();
                buckets[setKey] = acc;
            }

            if (isWeapon) acc.HasWeapon = true;
            if (isSuit) acc.HasSuit = true;
            if (isGift) acc.HasGift = true;

            LCRiskLevel itemRisk = LCRiskLevel.ZAYIN;
            if (isWeapon && FourColorOverrides.TryGetWeaponProfile(def, out var wp))
            {
                itemRisk = wp.riskLevel;
            }
            else if (isSuit && FourColorOverrides.TryGetApparelProfile(def, out var ap))
            {
                itemRisk = ap.riskLevel;
            }

            if (itemRisk > acc.HighestRisk)
            {
                acc.HighestRisk = itemRisk;
            }
        }

        private static string ResolveSignatureKey(string setKey)
        {
            switch (setKey)
            {
                case "NothingThere": return "LC_EgoResonance_Sig_NothingThere";
                case "JudgementBird": return "LC_EgoResonance_Sig_JudgementBird";
                case "BigBird": return "LC_EgoResonance_Sig_BigBird";
                case "BurrowingHeaven": return "LC_EgoResonance_Sig_BurrowingHeaven";
                case "DerFreischutz": return "LC_EgoResonance_Sig_DerFreischutz";
                case "LittleRedRidingHoodedMercenary": return "LC_EgoResonance_Sig_LittleRed";
                case "FuneralOfDeadButterflies": return "LC_EgoResonance_Sig_Funeral";
                default: return "LC_EgoResonance_Sig_Generic";
            }
        }
    }
}
