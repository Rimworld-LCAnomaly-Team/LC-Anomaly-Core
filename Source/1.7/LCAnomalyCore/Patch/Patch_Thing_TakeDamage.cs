using System;
using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Interface;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Util;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>表示 <c>Patch_Thing_TakeDamage</c> 类型。</summary>
    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    public static class Patch_Thing_TakeDamage
    {
        /// <summary>当任意 Pawn 对目标造成有效伤害后触发（仅在存在订阅者且伤害大于 0 时派发）。</summary>
        public delegate void IncomingDamage(Pawn pawn, ref DamageInfo damage);
        public static event IncomingDamage OnIncomingDamage;

        public static event Action<Pawn, Thing, DamageInfo, float> OnPawnDealtDamage;

        /// <summary>执行 <c>Prefix</c> 定义的操作。</summary>
        public static bool Prefix(Thing __instance, ref DamageInfo dinfo, ref Verse.DamageWorker.DamageResult __result)
        {
            // 收容后仍在飞行的弹丸、溅射和直接伤害同样不能伤到收容对象。
            if (Patch_RoomContainment.IsContainedInRoom(__instance))
            {
                __result = new Verse.DamageWorker.DamageResult();
                return false;
            }

            DamageUtils.ConvertWeaponDamage(ref dinfo);
            if (__instance is Pawn pawn) OnIncomingDamage?.Invoke(pawn, ref dinfo);

            // 非四色伤害由这里统一附加古老的信念赐福倍率，避免与 DamageUtils.GetAdjustedDamage 重复叠加
            if (dinfo.Def?.GetModExtension<FourColorDamageExtension>() == null)
            {
                float blessingMult = DamageUtils.GetWeaponBlessingMultiplier(dinfo);
                if (blessingMult > 1.0001f)
                {
                    dinfo.SetAmount(dinfo.Amount * blessingMult);
                }
            }
            return true;
        }

        /// <summary>执行 <c>Postfix</c> 定义的全局伤害监听回调。</summary>
        public static void Postfix(Thing __instance, DamageInfo dinfo, Verse.DamageWorker.DamageResult __result)
        {
            if (OnPawnDealtDamage != null && __result.totalDamageDealt > 0f && dinfo.Instigator is Pawn attacker)
            {
                OnPawnDealtDamage.Invoke(attacker, __instance, dinfo, __result.totalDamageDealt);
            }
        }
    }
}
