using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 控制脑叶战斗命中与闪避逻辑：
    /// 1. 大型/重型异想体与考验实体压低近战闪避率（BodySize >= 1.2 完全不闪避）；
    /// 2. 带有 guaranteedHit 标记的武器（如魔弹）必中并无视掩体与精度惩罚；
    /// 3. 开启“脑叶必中模式”设置后，所有 E.G.O / 四色武器与异想体/考验攻击均为必中。
    /// </summary>
    internal static class FourColorHitRuleHelper
    {
        public static bool ShouldGuaranteeHit(Thing caster, Verb verb)
        {
            ThingDef weaponDef = verb?.EquipmentSource?.def;
            if (weaponDef != null && FourColorOverrides.TryGetWeaponProfile(weaponDef, out FourColorOverrides.ResolvedWeaponProfile wp))
            {
                if (wp.guaranteedHit)
                {
                    return true;
                }

                if (Setting_LCAnomalyCore_Main.Settings?.If_GuaranteedFourColorHit == true)
                {
                    return true;
                }
            }

            if (Setting_LCAnomalyCore_Main.Settings?.If_GuaranteedFourColorHit == true
                && caster is Pawn casterPawn
                && DamageUtils.TryGetEntityRiskLevel(casterPawn.def, out _))
            {
                return true;
            }

            return false;
        }
    }
}
