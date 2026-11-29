using LCAnomalyCore.Comp.Pawns;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>工具型异想体使用模式。</summary>
    public enum AbnormalityToolMode
    {
        /// <summary>单次交互触发型（如异界肖像、行为矫正仪）。</summary>
        SingleUse,

        /// <summary>持续驻留使用型（如血肉偶像、我们可以改变一切）。</summary>
        Continuous,

        /// <summary>可佩戴/携带饰品工具型。</summary>
        Equippable
    }
}
