using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>传递给各 E.G.O. 武器绘制处理器的帧绘制上下文。</summary>
    public readonly struct EgoWeaponDrawContext
    {
        public readonly Pawn Pawn;
        public readonly ThingWithComps Weapon;
        public readonly Vector3 BaseDrawPos;
        public readonly Rot4 Facing;
        public readonly PawnRenderFlags Flags;
        public readonly float AimAngleDeg;
        public readonly bool FacingLeft;
        public readonly bool IsAiming;
        public readonly bool CarryOpenly;
        public readonly EgoWeaponAnimPlayback ActiveAnim;
        public readonly float ElapsedTicks;
        public readonly float NormalizedProgress;

        public EgoWeaponDrawContext(
            Pawn pawn,
            ThingWithComps weapon,
            Vector3 baseDrawPos,
            Rot4 facing,
            PawnRenderFlags flags,
            float aimAngleDeg,
            bool facingLeft,
            bool isAiming,
            bool carryOpenly,
            EgoWeaponAnimPlayback activeAnim,
            float elapsedTicks,
            float normalizedProgress)
        {
            Pawn = pawn;
            Weapon = weapon;
            BaseDrawPos = baseDrawPos;
            Facing = facing;
            Flags = flags;
            AimAngleDeg = aimAngleDeg;
            FacingLeft = facingLeft;
            IsAiming = isAiming;
            CarryOpenly = carryOpenly;
            ActiveAnim = activeAnim;
            ElapsedTicks = elapsedTicks;
            NormalizedProgress = normalizedProgress;
        }
    }
}
