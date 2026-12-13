using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>仅限制攻击目标，保留收容工作、交互及普通选择。</summary>
    [HarmonyPatch]
    internal static class Patch_ContainedAttack
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(FloatMenuOptionProvider_DraftedAttack), "CanTarget")]
        private static void FilterMenu(Thing clickedThing, ref bool __result)
        {
            if (__result && Patch_RoomContainment.IsContainedInRoom(clickedThing))
                __result = false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(TargetingParameters), nameof(TargetingParameters.ForAttackAny))]
        private static void FilterAttackCursor(TargetingParameters __result)
        {
            var previous = __result.validator;
            __result.validator = target => !Patch_RoomContainment.IsContainedInRoom(target.Thing)
                && (previous == null || previous(target));
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(FloatMenuUtility), nameof(FloatMenuUtility.GetMeleeAttackAction))]
        private static bool FilterMelee(LocalTargetInfo target, ref string failStr, ref Action __result)
            => FilterAction(target, ref failStr, ref __result);

        [HarmonyPrefix]
        [HarmonyPatch(typeof(FloatMenuUtility), nameof(FloatMenuUtility.GetRangedAttackAction))]
        private static bool FilterAction(LocalTargetInfo target, ref string failStr, ref Action __result)
        {
            if (!Patch_RoomContainment.IsContainedInRoom(target.Thing))
                return true;
            failStr = "CannotHit".Translate();
            __result = null;
            return false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Verb), nameof(Verb.CanHitTargetFrom))]
        private static void FilterHit(Verb __instance, LocalTargetInfo targ, ref bool __result)
        {
            if (__result && __instance.verbProps.violent && Patch_RoomContainment.IsContainedInRoom(targ.Thing))
                __result = false;
        }
    }
}
