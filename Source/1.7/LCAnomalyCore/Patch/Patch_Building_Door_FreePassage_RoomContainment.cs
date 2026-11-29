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
    [HarmonyPatch(typeof(Building_Door), nameof(Building_Door.FreePassage), MethodType.Getter)]
    public static class Patch_Building_Door_FreePassage_RoomContainment
    {
        public static void Postfix(Building_Door __instance, ref bool __result)
        {
            if (__result && Patch_RoomContainment.IsDoorLockedByActiveWork(__instance))
            {
                __result = false;
            }
        }
    }
}
