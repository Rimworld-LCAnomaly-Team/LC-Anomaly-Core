using System;
using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Defs;
using Verse;

namespace LCAnomalyCore.Patch;

// 原版物品详情、链接和无括号标签直接读 Def，绕过 ThingComp.TransformLabel。
[HarmonyPatch]
public static class Patch_AbnormalityEggIdentity
{
    private static string MaskedCode(Thing thing) =>
        thing.def is ThingDef_AbnormalityEgg ? thing.TryGetComp<LC_CompEgg>()?.MaskedCode : null;

    [HarmonyPostfix, HarmonyPatch(typeof(Thing), nameof(Thing.LabelNoParenthesis), MethodType.Getter)]
    private static void Label(Thing __instance, ref string __result)
    {
        if (MaskedCode(__instance) is string code)
            __result = "LC_MaskedEgg".Translate(code);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.DescriptionFlavor), MethodType.Getter)]
    private static void Flavor(Thing __instance, ref string __result) => Detail(__instance, ref __result);

    [HarmonyPostfix, HarmonyPatch(typeof(Thing), nameof(Thing.DescriptionDetailed), MethodType.Getter)]
    private static void Detail(Thing __instance, ref string __result)
    {
        if (MaskedCode(__instance) is string code)
            __result = "LC_MaskedEggDescription".Translate(code);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Thing), nameof(Thing.DescriptionHyperlinks), MethodType.Getter)]
    private static void Links(Thing __instance, ref IEnumerable<DefHyperlink> __result)
    {
        if (MaskedCode(__instance) != null)
            __result = Array.Empty<DefHyperlink>();
    }
}
