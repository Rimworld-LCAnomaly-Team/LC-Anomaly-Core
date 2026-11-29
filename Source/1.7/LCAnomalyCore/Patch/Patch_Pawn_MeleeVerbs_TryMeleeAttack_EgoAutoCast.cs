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
    /// <summary>在近战贴身出刀瞬间，若开启了自动施放且技能就绪则优先施放 E.G.O. 主动技能。</summary>
    [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
    public static class Patch_Pawn_MeleeVerbs_TryMeleeAttack_EgoAutoCast
    {
        public static bool Prefix(Pawn_MeleeVerbs __instance, Thing target, ref bool __result)
        {
            Pawn pawn = __instance?.Pawn;
            if (pawn == null || pawn.MentalStateDef == MentalStateDefOf.SocialFighting)
            {
                return true;
            }

            JobDef curJobDef = pawn.CurJobDef;
            if (curJobDef != JobDefOf.AttackMelee && curJobDef != JobDefOf.Wait_Combat)
            {
                return true;
            }

            if (!EgoWeaponAutoCastUtility.TryGetReadyAutoCastAbility(pawn, out Ability ability, out _))
            {
                return true;
            }

            bool requireActiveThreat = curJobDef == JobDefOf.Wait_Combat;
            if (EgoWeaponAutoCastUtility.TryExecuteAutoCast(pawn, ability, target, requireActiveThreat))
            {
                __result = true;
                return false;
            }

            return true;
        }
    }
}
