using Verse;

namespace LCAnomalyCore.ModExtensions;

/// <summary>读取实际穿戴的饰品，不修改永久四维数值。成功率按百分点给出。</summary>
public sealed class EgoGiftBonus : DefModExtension
{
    public int sanity;
    public int success;
    public ThingDef matchingSuit;
    public int setSanity;

    public ThingDef matchingTarget;
    public ThingDef matchingWeapon;
    public int conditionalSuccess;
    public float injuryHealing;

    public static int Total(Pawn pawn, bool work) => Total(pawn, work, null);

    public static int Total(Pawn pawn, bool work, ThingDef workTarget)
    {
        var gear = pawn?.apparel?.WornApparel;
        if (gear == null) return 0;
        int total = 0;
        for (int i = 0; i < gear.Count; i++)
        {
            var bonus = gear[i].def.GetModExtension<EgoGiftBonus>();
            if (bonus == null) continue;
            total += work ? bonus.success : bonus.sanity;
            if (work)
            {
                if (bonus.conditionalSuccess != 0 && (bonus.matchingTarget == null || bonus.matchingTarget == workTarget) &&
                    (bonus.matchingWeapon == null || bonus.matchingWeapon == pawn.equipment?.Primary?.def))
                    total += bonus.conditionalSuccess;
                continue;
            }
            if (bonus.matchingSuit == null) continue;
            for (int j = 0; j < gear.Count; j++)
            {
                if (gear[j].def != bonus.matchingSuit) continue;
                total += bonus.setSanity;
                break;
            }
        }
        return total;
    }
}
