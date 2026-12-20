using HarmonyLib;
using LCAnomalyCore.Comp;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch;

// 多选标题由原版直接读取 ThingDef.label，不经过 Pawn.LabelNoCount。
[HarmonyPatch(typeof(InspectPaneUtility), "PluralLabelFor")]
public static class Patch_AbnormalityPluralLabel
{
    public static void Postfix(Thing thing, ref string __result)
    {
        if (thing is LC_EntityBasePawn entity && entity.MaskedLabel is string code)
            __result = code;
        else if (thing?.def is Defs.ThingDef_AbnormalityEgg && thing.TryGetComp<LC_CompEgg>() is { } egg)
            __result = egg.TransformLabel(__result);
    }
}
