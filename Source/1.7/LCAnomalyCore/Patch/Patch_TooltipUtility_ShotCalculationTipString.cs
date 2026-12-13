using System.Text;
using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Interface;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(TooltipUtility), nameof(TooltipUtility.ShotCalculationTipString))]
    internal static class Patch_TooltipUtility_ShotCalculationTipString
    {
        private static bool Prefix(Thing target, ref string __result)
        {
            if (Patch_RoomContainment.IsContainedInRoom(target))
            {
                __result = string.Empty;
                return false;
            }

            if (target is not (Pawn or Building) || !target.Spawned
                || Find.Selector.SingleSelectedThing is not Pawn attacker || attacker == target
                || attacker.Map != target.Map || attacker.Dead || attacker.Downed
                || (attacker.IsPlayerControlled && !attacker.Drafted)
                || attacker is LC_EntityBasePawn { IsHeldInContainment: true })
                return true;

            ThingWithComps weapon = attacker.equipment?.Primary;
            if (!LCCombatAccuracy.TryGetReport(attacker, weapon?.def, target, out var report))
                return true;

            // 不调用 TryGetMeleeVerb。悬停不能消耗随机数或改变攻击选择。
            Verb verb = attacker.equipment?.PrimaryEq?.PrimaryVerb;
            float directRange = (attacker as ILCDirectRangedAttack)?.RangedAttackRange(target) ?? 0f;
            bool ranged = verb is Verb_LaunchProjectile || directRange > 0f;
            if (verb is Verb_LaunchProjectile && !verb.CanHitTarget(target))
                return true; // 原版显示射程或射线受阻
            if (directRange > 0f && (attacker.Position.DistanceTo(target.Position) > directRange
                || !GenSight.LineOfSight(attacker.Position, target.Position, attacker.Map, true)))
            {
                __result = "CannotHit".Translate() + "\n";
                return false;
            }
            if (!ranged && weapon == null && attacker.def.tools.NullOrEmpty() && attacker is not ILCMeleeAnimation)
                return true;

            float pass = ranged && !report.Guaranteed ? LCCombatAccuracy.PassCoverChance(attacker, target) : 1f;
            var text = new StringBuilder();
            text.AppendLine((ranged ? "LC_Hit_Ranged" : "LC_Hit_Melee").Translate(report.TotalChance(pass).ToStringPercent("0.#")));
            if (report.Guaranteed)
            {
                text.AppendLine("  " + "LC_Hit_Guaranteed".Translate());
            }
            else
            {
                text.AppendLine("  " + "LC_Hit_Base".Translate(report.Attack.ToString(), report.Defense.ToString(), report.BasePercent));
                if (report.AttackerJustice != 0)
                    text.AppendLine("  " + "LC_Hit_Accuracy".Translate(report.AttackerJustice.ToString(), report.AccuracyBonus));
                if (report.DefenderJustice != 0)
                    text.AppendLine("  " + "LC_Hit_Dodge".Translate(report.DefenderJustice.ToString(), report.DodgePenalty));
                if (pass < 1f)
                    text.AppendLine("  " + "LC_Hit_Cover".Translate(report.AimChance.ToStringPercent(), pass.ToStringPercent("0.#")));
            }

            if (verb is Verb_LaunchProjectile && target is Pawn { Faction: null, InAggroMentalState: false } animal
                && animal.AnimalOrWildMan())
            {
                float chance = PawnUtility.GetManhunterOnDamageChance(animal, attacker);
                if (chance > 0f)
                    text.AppendLine().AppendLine("ManhunterPerHit".Translate() + ": " + chance.ToStringPercent());
            }
            __result = text.ToString();
            return false;
        }
    }
}
