using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using RimWorld;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ThreatDisabled))]
    public static class Patch_Pawn_ThreatDisabled_RoomContainment
    {
        public static void Postfix(Pawn __instance, ref bool __result)
        {
            if (!__result && (Patch_RoomContainment.IsContainedInRoom(__instance)
                || (__instance is LC_EntityBasePawn abnormality && abnormality.EntityComp?.SuppressAutoTarget == true)))
            {
                __result = true;
            }
        }
    }
}
