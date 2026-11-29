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
    /// <summary>在远程静止射击或待命接敌即将开火时，优先自动施放就绪的 E.G.O. 主动技能。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.TryStartAttack))]
    public static class Patch_Pawn_TryStartAttack_EgoAutoCast
    {
        public static bool Prefix(Pawn __instance, LocalTargetInfo targ, ref bool __result)
        {
            JobDef curJobDef = __instance?.CurJobDef;
            if (curJobDef != JobDefOf.AttackStatic && curJobDef != JobDefOf.Wait_Combat)
            {
                return true;
            }

            if (!EgoWeaponAutoCastUtility.TryGetReadyAutoCastAbility(__instance, out Ability ability, out _))
            {
                return true;
            }

            bool requireActiveThreat = curJobDef == JobDefOf.Wait_Combat;
            if (EgoWeaponAutoCastUtility.TryExecuteAutoCast(__instance, ability, targ.Thing, requireActiveThreat))
            {
                __result = true;
                return false;
            }

            return true;
        }
    }
}
