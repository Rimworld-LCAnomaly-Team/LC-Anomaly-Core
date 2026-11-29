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
    [HarmonyPatch(typeof(GenHostility), nameof(GenHostility.HostileTo), new[] { typeof(Thing), typeof(Faction) })]
    public static class Patch_GenHostility_ThingFaction_RoomContainment
    {
        public static void Postfix(Thing t, ref bool __result)
        {
            if (__result && Patch_RoomContainment.IsContainedInRoom(t))
            {
                __result = false;
            }
        }
    }
}
