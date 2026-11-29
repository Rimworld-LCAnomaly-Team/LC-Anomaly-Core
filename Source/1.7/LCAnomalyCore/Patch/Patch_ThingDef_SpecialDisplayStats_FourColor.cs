using System;
using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Damage;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Interface;
using LCAnomalyCore.Misc;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(ThingDef), nameof(ThingDef.SpecialDisplayStats))]
    internal static class Patch_ThingDef_SpecialDisplayStats_FourColor
    {
        private static IEnumerable<StatDrawEntry> Postfix(IEnumerable<StatDrawEntry> __result, ThingDef __instance, StatRequest req)
        {
            foreach (StatDrawEntry entry in __result)
            {
                yield return entry;
            }

            if (__instance == null || !__instance.IsWeapon || req.Thing == null)
            {
                yield break;
            }

            float blessingMult = GameComponent_LC.Instance?.GetWeaponBlessingMultiplier(req.Thing) ?? 1f;
            if (blessingMult > 1.0001f)
            {
                string bonusPct = $"+{(blessingMult - 1f) * 100f:0.#}%";
                yield return new StatDrawEntry(
                    StatCategoryDefOf.Weapon,
                    "LC_Stat_WeaponBlessing".Translate(),
                    bonusPct,
                    "LC_Stat_WeaponBlessingDesc".Translate(bonusPct),
                    2155);
            }
        }
    }
}
