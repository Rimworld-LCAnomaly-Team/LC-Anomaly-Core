using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>规范化（面向右侧 +X、上方 +Z、顺时针为正角度）的武器关键帧。</summary>
    public readonly struct WeaponKeyframe
    {
        public readonly float T;
        public readonly float PosX;
        public readonly float PosZ;
        public readonly float AngleDeg;
        public readonly float Scale;

        public WeaponKeyframe(float t, float posX, float posZ, float angleDeg, float scale = 1f)
        {
            T = t;
            PosX = posX;
            PosZ = posZ;
            AngleDeg = angleDeg;
            Scale = scale;
        }
    }
}
