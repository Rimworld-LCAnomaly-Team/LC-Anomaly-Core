using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(SummaryHealthHandler), nameof(SummaryHealthHandler.SummaryHealthPercent), MethodType.Getter)]
    public static class Patch_SummaryHealthHandler_SummaryHealthPercent_LCUnifiedHealth
    {
        public static bool Prefix(Pawn ___pawn, ref float __result)
        {
            if (!LCEntityHealthUtility.UsesUnifiedHealthPool(___pawn))
            {
                return true;
            }

            __result = LCEntityHealthUtility.GetHealthPercent(___pawn);
            return false;
        }
    }
}
