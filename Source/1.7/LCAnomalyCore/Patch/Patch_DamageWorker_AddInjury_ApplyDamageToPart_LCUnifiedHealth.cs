using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(DamageWorker_AddInjury), "ApplyDamageToPart")]
    public static class Patch_DamageWorker_AddInjury_ApplyDamageToPart_LCUnifiedHealth
    {
        public static void Prefix(ref DamageInfo dinfo, Pawn pawn)
        {
            if (!LCEntityHealthUtility.UsesUnifiedHealthPool(pawn))
            {
                return;
            }

            BodyPartRecord corePart = pawn.RaceProps?.body?.corePart;
            if (corePart != null)
            {
                dinfo.SetHitPart(corePart);
            }

            dinfo.SetAllowDamagePropagation(false);
        }
    }
}
