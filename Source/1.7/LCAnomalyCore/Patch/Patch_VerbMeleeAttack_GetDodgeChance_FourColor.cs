using HarmonyLib;
using LCAnomalyCore.Damage;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetDodgeChance")]
    internal static class Patch_VerbMeleeAttack_GetDodgeChance_FourColor
    {
        private static void Postfix(Verb_MeleeAttack __instance, LocalTargetInfo target, ref float __result)
        {
            if (LCCombatAccuracy.TryResolveAttack(__instance.caster, __instance.EquipmentSource?.def, out _, out _))
                __result = 0f;
        }
    }
}
