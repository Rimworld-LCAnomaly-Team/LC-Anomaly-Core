using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitReportFor))]
    internal static class Patch_ShotReport_HitReportFor_FourColor
    {
        private static readonly AccessTools.StructFieldRef<ShotReport, TargetInfo> Target = AccessTools.StructFieldRefAccess<ShotReport, TargetInfo>("target");
        private static readonly AccessTools.StructFieldRef<ShotReport, List<CoverInfo>> Covers = AccessTools.StructFieldRefAccess<ShotReport, List<CoverInfo>>("covers");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> BlockChance = Field("coversOverallBlockChance");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> Aim = Field("factorFromShooterAndDist");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> Equipment = Field("factorFromEquipment");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> Size = Field("factorFromTargetSize");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> Weather = Field("factorFromWeather");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> ForcedMiss = Field("forcedMissRadius");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> Darkness = Field("offsetFromDarkness");
        private static readonly AccessTools.StructFieldRef<ShotReport, float> Gas = Field("factorFromCoveringGas");
        private static AccessTools.StructFieldRef<ShotReport, float> Field(string name)
            => AccessTools.StructFieldRefAccess<ShotReport, float>(name);

        private static void Postfix(ref ShotReport __result, Thing caster, Verb verb, LocalTargetInfo target)
        {
            if (!LCCombatAccuracy.TryGetReport(caster, verb?.EquipmentSource?.def, target.Thing, out var report))
                return;

            // 仅报告使用目标格，消除原版近距离处决倍率和倒地折扣。发射仍使用原目标和射线。
            Target(ref __result) = new TargetInfo(target.Cell, caster.Map);
            Aim(ref __result) = report.AimChance;
            Equipment(ref __result) = Size(ref __result) = Weather(ref __result) = Gas(ref __result) = 1f;
            Darkness(ref __result) = ForcedMiss(ref __result) = 0f;
            if (report.Guaranteed)
            {
                Covers(ref __result).Clear();
                BlockChance(ref __result) = 0f;
            }
        }
    }
}
