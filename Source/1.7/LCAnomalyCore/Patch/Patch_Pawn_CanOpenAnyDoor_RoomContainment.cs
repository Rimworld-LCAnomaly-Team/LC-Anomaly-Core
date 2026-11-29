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
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.CanOpenAnyDoor), MethodType.Getter)]
    public static class Patch_Pawn_CanOpenAnyDoor_RoomContainment
    {
        public static void Postfix(Pawn __instance, ref bool __result)
        {
            if (!__result && Patch_RoomContainment.IsBreachedAbnormality(__instance))
            {
                __result = true;
            }
        }
    }
}
