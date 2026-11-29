using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>规范化（面向右侧 +X、上方 +Z、顺时针为正角度）的身体关键帧。</summary>
    public readonly struct BodyKeyframe
    {
        public readonly float T;
        public readonly float OffsetX;
        public readonly float OffsetZ;
        public readonly float LeanDeg;

        public BodyKeyframe(float t, float offsetX, float offsetZ, float leanDeg)
        {
            T = t;
            OffsetX = offsetX;
            OffsetZ = offsetZ;
            LeanDeg = leanDeg;
        }
    }
}
