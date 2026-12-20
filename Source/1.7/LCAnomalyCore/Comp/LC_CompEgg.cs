using RimWorld;
using System.Collections.Generic;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>
    /// LC异想体蛋基础Comp
    /// </summary>
    public class LC_CompEgg : CompInteractable
    {
        /// <summary>获取 <c>Props</c>。</summary>
        public new LC_CompProperties_InteractableEgg Props => (LC_CompProperties_InteractableEgg)props;

        private Defs.AbnormalityCodexEntryDef codexEntry;
        internal bool ImmediateFirstWork;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref ImmediateFirstWork, "lcImmediateFirstWork", false);
        }
        internal string MaskedCode =>
            Util.AbnormalityUtility.MaskedName(codexEntry ??= Util.AbnormalityUtility.ResolveCodexEntry(parent.def));

        // 使用组件而不更改 thingClass，旧存档里的收容蛋也随基础情报即时更新。
        public override string TransformLabel(string label)
        {
            return MaskedCode is string code ? "LC_MaskedEgg".Translate(code).ToString() : label;
        }

        /// <summary>
        /// 交互时触发
        /// </summary>
        /// <param name="caster"></param>
        protected override void OnInteracted(Pawn caster)
        {
            CompUsable comp = parent.GetComp<CompUsable>();
            comp.TryStartUseJob(caster, comp.GetExtraTarget(caster));
        }

        /// <summary>
        /// 浮动菜单选项
        /// </summary>
        /// <param name="selPawn"></param>
        /// <returns></returns>
        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            yield break;
        }

        /// <inheritdoc />
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }

            if (parent != null)
            {
                yield return Util.Gizmos.Get_EntityCodex(parent);
            }
        }
    }
}
