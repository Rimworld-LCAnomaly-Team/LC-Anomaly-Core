using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace LCAnomalyCore.Patch
{
    /// <summary>在主按钮检测前处理 E.G.O. 技能格右下角勾选框点击事件。</summary>
    [HarmonyPatch(typeof(Command_Ability), "GizmoOnGUIInt")]
    public static class Patch_Command_Ability_GizmoOnGUIInt
    {
        public static void Prefix(Command_Ability __instance, Rect butRect, GizmoRenderParms parms)
        {
            EgoWeaponAutoCastUtility.HandleCheckboxInput(__instance, butRect, parms.shrunk);
        }
    }
}
