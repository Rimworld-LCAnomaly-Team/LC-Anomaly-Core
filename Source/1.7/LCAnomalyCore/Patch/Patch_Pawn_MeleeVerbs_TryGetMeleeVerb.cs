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
    /// 若缓存的近战动词并非来自当前主手 E.G.O. 武器（如换装前遗留的拳脚或地形攻击），立即清空缓存强制重选。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryGetMeleeVerb))]
    public static class Patch_Pawn_MeleeVerbs_TryGetMeleeVerb
    {
        public static void Prefix(Pawn_MeleeVerbs __instance, ref Verb ___curMeleeVerb)
        {
            if (___curMeleeVerb == null)
            {
                return;
            }

            Pawn pawn = __instance?.Pawn;
            if (pawn == null || pawn.MentalStateDef == MentalStateDefOf.SocialFighting)
            {
                return;
            }

            ThingWithComps primary = pawn.equipment?.Primary;
            if (EgoWeaponMeleePatchUtility.ShouldForcePrimaryMeleeVerbs(primary)
                && ___curMeleeVerb.EquipmentSource != primary
                && EgoWeaponMeleePatchUtility.HasUsablePrimaryMeleeVerb(pawn, primary))
            {
                ___curMeleeVerb = null;
            }
        }
    }
}
