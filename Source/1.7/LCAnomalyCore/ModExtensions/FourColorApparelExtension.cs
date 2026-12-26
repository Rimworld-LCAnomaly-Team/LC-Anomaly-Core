using System.Collections.Generic;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.ModExtensions
{
    /// <summary>表示 <c>FourColorApparelExtension</c> 类型。</summary>
    public class FourColorApparelExtension : DefModExtension
    {
        /// <summary>表示 <c>riskLevel</c>。</summary>
        public LCRiskLevel riskLevel = LCRiskLevel.ZAYIN;
        /// <summary>开启装备要求时逐项检查四项美德是否均达到 V 级。</summary>
        public bool requireAllVirtues;
        public virtual float WornResistance(Pawn wearer, FourColorDamageType type, float configured) => configured;
        /// <summary>表示 <c>redResistance</c>。</summary>
        public float redResistance = 1f;
        /// <summary>表示 <c>whiteResistance</c>。</summary>
        public float whiteResistance = 1f;
        /// <summary>表示 <c>blackResistance</c>。</summary>
        public float blackResistance = 1f;
        /// <summary>表示 <c>paleResistance</c>。</summary>
        public float paleResistance = 1f;

        /// <summary>执行 <c>ResistanceFor</c> 定义的操作。</summary>
        public float ResistanceFor(FourColorDamageType damageType)
        {
            switch (damageType)
            {
                case FourColorDamageType.Red: return redResistance;
                case FourColorDamageType.White: return whiteResistance;
                case FourColorDamageType.Black: return blackResistance;
                case FourColorDamageType.Pale: return paleResistance;
                default: return 1f;
            }
        }
    }
}
