using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 在 E.G.O. 武器技能/挥砍动作播放期间，为持握者的整个渲染树叠加后仰/前倾与冲刺步法偏移。
    /// </summary>
    [HarmonyPatch(typeof(PawnRenderTree), nameof(PawnRenderTree.ParallelPreDraw))]
    public static class Patch_PawnRenderTree_EgoWeaponBodyPose
    {
        /// <summary>在构建绘制矩阵前注入无锁缓存的身体位移与倾角。</summary>
        public static void Prefix(PawnRenderTree __instance, ref PawnDrawParms parms)
        {
            if (parms.Portrait)
            {
                return;
            }

            Pawn pawn = parms.pawn ?? __instance?.pawn;
            if (pawn == null)
            {
                return;
            }

            if (EgoWeaponAnimationManager.TryGetBodyTransform(pawn, out Vector3 offset, out float leanDeg))
            {
                parms.matrix *= Matrix4x4.TRS(offset, Quaternion.AngleAxis(leanDeg, Vector3.up), Vector3.one);
            }
        }
    }
}
