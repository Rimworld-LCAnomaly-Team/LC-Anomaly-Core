using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 在启用 E.G.O 穿戴等级限制开关时，拦截未达到对应等级（HE=II / WAW=III / ALEPH=IV）员工装备高等级 E.G.O 武器与护甲。
    /// </summary>
    [HarmonyPatch(typeof(EquipmentUtility), nameof(EquipmentUtility.CanEquip), new[] { typeof(Thing), typeof(Pawn), typeof(string), typeof(bool) }, new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    public static class Patch_EquipmentUtility_CanEquip_EgoRequirements
    {
        public static void Postfix(Thing thing, Pawn pawn, ref string cantReason, ref bool __result)
        {
            if (!__result)
            {
                return;
            }

            if (!EgoRequirementUtility.CanPawnUseEgo(pawn, thing, out string egoReason))
            {
                cantReason = egoReason;
                __result = false;
            }
        }
    }
}