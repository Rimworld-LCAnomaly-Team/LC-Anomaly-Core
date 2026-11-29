using HarmonyLib;
using LCAnomalyCore.GameComponent;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 在各 Window 自身绘制尾部补绘相交的警报角标区域，使警报图层同样位于独立窗口（如对话窗/面板）之上且不拦截输入。
    /// </summary>
    [HarmonyPatch(typeof(Window), "InnerWindowOnGUI")]
    [HarmonyPriority(Priority.Last)]
    public static class Patch_Window_InnerWindowOnGUI_WarningOverlay
    {
        public static void Postfix(Window __instance)
        {
            if (__instance != null
                && Current.ProgramState == ProgramState.Playing
                && Current.Game != null
                && Event.current != null
                && Event.current.type == EventType.Repaint)
            {
                GameComponent_LC.Instance?.WarningOverlay?.DrawInWindow(__instance.windowRect);
            }
        }
    }
}
