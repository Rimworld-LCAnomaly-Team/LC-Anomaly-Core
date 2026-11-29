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
    /// 关于Pawn的补丁（为了提供死亡警报点数）
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public class Patch_PawnKill
    {
        /// <summary>任意单位死亡后触发（供大鸟死亡计数等跨实体规则监听）。</summary>
        public static event Action<Pawn, DamageInfo?> OnAnyPawnKilled;

        /// <summary>
        /// Postfix
        /// </summary>
        /// <param name="__instance">原来的反射对象</param>
        /// <param name="dinfo">伤害信息</param>
        /// <param name="exactCulprit">?</param>
        private static void Postfix(Pawn __instance, DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            //Log.Warning("Patch_Pawn.Kill 注入成功");

            PatchPawnUtils.CalculateWarningPoints(__instance);
            OnAnyPawnKilled?.Invoke(__instance, dinfo);
        }
    }
}
