using HarmonyLib;
using LCAnomalyCore.Comp;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Patch;

// 悬浮提示、带颜色的短名及检查面板的物种行直接调用 GenLabel。
[HarmonyPatch(typeof(GenLabel), nameof(GenLabel.BestKindLabel),
    new[] { typeof(Pawn), typeof(bool), typeof(bool), typeof(bool), typeof(int) })]
public static class Patch_AbnormalityKindLabel
{
    public static void Postfix(Pawn pawn, ref string __result)
    {
        if (pawn is LC_EntityBasePawn entity && entity.MaskedLabel is string code)
            __result = code;
    }
}
