using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Patch;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>侵蚀（黑）抗性 StatWorker。</summary>
    public class StatWorker_FourColorResistBlack : StatWorker_FourColorResistanceBase
    {
        protected override FourColorDamageType DamageType => FourColorDamageType.Black;
    }
}
