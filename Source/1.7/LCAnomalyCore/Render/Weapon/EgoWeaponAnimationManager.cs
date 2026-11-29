using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>全局 E.G.O. 武器动画注册与播放调度中心。</summary>
    public static class EgoWeaponAnimationManager
    {
        private static readonly ConcurrentDictionary<string, IEgoWeaponAnimationHandler> handlersByWeaponDefName =
            new ConcurrentDictionary<string, IEgoWeaponAnimationHandler>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<int, EgoWeaponAnimPlayback> activeByPawnId =
            new ConcurrentDictionary<int, EgoWeaponAnimPlayback>();

        /// <summary>注册指定武器 defName 的专属武器动画处理器。</summary>
        public static void RegisterHandler(string weaponDefName, IEgoWeaponAnimationHandler handler)
        {
            if (string.IsNullOrEmpty(weaponDefName) || handler == null)
            {
                return;
            }

            handlersByWeaponDefName[weaponDefName] = handler;
        }

        /// <summary>尝试获取已注册的武器动画处理器。</summary>
        public static bool TryGetHandler(string weaponDefName, out IEgoWeaponAnimationHandler handler)
        {
            if (string.IsNullOrEmpty(weaponDefName))
            {
                handler = null;
                return false;
            }

            return handlersByWeaponDefName.TryGetValue(weaponDefName, out handler);
        }

        /// <summary>开始播放指定 Pawn 的 E.G.O. 武器动作剪辑，并立即刷新第 0 Tick 身体姿势快照。</summary>
        public static void Play(
            Pawn pawn,
            ThingWithComps weapon,
            string clipId,
            int durationTicks,
            float aimAngleDeg,
            int variant = 0,
            Verb requiredWarmupVerb = null)
        {
            if (pawn == null || weapon?.def == null || string.IsNullOrEmpty(clipId))
            {
                return;
            }

            int ticksGame = Find.TickManager?.TicksGame ?? 0;
            bool facingLeft = ResolveFacingLeft(pawn, aimAngleDeg);

            EgoWeaponAnimPlayback playback = new EgoWeaponAnimPlayback
            {
                PawnId = pawn.thingIDNumber,
                WeaponDefName = weapon.def.defName,
                ClipId = clipId,
                StartTick = ticksGame,
                DurationTicks = Mathf.Max(1, durationTicks),
                AimAngleDeg = aimAngleDeg,
                FacingLeft = facingLeft,
                Variant = variant,
                RequiredWarmupVerb = requiredWarmupVerb,
                Cancelled = false
            };

            if (handlersByWeaponDefName.TryGetValue(playback.WeaponDefName, out IEgoWeaponAnimationHandler handler))
            {
                EgoWeaponBodyPose pose = handler.EvaluateBodyPose(playback, 0f);
                playback.CachedBodyOffsetX = pose.Offset.x;
                playback.CachedBodyOffsetZ = pose.Offset.z;
                playback.CachedBodyLeanDeg = pose.LeanAngleDeg;
                playback.CachedHasBodyPose = pose.HasOverride;
            }

            activeByPawnId[pawn.thingIDNumber] = playback;
        }

        /// <summary>在多段连击过程中同步更新目标朝向角度。</summary>
        public static void UpdateAimAngle(Pawn pawn, float newAimAngleDeg)
        {
            if (pawn == null || !activeByPawnId.TryGetValue(pawn.thingIDNumber, out EgoWeaponAnimPlayback playback))
            {
                return;
            }

            playback.AimAngleDeg = newAimAngleDeg;
            playback.FacingLeft = ResolveFacingLeft(pawn, newAimAngleDeg);
        }

        /// <summary>查询 Pawn 当前是否正在播放指定动画（支持前缀或完整匹配；传 null 表示任意动画）。</summary>
        public static bool IsPlaying(Pawn pawn, string clipPrefixOrExact = null)
        {
            if (pawn == null || !TryGetActive(pawn, out EgoWeaponAnimPlayback playback))
            {
                return false;
            }

            if (string.IsNullOrEmpty(clipPrefixOrExact))
            {
                return true;
            }

            return string.Equals(playback.ClipId, clipPrefixOrExact, StringComparison.Ordinal)
                || (playback.ClipId != null && playback.ClipId.StartsWith(clipPrefixOrExact, StringComparison.Ordinal));
        }

        /// <summary>停止指定 Pawn 当前播放的 E.G.O. 武器动画。</summary>
        public static void Stop(Pawn pawn, string onlyIfClipId = null)
        {
            if (pawn == null)
            {
                return;
            }

            if (activeByPawnId.TryGetValue(pawn.thingIDNumber, out EgoWeaponAnimPlayback playback))
            {
                if (!string.IsNullOrEmpty(onlyIfClipId) && !string.Equals(playback.ClipId, onlyIfClipId, StringComparison.Ordinal))
                {
                    return;
                }

                playback.Cancelled = true;
                activeByPawnId.TryRemove(pawn.thingIDNumber, out _);
            }
        }

        /// <summary>获取 Pawn 当前未过期且未取消的活动武器动画。</summary>
        public static bool TryGetActive(Pawn pawn, out EgoWeaponAnimPlayback playback)
        {
            if (pawn == null || !activeByPawnId.TryGetValue(pawn.thingIDNumber, out playback) || playback == null || playback.Cancelled)
            {
                playback = null;
                return false;
            }

            int ticksGame = Find.TickManager?.TicksGame ?? playback.StartTick;
            if (ticksGame >= playback.StartTick + playback.DurationTicks)
            {
                playback = null;
                return false;
            }

            return true;
        }

        /// <summary>
        /// 100% 无锁读取预计算身体变换，供 <see cref="PawnRenderTree.ParallelPreDraw"/> 多线程安全调用。
        /// </summary>
        public static bool TryGetBodyTransform(Pawn pawn, out Vector3 offset, out float leanDeg)
        {
            if (pawn == null || !activeByPawnId.TryGetValue(pawn.thingIDNumber, out EgoWeaponAnimPlayback playback) ||
                playback == null || playback.Cancelled || !playback.CachedHasBodyPose)
            {
                offset = Vector3.zero;
                leanDeg = 0f;
                return false;
            }

            offset = new Vector3(playback.CachedBodyOffsetX, 0f, playback.CachedBodyOffsetZ);
            leanDeg = playback.CachedBodyLeanDeg;
            return true;
        }

        /// <summary>每 Tick 在主线程刷新所有活动动画状态、清理过期或被打断的动画并缓存身体姿势。</summary>
        public static void TickAll()
        {
            if (activeByPawnId.IsEmpty)
            {
                return;
            }

            int ticksGame = Find.TickManager?.TicksGame ?? 0;

            foreach (var kv in activeByPawnId)
            {
                int pawnId = kv.Key;
                EgoWeaponAnimPlayback playback = kv.Value;
                if (playback == null || playback.Cancelled || ticksGame >= playback.StartTick + playback.DurationTicks)
                {
                    activeByPawnId.TryRemove(pawnId, out _);
                    continue;
                }

                Pawn pawn = FindSpawnedPawnById(pawnId);
                if (pawn == null || pawn.Dead || pawn.Destroyed || !pawn.Spawned)
                {
                    playback.Cancelled = true;
                    activeByPawnId.TryRemove(pawnId, out _);
                    continue;
                }

                ThingWithComps primary = pawn.equipment?.Primary;
                if (primary == null || primary.def == null || !string.Equals(primary.def.defName, playback.WeaponDefName, StringComparison.Ordinal))
                {
                    playback.Cancelled = true;
                    activeByPawnId.TryRemove(pawnId, out _);
                    continue;
                }

                if (playback.RequiredWarmupVerb != null)
                {
                    if (!(pawn.stances?.curStance is Stance_Warmup sw) || sw.verb != playback.RequiredWarmupVerb)
                    {
                        playback.Cancelled = true;
                        activeByPawnId.TryRemove(pawnId, out _);
                        continue;
                    }
                }

                if (handlersByWeaponDefName.TryGetValue(playback.WeaponDefName, out IEgoWeaponAnimationHandler handler))
                {
                    float elapsed = Mathf.Max(0f, ticksGame - playback.StartTick);
                    EgoWeaponBodyPose pose = handler.EvaluateBodyPose(playback, elapsed);
                    playback.CachedBodyOffsetX = pose.Offset.x;
                    playback.CachedBodyOffsetZ = pose.Offset.z;
                    playback.CachedBodyLeanDeg = pose.LeanAngleDeg;
                    playback.CachedHasBodyPose = pose.HasOverride;
                }
            }
        }

        /// <summary>在读档或新建游戏时清理残留的活动播放记录（保留已注册的武器处理器）。</summary>
        public static void ClearAll()
        {
            activeByPawnId.Clear();
        }

        private static bool ResolveFacingLeft(Pawn pawn, float aimAngleDeg)
        {
            if (Mathf.Abs(Mathf.Sin(aimAngleDeg * Mathf.Deg2Rad)) < 0.10f)
            {
                return pawn != null && pawn.Rotation == Rot4.West;
            }

            float norm = ((aimAngleDeg % 360f) + 360f) % 360f;
            return norm > 180f && norm < 360f;
        }

        private static Pawn FindSpawnedPawnById(int pawnId)
        {
            if (Find.Maps == null)
            {
                return null;
            }

            for (int m = 0; m < Find.Maps.Count; m++)
            {
                Map map = Find.Maps[m];
                var pawns = map?.mapPawns?.AllPawnsSpawned;
                if (pawns == null)
                {
                    continue;
                }

                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p != null && p.thingIDNumber == pawnId)
                    {
                        return p;
                    }
                }
            }

            return null;
        }
    }
}
