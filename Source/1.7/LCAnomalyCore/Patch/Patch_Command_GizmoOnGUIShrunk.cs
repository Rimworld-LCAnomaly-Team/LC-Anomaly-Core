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
    /// <summary>在缩小尺寸的 E.G.O. 技能格上方绘制紧凑右下角自动施放复选框。</summary>
    [HarmonyPatch(typeof(Command), nameof(Command.GizmoOnGUIShrunk))]
    public static class Patch_Command_GizmoOnGUIShrunk
    {
        public static void Postfix(Command __instance, Vector2 topLeft, float size)
        {
            if (__instance is Command_Ability cmdAbility)
            {
                EgoWeaponAutoCastUtility.DrawAutoCastCheckbox(cmdAbility, new Rect(topLeft.x, topLeft.y, size, size), shrunk: true);
            }
        }
    }
}
