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
    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetDodgeChance")]
    internal static class Patch_VerbMeleeAttack_GetDodgeChance_FourColor
    {
        private static void Postfix(Verb_MeleeAttack __instance, LocalTargetInfo target, ref float __result)
        {
            if (__result <= 0f)
            {
                return;
            }

            if (FourColorHitRuleHelper.ShouldGuaranteeHit(__instance?.caster, __instance))
            {
                __result = 0f;
                return;
            }

            if (target.HasThing && target.Thing is Pawn targetPawn && DamageUtils.TryGetEntityRiskLevel(targetPawn.def, out _))
            {
                float bodySize = targetPawn.BodySize;
                if (bodySize >= 1.2f)
                {
                    __result = 0f;
                }
                else if (bodySize >= 0.7f)
                {
                    __result *= 0.25f;
                }
                else
                {
                    __result *= 0.45f;
                }
            }
        }
    }
}
