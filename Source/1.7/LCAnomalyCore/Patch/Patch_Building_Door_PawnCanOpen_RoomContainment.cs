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
    [HarmonyPatch(typeof(Building_Door), nameof(Building_Door.PawnCanOpen))]
    public static class Patch_Building_Door_PawnCanOpen_RoomContainment
    {
        public static void Postfix(Building_Door __instance, Pawn p, ref bool __result)
        {
            if (Patch_RoomContainment.IsContainedInRoom(p))
            {
                __result = false;
                return;
            }

            if (Patch_RoomContainment.IsBreachedAbnormality(p))
            {
                __result = true;
                return;
            }

            if (__result && Patch_RoomContainment.IsDoorLockedByActiveWork(__instance))
            {
                __result = false;
            }
        }
    }
}
