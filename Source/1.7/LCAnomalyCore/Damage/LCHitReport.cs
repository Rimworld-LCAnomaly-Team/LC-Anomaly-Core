using System;
using LCAnomalyCore.Comp.Pawns;

namespace LCAnomalyCore.Damage
{
    /// <summary>一次普攻的命中组成。掩体由射线和投射物处理，不计入近战与瞄准概率。</summary>
    public readonly struct LCHitReport
    {
        private static readonly int[] BaseByDifference = { 60, 70, 78, 85, 90, 95, 98, 100, 100 };
        private static readonly int[] AccuracyByJustice = { 0, 0, 1, 2, 3, 5, 8 };
        private static readonly int[] DodgeByJustice = { 0, 0, 2, 4, 6, 8, 12 };

        public readonly LCRiskLevel Attack;
        public readonly LCRiskLevel Defense;
        public readonly EPawnLevel AttackerJustice;
        public readonly EPawnLevel DefenderJustice;
        public readonly bool Guaranteed;

        public LCHitReport(LCRiskLevel attack, LCRiskLevel defense, EPawnLevel attackerJustice = 0,
            EPawnLevel defenderJustice = 0, bool guaranteed = false)
        {
            Attack = attack;
            Defense = defense;
            AttackerJustice = attackerJustice;
            DefenderJustice = defenderJustice;
            Guaranteed = guaranteed;
        }

        public int BasePercent => BaseByDifference[Math.Clamp((int)Attack - (int)Defense, -4, 4) + 4];
        public int AccuracyBonus => AccuracyByJustice[Math.Clamp((int)AttackerJustice, 0, 6)];
        public int DodgePenalty => DodgeByJustice[Math.Clamp((int)DefenderJustice, 0, 6)];
        public float AimChance => Guaranteed ? 1f : Math.Clamp(BasePercent + AccuracyBonus - DodgePenalty, 0, 100) / 100f;
        public float TotalChance(float passCoverChance) => Guaranteed ? 1f : AimChance * Math.Clamp(passCoverChance, 0f, 1f);
    }
}
