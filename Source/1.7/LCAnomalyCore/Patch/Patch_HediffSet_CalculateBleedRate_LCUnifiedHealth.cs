using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(HediffSet), "CalculateBleedRate")]
    public static class Patch_HediffSet_CalculateBleedRate_LCUnifiedHealth
    {
        public static bool Prefix(Pawn ___pawn, ref float __result)
        {
            if (!LCEntityHealthUtility.UsesUnifiedHealthPool(___pawn))
            {
                return true;
            }

            __result = 0f;
            return false;
        }
    }
}
