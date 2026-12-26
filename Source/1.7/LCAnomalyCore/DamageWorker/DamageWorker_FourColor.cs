using LCAnomalyCore.Damage;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.DamageWorker
{
    /// <summary>表示 <c>DamageWorker_FourColor</c> 类型。</summary>
    public class DamageWorker_FourColor : DamageWorker_AddInjury
    {
        /// <summary>在实际命中时按抗性结算后的点数吸收伤害，不影响面板估算。</summary>
        public static event System.Func<Pawn,DamageInfo,float,bool> AbsorbAdjustedHit;

        /// <summary>仅在白伤实际扣除精神后通知，不对估算、吸收或镇压恐慌重复触发。</summary>
        public static event System.Action<Pawn, float> OnWhiteDamageTaken;

        /// <inheritdoc />
        public override DamageResult Apply(DamageInfo dinfo, Thing victim)
        {
            FourColorDamageExtension extension = dinfo.Def.GetModExtension<FourColorDamageExtension>();
            if (extension == null || extension.damageType == FourColorDamageType.None)
                return base.Apply(dinfo, victim);

            Map hitMap = victim?.MapHeld;
            Vector3 hitPos = victim == null
                ? Vector3.zero
                : (victim.Spawned ? victim.DrawPos : victim.PositionHeld.ToVector3Shifted());

            float adjustedAmount = DamageUtils.ComputeAdjustedDamage(dinfo, victim, extension.damageType,
                extension.riskLevel, out float effectiveResistance);
            if (effectiveResistance <= 0.001f || adjustedAmount <= 0f)
            {
                if (hitMap != null && effectiveResistance <= 0.001f)
                    DamageUtils.SpawnFourColorHitIndicator(extension.damageType, hitPos, hitMap, 0f, effectiveResistance);
                return new DamageResult();
            }

            if (victim is Pawn target && AbsorbAdjustedHit is { } handlers)
            {
                foreach (var absorb in System.Delegate.EnumerateInvocationList(handlers))
                    if (absorb(target,dinfo,adjustedAmount))
                    {
                        if (hitMap != null)
                            DamageUtils.SpawnFourColorHitIndicator(extension.damageType,hitPos,hitMap,0f,0f);
                        return new DamageResult();
                    }
            }
            dinfo.SetAmount(adjustedAmount);

            Pawn pawn = victim as Pawn;
            DamageResult result;
            switch (extension.damageType)
            {
                case FourColorDamageType.White:
                    result = DamageUtils.CanTakeMentalDamage(pawn)
                        ? ApplyMentalDamage(dinfo, pawn)
                        : base.Apply(dinfo, victim);
                    break;
                case FourColorDamageType.Black:
                    result = base.Apply(dinfo, victim);
                    if (pawn != null && !pawn.Dead)
                        DamageUtils.ApplyMentalDamage(pawn, adjustedAmount, dinfo);
                    break;
                case FourColorDamageType.Pale:
                    dinfo.SetAmount(GetPaleDamage(adjustedAmount, victim));
                    if (pawn != null)
                        dinfo.SetHitPart(pawn.RaceProps.body.corePart);
                    dinfo.SetIgnoreArmor(ignoreArmor: true);
                    result = base.Apply(dinfo, victim);
                    break;
                default:
                    result = base.Apply(dinfo, victim);
                    break;
            }

            if (hitMap != null && adjustedAmount > 0f)
            {
                DamageUtils.SpawnFourColorHitIndicator(extension.damageType, hitPos, hitMap, adjustedAmount, effectiveResistance);
                EgoSetResonanceUtility.TriggerPostHitResonanceEffect(dinfo, victim, adjustedAmount, hitMap, hitPos);
            }

            return result;
        }

        private static DamageResult ApplyMentalDamage(DamageInfo dinfo, Pawn pawn)
        {
            DamageResult result = new DamageResult();
            if (pawn != null && !pawn.Dead)
            {
                bool healingPanic = pawn.InMentalState;
                result.totalDamageDealt = DamageUtils.ApplyMentalDamage(pawn, dinfo.Amount, dinfo);
                if (!healingPanic && result.totalDamageDealt > 0f && !pawn.Dead)
                    OnWhiteDamageTaken?.Invoke(pawn, result.totalDamageDealt);
            }
            return result;
        }

        private static float GetPaleDamage(float palePoints, Thing victim)
        {
            if (palePoints <= 0f)
                return 0f;

            if (victim is Pawn pawn && DamageUtils.CanTakeMentalDamage(pawn))
            {
                float incomingFactor = Mathf.Max(0.01f, pawn.GetStatValue(RimWorld.StatDefOf.IncomingDamageFactor));
                return Mathf.Max(1f, DamageUtils.GetPartMaxHealth(pawn.RaceProps.body.corePart, pawn)
                    * palePoints * 0.01f / incomingFactor);
            }
            return palePoints;
        }
    }
}
