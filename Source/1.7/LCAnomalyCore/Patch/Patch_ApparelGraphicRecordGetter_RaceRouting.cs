using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 在原版服装贴图解析前按穿戴者种族/异种路由专属贴图（优先于普通体型后缀拼接，无需生成独立副物品）。
    /// </summary>
    [HarmonyPatch(typeof(ApparelGraphicRecordGetter), nameof(ApparelGraphicRecordGetter.TryGetGraphicApparel))]
    public static class Patch_ApparelGraphicRecordGetter_RaceRouting
    {
        private static bool Prefix(Apparel apparel, BodyTypeDef bodyType, bool forStatue, ref ApparelGraphicRecord rec, ref bool __result)
        {
            if (RaceCompatibilityUtility.TryResolveGraphicRecord(apparel, bodyType, forStatue, out ApparelGraphicRecord resolved))
            {
                rec = resolved;
                __result = true;
                return false;
            }
            return true;
        }
    }
}
