using Verse;

namespace LCAnomalyCore.Interface
{
    /// <summary>实体或组件以专属动作接管本次近战时返回 true。出手阶段不结算伤害。</summary>
    public interface ILCMeleeAnimation
    {
        bool TryPlayMeleeAnimation(Thing target);

        // 仅原目标实际受伤时触发一次。额外伤害、范围伤害不能重放动作。
        void NotifyMeleeHit(Pawn target) { }
    }
}
