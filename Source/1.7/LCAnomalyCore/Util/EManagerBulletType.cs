using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Hediffs;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace LCAnomalyCore.Util
{
    /// <summary>主管战术子弹类型。</summary>
    public enum EManagerBulletType
    {
        HpHeal,
        SpHeal,
        RedShield,
        WhiteShield,
        BlackShield,
        PaleShield,
        Slow,
        Execution
    }
}
