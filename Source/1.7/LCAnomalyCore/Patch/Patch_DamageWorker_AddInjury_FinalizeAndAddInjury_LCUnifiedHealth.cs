using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(
        typeof(DamageWorker_AddInjury),
        "FinalizeAndAddInjury",
        new[] { typeof(Pawn), typeof(Hediff_Injury), typeof(DamageInfo), typeof(Verse.DamageWorker.DamageResult) })]
    public static class Patch_DamageWorker_AddInjury_FinalizeAndAddInjury_LCUnifiedHealth
    {
        public static void Prefix(
            Pawn pawn,
            Hediff_Injury injury,
            Verse.DamageWorker.DamageResult result,
            out Patch_LCEntityUnifiedHealth.FinalizeInjuryState __state)
        {
            __state = default;
            if (!LCEntityHealthUtility.UsesUnifiedHealthPool(pawn) || injury == null)
            {
                return;
            }

            injury.destroysBodyParts = false;
            BodyPartRecord corePart = pawn.RaceProps?.body?.corePart;
            if (corePart != null)
            {
                injury.Part = corePart;
            }

            __state = new Patch_LCEntityUnifiedHealth.FinalizeInjuryState
            {
                active = true,
                prevTotalDealt = result?.totalDamageDealt ?? 0f,
                expectedDamage = Mathf.Max(0f, injury.Severity)
            };
        }

        public static void Postfix(
            Pawn pawn,
            Verse.DamageWorker.DamageResult result,
            ref float __result,
            Patch_LCEntityUnifiedHealth.FinalizeInjuryState __state)
        {
            if (!__state.active)
            {
                return;
            }

            if (result != null)
            {
                result.totalDamageDealt = __state.prevTotalDealt + __state.expectedDamage;
            }

            __result = __state.expectedDamage;
            pawn?.health?.summaryHealth?.Notify_HealthChanged();
        }
    }
}
