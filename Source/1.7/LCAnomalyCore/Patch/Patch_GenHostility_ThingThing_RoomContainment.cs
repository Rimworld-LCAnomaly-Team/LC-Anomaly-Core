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
    [HarmonyPatch(typeof(GenHostility), nameof(GenHostility.HostileTo), new[] { typeof(Thing), typeof(Thing) })]
    public static class Patch_GenHostility_ThingThing_RoomContainment
    {
        public static void Postfix(Thing a, Thing b, ref bool __result)
        {
            if (__result && (Patch_RoomContainment.IsContainedInRoom(a) || Patch_RoomContainment.IsContainedInRoom(b)))
            {
                __result = false;
            }
        }
    }
}
