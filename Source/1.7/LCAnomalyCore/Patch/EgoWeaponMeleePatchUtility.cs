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
    internal static class EgoWeaponMeleePatchUtility
    {
        public static bool ShouldForcePrimaryMeleeVerbs(ThingWithComps primary)
        {
            if (primary?.def == null)
            {
                return false;
            }

            if (EgoWeaponAnimationManager.TryGetHandler(primary.def.defName, out _))
            {
                return true;
            }

            return primary.def.IsMeleeWeapon && primary.def.HasModExtension<FourColorWeaponExtension>();
        }

        public static bool HasUsablePrimaryMeleeVerb(Pawn pawn, ThingWithComps primary)
        {
            List<Verb> verbs = primary?.GetComp<CompEquippable>()?.AllVerbs;
            if (verbs == null)
            {
                return false;
            }

            for (int i = 0; i < verbs.Count; i++)
            {
                Verb v = verbs[i];
                if (v != null && v.IsMeleeAttack && v.IsStillUsableBy(pawn))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
