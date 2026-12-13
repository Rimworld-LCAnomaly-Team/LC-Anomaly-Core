using Verse;

namespace LCAnomalyCore.Interface
{
    /// <summary>供未经过射击 Verb 的异想体提供普攻预览。返回 0 表示会使用近战。</summary>
    public interface ILCDirectRangedAttack
    {
        float RangedAttackRange(Thing target);
    }
}
