using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>
    /// LC实体Pawn基类
    /// </summary>
    public class LC_EntityBasePawn : Pawn
    {
        private Defs.AbnormalityCodexEntryDef codexEntry;

        // 只缓存静态条目。购买基础情报和研究自动解锁都应立即改变现有单位的名称。
        internal string MaskedLabel
        {
            get
            {
                var lc = GameComponent.GameComponent_LC.Instance;
                if (lc == null || def == null) return null;
                var entry = codexEntry ??= AbnormalityUtility.ResolveCodexEntry(def);
                if (entry == null || lc.HasCodexIntel(entry, Defs.CodexIntelSection.BasicInfo)) return null;
                string code = entry.ResolvedContainmentCode;
                return code.NullOrEmpty() || code == entry.defName ? "???" : code;
            }
        }

        public override string LabelNoCount => MaskedLabel ?? base.LabelNoCount;
        public override string LabelShort => MaskedLabel ?? base.LabelShort;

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
