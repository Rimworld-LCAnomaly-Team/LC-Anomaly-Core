using HarmonyLib;
using LCAnomalyCore.ModExtensions;
using Verse;

namespace LCAnomalyCore.Patch;

/// <summary>直接疗伤和自然愈合都经过此处。只修改本次恢复量，卸下饰品后没有遗留倍率。</summary>
[HarmonyPatch(typeof(Hediff_Injury), nameof(Hediff_Injury.Heal))]
internal static class Patch_GiftInjuryHealing
{
    private static void Prefix(Hediff_Injury __instance, ref float amount)
    {
        if (amount <= 0f || __instance.pawn?.apparel?.WornApparel is not { Count: > 0 } gear) return;
        float bonus = 0f;
        for (int i = 0; i < gear.Count; i++)
            bonus += gear[i].def.GetModExtension<EgoGiftBonus>()?.injuryHealing ?? 0f;
        amount *= 1f + bonus;
    }
}
