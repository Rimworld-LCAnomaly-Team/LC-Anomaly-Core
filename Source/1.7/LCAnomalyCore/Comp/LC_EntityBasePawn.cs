using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>
    /// LC实体Pawn基类
    /// </summary>
    public class LC_EntityBasePawn : Pawn, Interface.ILCBreachCombatant
    {
        public virtual int? BreachGroup => EntityComp?.Escaped == true && !IsContainedInRoom ? thingIDNumber : null;

        private Defs.AbnormalityCodexEntryDef codexEntry;

        // 仅供普通近战复用技能的骨骼动作。独立于技能计时与伤害事件，被其他动作打断后不恢复。
        private AnimationDef meleePose;
        private int meleePoseStart;

        protected bool TryPlayMeleePose(AnimationDef clip)
        {
            if (clip == null || Drawer?.renderer == null) return false;
            Drawer.renderer.SetAnimation(clip);
            meleePose = clip;
            meleePoseStart = Drawer.renderer.renderTree.animationStartTick;
            return true;
        }

        protected bool IsPlayingMeleePose
        {
            get
            {
                if (meleePose == null) return false;
                var tree = Drawer?.renderer?.renderTree;
                return tree?.currentAnimation == meleePose && tree.animationStartTick == meleePoseStart
                    && GenTicks.TicksGame - meleePoseStart < meleePose.durationTicks;
            }
        }

        // 只缓存静态条目。购买基础情报和研究自动解锁都应立即改变现有单位的名称。
        internal string MaskedLabel
        {
            get
            {
                return AbnormalityUtility.MaskedName(codexEntry ??= AbnormalityUtility.ResolveCodexEntry(def));
            }
        }

        public override string LabelNoCount => MaskedLabel ?? base.LabelNoCount;
        public override string LabelShort => MaskedLabel ?? base.LabelShort;
        public override string LabelNoParenthesis => MaskedLabel ?? base.LabelNoParenthesis;
        public override string DescriptionFlavor => MaskedLabel is string code
            ? "LC_MaskedEntityDescription".Translate(code).ToString() : base.DescriptionFlavor;
        public override System.Collections.Generic.IEnumerable<DefHyperlink> DescriptionHyperlinks =>
            MaskedLabel == null ? base.DescriptionHyperlinks : System.Array.Empty<DefHyperlink>();

        /// <summary>
        /// LC的实体Comp
        /// </summary>
        public CompAbnormality EntityComp
        {
            get
            {
                if (entityComp == null)
                    return entityComp = GetComp<CompAbnormality>();
                else
                    return entityComp;
            }
        }

        /// <summary>表示 <c>entityComp</c>。</summary>
        protected CompAbnormality entityComp;

        /// <summary>指示当前实体是否正处于房间收容控制终端的有效收容中。</summary>
        public bool IsContainedInRoom => GetComp<CompAbnormalityHoldingPlatformTarget>()?.CurrentlyContainedInRoom == true;

        /// <summary>指示当前实体是否正处于收容单元有效收容内。</summary>
        public bool IsHeldInContainment => IsContainedInRoom;

        /// <summary>初始化 <c>LC_EntityBasePawn</c> 类的新实例。</summary>
        public LC_EntityBasePawn()
        {
        }

        /// <inheritdoc />
        public override void Notify_Studied(Pawn studier, float amount, KnowledgeCategoryDef category = null)
        {
            LogUtil.Warning("研究了一次");

            if (EntityComp != null)
            {
                EntityComp.Notify_Studied(studier);
                EntityComp.StudyUnlocksComp?.OnStudied(studier, amount, category);
            }
        }

        /// <summary>
        /// 被收容时的Tick
        /// </summary>
        public virtual void TickHolded()
        {
        }
    }
}
