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
    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetNonMissChance")]
    internal static class Patch_VerbMeleeAttack_GetNonMissChance_FourColor
    {
        private static void Postfix(Verb_MeleeAttack __instance, ref float __result)
        {
            if (FourColorHitRuleHelper.ShouldGuaranteeHit(__instance?.caster, __instance))
            {
                __result = 1f;
            }
        }
    }
}
