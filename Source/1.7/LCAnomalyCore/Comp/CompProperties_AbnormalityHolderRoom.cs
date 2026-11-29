using LCAnomalyCore.Buildings;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>房间收容控制终端专用宿主组件属性。</summary>
    public class CompProperties_AbnormalityHolderRoom : CompProperties_AbnormalityHolder
    {
        /// <summary>房间结构失效或异想体越界后触发突破前的宽限 Tick 数。</summary>
        public int breachGraceTicks = 120;

        /// <summary>初始化 <c>CompProperties_AbnormalityHolderRoom</c> 类的新实例。</summary>
        public CompProperties_AbnormalityHolderRoom()
        {
            compClass = typeof(CompAbnormalityHolderRoom);
        }
    }
}
