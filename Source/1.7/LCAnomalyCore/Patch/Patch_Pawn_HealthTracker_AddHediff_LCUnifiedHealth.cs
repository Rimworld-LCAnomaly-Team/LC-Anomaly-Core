using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(
        typeof(Pawn_HealthTracker),
        nameof(Pawn_HealthTracker.AddHediff),
        new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(Verse.DamageWorker.DamageResult) })]
    public static class Patch_Pawn_HealthTracker_AddHediff_LCUnifiedHealth
    {
        public static bool Prefix(Pawn ___pawn, Hediff hediff, ref BodyPartRecord part)
        {
            if (!LCEntityHealthUtility.UsesUnifiedHealthPool(___pawn) || hediff == null)
            {
                return true;
            }

            if (!___pawn.Dead && hediff is Hediff_MissingPart)
            {
                return false;
            }

            if (hediff.def == RimWorld.HediffDefOf.BloodLoss)
            {
                return false;
            }

            if (hediff is Hediff_Injury injury)
            {
                injury.destroysBodyParts = false;
                BodyPartRecord corePart = ___pawn.RaceProps?.body?.corePart;
                if (corePart != null)
                {
                    part = corePart;
                    injury.Part = corePart;
                }
            }

            return true;
        }
    }
}
