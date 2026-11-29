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
    /// 持握 E.G.O. 武器近战时屏蔽无手拳头/头部/牙齿以及 4% 地形泥沙攻击，确保 100% 使用主武器本身的攻击动作。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.GetUpdatedAvailableVerbsList))]
    public static class Patch_Pawn_MeleeVerbs_GetUpdatedAvailableVerbsList
    {
        public static void Postfix(Pawn_MeleeVerbs __instance, bool terrainTools, List<VerbEntry> __result)
        {
            Pawn pawn = __instance?.Pawn;
            if (pawn == null || pawn.MentalStateDef == MentalStateDefOf.SocialFighting || __result == null)
            {
                return;
            }

            ThingWithComps primary = pawn.equipment?.Primary;
            if (!EgoWeaponMeleePatchUtility.ShouldForcePrimaryMeleeVerbs(primary)
                || !EgoWeaponMeleePatchUtility.HasUsablePrimaryMeleeVerb(pawn, primary))
            {
                return;
            }

            if (terrainTools)
            {
                __result.Clear();
                return;
            }

            List<Verb> primaryVerbs = new List<Verb>();
            for (int i = 0; i < __result.Count; i++)
            {
                Verb v = __result[i].verb;
                if (v != null && v.EquipmentSource == primary)
                {
                    primaryVerbs.Add(v);
                }
            }

            if (primaryVerbs.Count > 0 && primaryVerbs.Count < __result.Count)
            {
                float highestWeight = 0f;
                for (int i = 0; i < primaryVerbs.Count; i++)
                {
                    float w = VerbUtility.InitialVerbWeight(primaryVerbs[i], pawn);
                    if (w > highestWeight)
                    {
                        highestWeight = w;
                    }
                }

                __result.Clear();
                for (int i = 0; i < primaryVerbs.Count; i++)
                {
                    __result.Add(new VerbEntry(primaryVerbs[i], pawn, primaryVerbs, highestWeight));
                }
            }
        }
    }
}
