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
    /// <summary>在标准尺寸的 E.G.O. 技能格（冷却遮罩之上）绘制右下角自动施放复选框。</summary>
    [HarmonyPatch(typeof(Command_Ability), nameof(Command_Ability.GizmoOnGUI))]
    public static class Patch_Command_Ability_GizmoOnGUI
    {
        public static void Postfix(Command_Ability __instance, Vector2 topLeft, float maxWidth)
        {
            Rect butRect = new Rect(topLeft.x, topLeft.y, __instance.GetWidth(maxWidth), 75f);
            EgoWeaponAutoCastUtility.DrawAutoCastCheckbox(__instance, butRect, shrunk: false);
        }
    }
}
