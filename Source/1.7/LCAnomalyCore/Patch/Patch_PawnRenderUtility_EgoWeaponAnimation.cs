using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 在绘制手持装备阶段拦截已注册动画处理器的 E.G.O. 武器，
    /// 接管双持/重劈/技能关键帧渲染，同时保留原版穿着服装的额外渲染。
    /// </summary>
    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAndApparelExtras))]
    public static class Patch_PawnRenderUtility_EgoWeaponAnimation
    {
        /// <summary>拦截已注册的 E.G.O. 武器渲染并委托至自定义动画处理器。</summary>
        [HarmonyPriority(Priority.High)]
        [HarmonyBefore("com.SYS.rimworld.mod")]
        [HarmonyAfter("Fortified")]
        public static bool Prefix(Pawn pawn, Vector3 drawPos, Rot4 facing, PawnRenderFlags flags)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned || flags.HasFlag(PawnRenderFlags.Portrait))
            {
                return true;
            }

            ThingWithComps primary = pawn.equipment?.Primary;
            if (primary == null || primary.def == null || !EgoWeaponAnimationManager.TryGetHandler(primary.def.defName, out IEgoWeaponAnimationHandler handler))
            {
                return true;
            }

            EgoWeaponAnimPlayback activeAnim = null;
            if (EgoWeaponAnimationManager.TryGetActive(pawn, out EgoWeaponAnimPlayback candidate) &&
                string.Equals(candidate.WeaponDefName, primary.def.defName, System.StringComparison.Ordinal))
            {
                activeAnim = candidate;
            }

            Stance_Busy stanceBusy = pawn.stances?.curStance as Stance_Busy;
            bool isAiming = !flags.HasFlag(PawnRenderFlags.NeverAimWeapon) && stanceBusy != null && !stanceBusy.neverAimWeapon && stanceBusy.focusTarg.IsValid;
            bool carryOpenly = PawnRenderUtility.CarryWeaponOpenly(pawn);

            if (activeAnim == null)
            {
                Job curJob = pawn.CurJob;
                if (curJob == null || curJob.def == null || curJob.def.neverShowWeapon)
                {
                    return true;
                }

                if (!isAiming && !carryOpenly)
                {
                    return true;
                }
            }

            float aimAngleDeg;
            if (activeAnim != null)
            {
                aimAngleDeg = activeAnim.AimAngleDeg;
            }
            else if (isAiming)
            {
                Vector3 targetVec = stanceBusy.focusTarg.HasThing ? stanceBusy.focusTarg.Thing.DrawPos : stanceBusy.focusTarg.Cell.ToVector3Shifted();
                aimAngleDeg = (targetVec - pawn.DrawPos).MagnitudeHorizontalSquared() > 0.001f
                    ? (targetVec - pawn.DrawPos).AngleFlat()
                    : facing.AsAngle;

                Verb currentEffectiveVerb = pawn.CurrentEffectiveVerb;
                if (currentEffectiveVerb != null && currentEffectiveVerb.AimAngleOverride.HasValue)
                {
                    aimAngleDeg = currentEffectiveVerb.AimAngleOverride.Value;
                }
            }
            else
            {
                aimAngleDeg = facing == Rot4.West ? 270f : (facing == Rot4.East ? 90f : facing.AsAngle);
            }

            bool facingLeft = activeAnim != null
                ? activeAnim.FacingLeft
                : (Mathf.Abs(Mathf.Sin(aimAngleDeg * Mathf.Deg2Rad)) < 0.10f
                    ? facing == Rot4.West
                    : (((aimAngleDeg % 360f) + 360f) % 360f) > 180f);

            int ticksGame = Find.TickManager?.TicksGame ?? 0;
            float elapsedTicks = activeAnim != null ? Mathf.Max(0f, ticksGame - activeAnim.StartTick) : 0f;
            float normalizedProgress = activeAnim != null ? Mathf.Clamp01(elapsedTicks / Mathf.Max(1, activeAnim.DurationTicks)) : 0f;

            EgoWeaponDrawContext ctx = new EgoWeaponDrawContext(
                pawn,
                primary,
                drawPos,
                facing,
                flags,
                aimAngleDeg,
                facingLeft,
                isAiming,
                carryOpenly,
                activeAnim,
                elapsedTicks,
                normalizedProgress);

            if (!handler.TryDrawWeapon(in ctx))
            {
                return true;
            }

            if (pawn.apparel != null)
            {
                var worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                {
                    worn[i]?.DrawWornExtras();
                }
            }

            return false;
        }
    }
}
