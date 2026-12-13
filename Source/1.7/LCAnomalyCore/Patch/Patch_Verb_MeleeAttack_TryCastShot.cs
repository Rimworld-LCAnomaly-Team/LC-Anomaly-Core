using System;
using HarmonyLib;
using LCAnomalyCore.Interface;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>在命中判定之前启动一次近战表现，保留原版命中、闪避与伤害流程。</summary>
    [HarmonyPatch(typeof(Verb_MeleeAttack), "TryCastShot")]
    public static class Patch_Verb_MeleeAttack_TryCastShot
    {
        // 原版在伤害结算之后才通知 DrawTracker，此时目标可能已死亡，攻击者也可能改播处决动作。
        // 只跟踪同步调用期间的出手，嵌套攻击和异常退出时恢复外层状态。
        [ThreadStatic]
        private static (Pawn attacker, Thing target, ILCMeleeAnimation handler) current;

        internal static bool IsAnimatedSwing(Pawn pawn, Thing target) =>
            current.attacker != null && current.attacker == pawn && current.target == target;

        public static void NotifyMeleeHit(Pawn attacker, Pawn victim)
        {
            if (!IsAnimatedSwing(attacker, victim) || current.handler == null) return;
            var handler = current.handler;
            current.handler = null;
            handler.NotifyMeleeHit(victim);
        }

        private static void Prefix(Verb_MeleeAttack __instance,
            out (Pawn, Thing, ILCMeleeAnimation) __state)
        {
            __state = current;
            current = default;
            Pawn casterPawn = __instance?.CasterPawn;
            if (casterPawn == null || !casterPawn.Spawned || casterPawn.Dead
                || casterPawn.stances == null || casterPawn.stances.FullBodyBusy
                || casterPawn.MentalStateDef == MentalStateDefOf.SocialFighting)
            {
                return;
            }

            Thing target = __instance.CurrentTarget.Thing;
            // 天生近战的装备来源在部分模组环境中会返回攻击者自身。
            ThingWithComps source = __instance.EquipmentSource;
            if (target != null && (source == null || source == casterPawn))
            {
                if (casterPawn is ILCMeleeAnimation pose && pose.TryPlayMeleeAnimation(target))
                {
                    current = (casterPawn, target, pose);
                    return;
                }
                foreach (ThingComp comp in casterPawn.AllComps)
                {
                    if (comp is ILCMeleeAnimation animation && animation.TryPlayMeleeAnimation(target))
                    {
                        current = (casterPawn, target, animation);
                        return;
                    }
                }
            }

            ThingWithComps primary = casterPawn.equipment?.Primary;
            if (primary == null || primary.def == null || source != primary)
            {
                return;
            }

            if (EgoWeaponAnimationManager.TryGetHandler(primary.def.defName, out IEgoWeaponAnimationHandler handler))
            {
                handler.OnNormalMeleeAttack(casterPawn, primary, __instance.CurrentTarget.Thing, __instance);
            }
        }

        private static void Finalizer((Pawn, Thing, ILCMeleeAnimation) __state)
        {
            current = __state;
        }
    }
}
