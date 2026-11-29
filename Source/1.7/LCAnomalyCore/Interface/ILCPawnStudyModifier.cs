using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using Verse;

namespace LCAnomalyCore.Interface
{
    /// <summary>
    /// 附加在 HediffComp 上的异想体研究工作修正接口，用于在不修改持久化四维属性的前提下叠加研究成功率加成。
    /// </summary>
    public interface ILCPawnStudyModifier
    {
        /// <summary>返回该状态对指定工作类型异想体研究的成功率加成（例如 +0.10f 表示 +10%）。</summary>
        float GetStudySuccessRateBonus(Pawn studier, CompAbnormality abnormality, EAnomalyWorkType workType);
    }
}
