using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Damage
{
    /// <summary>仅在普攻入口调用。特殊动作、范围伤害和伤害结算本身不掷命中。</summary>
    public static class LCCombatAccuracy
    {
        public static LCHitMode Mode => Setting_LCAnomalyCore_Main.Settings?.HitMode ?? LCHitMode.Lobotomy;

        internal static bool TryResolveAttack(Thing attacker, ThingDef weapon, out LCRiskLevel level, out bool guaranteed)
        {
            LCHitMode mode = Mode;
            guaranteed = mode == LCHitMode.Guaranteed;
            level = LCRiskLevel.ZAYIN;
            if (weapon != null && FourColorOverrides.TryGetWeaponProfile(weapon, out var profile)
                && (profile.isAuthoredEgo || profile.source == FourColorProfileSource.UserOverride))
            {
                level = profile.riskLevel;
                guaranteed |= profile.guaranteedHit;
                return guaranteed || mode == LCHitMode.Lobotomy;
            }

            // 天生攻击的 EquipmentSource 可能为空，也可能指向攻击者自己。
            return mode != LCHitMode.Vanilla && attacker is Pawn && DamageUtils.TryGetEntityRiskLevel(attacker.def, out level);
        }

        public static LCRiskLevel DefenseLevel(Thing target)
        {
            if (target is not Pawn pawn)
                return LCRiskLevel.ZAYIN;
            if (DamageUtils.TryGetEntityRiskLevel(pawn.def, out var entity))
                return entity;

            // 无护甲的种族可单独配置命中防御等级，不改变四色伤害的抗性和等级压制。
            int raceLevel = FourColorOverrides.GetRaceProfile(pawn.def).hitRiskLevel;
            LCRiskLevel best = raceLevel is >= 1 and <= 5 ? (LCRiskLevel)raceLevel : LCRiskLevel.ZAYIN;
            if (pawn.apparel != null)
            {
                foreach (Apparel item in pawn.apparel.WornApparel)
                {
                    if (FourColorOverrides.TryGetApparelProfile(item.def, out var armor)
                        && (armor.isAuthoredEgo || armor.source == FourColorProfileSource.UserOverride)
                        && armor.riskLevel > best)
                        best = armor.riskLevel;
                }
            }
            return best;
        }

        private static EPawnLevel Justice(Thing thing)
        {
            if (thing is Pawn pawn && pawn.GetComp<CompPawnStatus>() is { Enabled: true } status
                && !DamageUtils.TryGetEntityRiskLevel(pawn.def, out _))
                return status.GetPawnStatusELevel(EPawnStatus.Justice);
            return 0;
        }

        public static bool TryGetReport(Thing attacker, ThingDef weapon, Thing target, out LCHitReport report)
        {
            report = default;
            if (!TryResolveAttack(attacker, weapon, out var level, out bool guaranteed))
                return false;
            report = new LCHitReport(level, DefenseLevel(target), Justice(attacker), Justice(target), guaranteed);
            return true;
        }

        public static float PassCoverChance(Thing attacker, Thing target)
        {
            if (attacker?.Map == null || target?.Map != attacker.Map || !target.def.CanBenefitFromCover)
                return 1f;
            return 1f - CoverUtility.CalculateOverallBlockChance(target, attacker.Position, attacker.Map);
        }

        /// <summary>给不经过 Verb 的实体普攻使用。同一击的多色伤害和附加效果必须共用结果。</summary>
        public static bool RollDirectAttack(Pawn attacker, Thing target, bool ranged = false)
        {
            if (ranged)
                return ResolveDirectShot(attacker, target).Thing == target;
            if (!TryGetReport(attacker, null, target, out var report) || Rand.Chance(report.AimChance))
                return true;
            ShowMiss(target);
            return false;
        }

        /// <summary>同一次射击共用一个落点。命中、掩体拦截、偏离三者互斥。</summary>
        public static LocalTargetInfo ResolveDirectShot(Pawn attacker, Thing target)
        {
            if (attacker?.Map == null || target?.Map != attacker.Map)
                return LocalTargetInfo.Invalid;
            if (!TryGetReport(attacker, null, target, out var report))
                return target;
            if (!GenSight.LineOfSight(attacker.Position, target.Position, attacker.Map, true))
                return LocalTargetInfo.Invalid;
            if (report.Guaranteed)
                return target;

            float roll = Rand.Value;
            float chance = report.TotalChance(PassCoverChance(attacker, target));
            if (chance >= 1f || roll < chance)
                return target;

            ShowMiss(target);
            if (roll < report.AimChance && CoverUtility.CalculateCoverGiverSet(target, attacker.Position, attacker.Map)
                .TryRandomElementByWeight(c => c.BlockChance, out var cover))
                return cover.Thing;

            var line = new ShootLine(attacker.Position, target.Position);
            line.ChangeDestToMissWild(report.AimChance, false, attacker.Map);
            return line.Dest;
        }

        private static void ShowMiss(Thing target)
        {
            if (target?.Spawned == true)
                MoteMaker.ThrowText(target.DrawPos, target.Map, "LC_Hit_Miss".Translate());
        }
    }
}
