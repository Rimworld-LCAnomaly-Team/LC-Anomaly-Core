using LCAnomalyCore.Damage;
using LCAnomalyCore.Interface;
using LCAnomalyCore.Misc;
using LCAnomalyCore.ModExtensions;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace LCAnomalyCore.Hediffs
{
    /// <summary>主管四色护盾弹 HediffComp 属性配置。</summary>
    public class HediffCompProperties_BulletShield : HediffCompProperties
    {
        /// <summary>该护盾可吸收的四色伤害类型。</summary>
        public FourColorDamageType damageType = FourColorDamageType.Red;

        /// <summary>最大护盾吸收量。</summary>
        public float maxShield = 50f;

        /// <summary>初始化 <c>HediffCompProperties_BulletShield</c> 实例。</summary>
        public HediffCompProperties_BulletShield()
        {
            compClass = typeof(HediffComp_BulletShield);
        }
    }
}
