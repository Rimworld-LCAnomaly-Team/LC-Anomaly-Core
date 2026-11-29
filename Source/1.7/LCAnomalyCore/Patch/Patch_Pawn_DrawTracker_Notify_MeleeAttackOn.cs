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
    /// 当 E.G.O. 武器正在播放自定义身法/挥砍动画时，抑制原版近战抖动位移以免叠加错位。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_DrawTracker), nameof(Pawn_DrawTracker.Notify_MeleeAttackOn))]
    public static class Patch_Pawn_DrawTracker_Notify_MeleeAttackOn
    {
        public static bool Prefix(Pawn ___pawn)
        {
            if (___pawn != null && EgoWeaponAnimationManager.IsPlaying(___pawn))
            {
                return false;
            }

            return true;
        }
    }
}
