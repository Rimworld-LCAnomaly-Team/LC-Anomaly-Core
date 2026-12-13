using HarmonyLib;
using LCAnomalyCore.Damage;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetNonMissChance")]
    internal static class Patch_VerbMeleeAttack_GetNonMissChance_FourColor
    {
        private static void Postfix(Verb_MeleeAttack __instance, LocalTargetInfo target, ref float __result)
        {
            if (LCCombatAccuracy.TryGetReport(__instance.caster, __instance.EquipmentSource?.def, target.Thing, out var report))
                __result = report.AimChance;
        }
    }
}
