using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitReportFor))]
    internal static class Patch_ShotReport_HitReportFor_FourColor
    {
        private static readonly FieldInfo CoversField = AccessTools.Field(typeof(ShotReport), "covers");
        private static readonly FieldInfo CoversBlockField = AccessTools.Field(typeof(ShotReport), "coversOverallBlockChance");
        private static readonly FieldInfo ShooterDistField = AccessTools.Field(typeof(ShotReport), "factorFromShooterAndDist");
        private static readonly FieldInfo EquipmentField = AccessTools.Field(typeof(ShotReport), "factorFromEquipment");
        private static readonly FieldInfo TargetSizeField = AccessTools.Field(typeof(ShotReport), "factorFromTargetSize");
        private static readonly FieldInfo WeatherField = AccessTools.Field(typeof(ShotReport), "factorFromWeather");
        private static readonly FieldInfo ForcedMissField = AccessTools.Field(typeof(ShotReport), "forcedMissRadius");
        private static readonly FieldInfo DarknessField = AccessTools.Field(typeof(ShotReport), "offsetFromDarkness");
        private static readonly FieldInfo GasField = AccessTools.Field(typeof(ShotReport), "factorFromCoveringGas");
        private static readonly FieldInfo DistanceField = AccessTools.Field(typeof(ShotReport), "distance");

        private static void Postfix(ref ShotReport __result, Thing caster, Verb verb, LocalTargetInfo target)
        {
            if (!FourColorHitRuleHelper.ShouldGuaranteeHit(caster, verb))
            {
                return;
            }

            object boxed = __result;
            CoversField?.SetValue(boxed, new List<CoverInfo>());
            CoversBlockField?.SetValue(boxed, 0f);
            ShooterDistField?.SetValue(boxed, 1f);
            EquipmentField?.SetValue(boxed, 1f);
            WeatherField?.SetValue(boxed, 1f);
            GasField?.SetValue(boxed, 1f);
            DarknessField?.SetValue(boxed, 0f);
            ForcedMissField?.SetValue(boxed, 0f);

            float dist = DistanceField != null ? (float)DistanceField.GetValue(boxed) : 0f;
            bool hasPronePenalty = target.HasThing
                && target.Thing is Pawn targetPawn
                && dist >= 4.5f
                && targetPawn.GetPosture() != PawnPosture.Standing;
            TargetSizeField?.SetValue(boxed, hasPronePenalty ? 2f : 1f);

            __result = (ShotReport)boxed;
        }
    }
}
