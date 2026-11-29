using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>表示武器动画在某个时刻施加给持握者身体的位移与倾斜。</summary>
    public readonly struct EgoWeaponBodyPose
    {
        public readonly Vector3 Offset;
        public readonly float LeanAngleDeg;
        public readonly bool HasOverride;

        public static readonly EgoWeaponBodyPose None = new EgoWeaponBodyPose(Vector3.zero, 0f, false);

        public EgoWeaponBodyPose(Vector3 offset, float leanAngleDeg, bool hasOverride = true)
        {
            Offset = offset;
            LeanAngleDeg = leanAngleDeg;
            HasOverride = hasOverride;
        }
    }
}
