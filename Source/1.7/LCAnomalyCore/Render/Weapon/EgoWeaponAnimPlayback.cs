using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>单个 Pawn 上正在播放的 E.G.O. 武器动画实例状态。</summary>
    public sealed class EgoWeaponAnimPlayback
    {
        public int PawnId;
        internal Pawn Owner;
        internal ThingWithComps Weapon;
        public string WeaponDefName;
        public string ClipId;
        public int StartTick;
        public int DurationTicks;
        public float AimAngleDeg;
        public bool FacingLeft;
        public int Variant;
        public Verb RequiredWarmupVerb;
        public Stance RequiredStance;
        public volatile bool Cancelled;

        // 供 ParallelPreDraw 工作线程无锁读取的预计算身体姿势快照
        public float CachedBodyOffsetX;
        public float CachedBodyOffsetZ;
        public float CachedBodyLeanDeg;
        public bool CachedHasBodyPose;
    }
}
