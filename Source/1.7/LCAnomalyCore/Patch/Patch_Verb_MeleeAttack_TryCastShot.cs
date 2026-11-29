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
    /// 在 E.G.O. 武器近战出手瞬间（无论命中、未命中、被闪避、护盾吸收或击杀目标）触发专属普攻挥砍动画。
    /// </summary>
    [HarmonyPatch(typeof(Verb_MeleeAttack), "TryCastShot")]
    public static class Patch_Verb_MeleeAttack_TryCastShot
    {
        public static void Prefix(Verb_MeleeAttack __instance)
        {
            Pawn casterPawn = __instance?.CasterPawn;
            if (casterPawn == null || !casterPawn.Spawned || casterPawn.Dead
                || casterPawn.stances == null || casterPawn.stances.FullBodyBusy
                || casterPawn.MentalStateDef == MentalStateDefOf.SocialFighting)
            {
                return;
            }

            ThingWithComps primary = casterPawn.equipment?.Primary;
            if (primary == null || primary.def == null || __instance.EquipmentSource != primary)
            {
                return;
            }

            if (EgoWeaponAnimationManager.TryGetHandler(primary.def.defName, out IEgoWeaponAnimationHandler handler))
            {
                handler.OnNormalMeleeAttack(casterPawn, primary, __instance.CurrentTarget.Thing, __instance);
            }
        }
    }
}
