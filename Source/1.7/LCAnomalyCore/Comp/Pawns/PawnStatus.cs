using LCAnomalyCore.Buildings;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Singleton;
using LCAnomalyCore.Util;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Comp.Pawns
{
    /// <summary>表示 <c>PawnStatus</c> 类型。</summary>
    public struct PawnStatus : IExposable
    {
        private static readonly int maxLevel = 100;

        /// <summary>表示 <c>Status</c>。</summary>
        public int Status
        {
            get => status;
            set
            {
                if (value >= 0 && value <= maxLevel)
                    status = value;
            }
        }

        private int status;

        /// <summary>表示 <c>Exp</c>。</summary>
        public float Exp
        {
            get => exp;
            set
            {
                if (value >= 1f)
                {
                    if (Status < maxLevel)
                    {
                        exp = 0;
                        Status++;
                    }
                }
                else if (value >= 0)
                    exp = value;
            }
        }

        private float exp;

        /// <summary>初始化 <c>PawnStatus</c> 类的新实例。</summary>
        public PawnStatus(int status, int exp = 0)
        {
            Status = status;
            Exp = exp;
        }

        /// <summary>执行 <c>ExposeData</c> 定义的操作。</summary>
        public void ExposeData()
        {
            Scribe_Values.Look(ref status, "status", 1);
            Scribe_Values.Look(ref exp, "exp", 0);
        }
    }
}
