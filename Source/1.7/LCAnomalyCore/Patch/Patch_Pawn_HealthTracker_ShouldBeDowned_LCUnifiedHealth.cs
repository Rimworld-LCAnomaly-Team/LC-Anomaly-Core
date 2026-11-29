using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.ShouldBeDowned))]
    public static class Patch_Pawn_HealthTracker_ShouldBeDowned_LCUnifiedHealth
    {
        public static bool Prefix(Pawn ___pawn, ref bool __result)
        {
            if (!LCEntityHealthUtility.UsesUnifiedHealthPool(___pawn))
            {
                return true;
            }

            __result = false;
            return false;
        }
    }
}
