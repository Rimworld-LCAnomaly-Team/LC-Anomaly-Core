using RimWorld;

namespace LCAnomalyCore.Comp
{
    /// <summary>
    /// LC可交互蛋交互性基础CompProperties
    /// </summary>
    public class LC_CompProperties_InteractableEgg : CompProperties_Interactable
    {
        /// <summary>
        /// 从蛋收容后是否重置工作冷却
        /// </summary>
        public bool resetStudyCooldown;

        /// <summary>
        /// Comp
        /// </summary>
        public LC_CompProperties_InteractableEgg()
        {
            compClass = typeof(LC_CompEgg);
        }
    }
}