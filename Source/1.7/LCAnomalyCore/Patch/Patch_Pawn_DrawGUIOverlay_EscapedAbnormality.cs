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
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DrawGUIOverlay))]
    public static class Patch_Pawn_DrawGUIOverlay_EscapedAbnormality
    {
        public static void Postfix(Pawn __instance)
        {
            UI.EscapedAbnormalityOverlayDrawer.DrawEscapedOverlay(__instance);
        }
    }
}
