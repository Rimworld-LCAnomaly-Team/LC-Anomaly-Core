using HarmonyLib;
using LCAnomalyCore.Interface;
using RimWorld;
using Verse;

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
                return;
            }

            // 仅覆盖同图的两个出逃实体，普通 Pawn 和阵营关系仍由原版决定。
            if (a is ILCBreachCombatant first && b is ILCBreachCombatant second &&
                a != b && a is Pawn { Spawned: true, Dead: false } &&
                b is Pawn { Spawned: true, Dead: false } && a.Map == b.Map &&
                first.BreachGroup is int groupA && second.BreachGroup is int groupB)
            {
                __result = groupA != groupB;
            }
        }
    }
}
