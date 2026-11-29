using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.ShouldBeDead))]
    public static class Patch_Pawn_HealthTracker_ShouldBeDead_LCUnifiedHealth
    {
        public static bool Prefix(Pawn ___pawn, ref bool __result)
        {
            if (!LCEntityHealthUtility.UsesUnifiedHealthPool(___pawn))
            {
                return true;
            }

            if (___pawn.Dead)
            {
                __result = true;
                return false;
            }

            if (___pawn.health?.hediffSet?.HasPreventsDeath == true)
            {
                __result = false;
                return false;
            }

            __result = LCEntityHealthUtility.IsHealthDepleted(___pawn);
            return false;
        }
    }
}
