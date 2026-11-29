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
    /// <summary>每 15 Tick 轮询战斗中（追击或征召自由开火待命）的近战 E.G.O. 持握者，在进入中距离技能射程时自动释放。</summary>
    [HarmonyPatch(typeof(Pawn_AbilityTracker), nameof(Pawn_AbilityTracker.AbilitiesTick))]
    public static class Patch_Pawn_AbilityTracker_AbilitiesTick_EgoAutoCast
    {
        public static void Postfix(Pawn_AbilityTracker __instance)
        {
            Pawn pawn = __instance?.pawn;
            if (pawn == null || !pawn.IsHashIntervalTick(15))
            {
                return;
            }

            if (!EgoWeaponAutoCastUtility.TryGetReadyAutoCastAbility(pawn, out Ability ability, out _))
            {
                return;
            }

            JobDef curJobDef = pawn.CurJobDef;
            if (curJobDef == JobDefOf.AttackMelee || curJobDef == JobDefOf.AttackStatic)
            {
                EgoWeaponAutoCastUtility.TryExecuteAutoCast(pawn, ability, pawn.CurJob?.targetA.Thing, requireActiveThreat: false);
            }
            else if (curJobDef == JobDefOf.Wait_Combat
                && pawn.Drafted
                && (pawn.drafter == null || pawn.drafter.FireAtWill)
                && (pawn.pather == null || !pawn.pather.Moving))
            {
                Pawn bestTarget = EgoWeaponAutoCastUtility.FindBestAutoCastTargetInRange(pawn, ability);
                if (bestTarget != null)
                {
                    EgoWeaponAutoCastUtility.TryExecuteAutoCast(pawn, ability, bestTarget, requireActiveThreat: true);
                }
            }
        }
    }
}
