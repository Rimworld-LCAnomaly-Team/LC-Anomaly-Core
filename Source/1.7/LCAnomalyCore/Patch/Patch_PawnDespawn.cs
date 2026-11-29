using System;
using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Hediffs;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 关于Pawn的补丁（为了提供DeSpawn警报点数）
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DeSpawn))]
    public class Patch_PawnDespawn
    {
        /// <summary>
        /// PostFix
        /// </summary>
        /// <param name="__instance">原来的反射对象</param>
        /// <param name="mode">消失模式</param>
        private static void Postfix(Pawn __instance, DestroyMode mode = DestroyMode.Vanish)
        {
            //Log.Warning("Patch_Pawn.Despawn 注入成功");

            //似了后DeSpawn不重复计算
            //if(!__instance.Dead)
            //    PatchPawnUtils.CalculateWarningPoints(__instance);
        }
    }
}
