using LCAnomalyCore.Comp;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Interface;
using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Jobs
{
    /// <summary>
    /// 改自原版同名工作，是携带实体到平台的工作
    /// </summary>
    public class JobDriver_CarryToAbnormalityHolder : JobDriver
    {
        private const TargetIndex DestHolderIndex = TargetIndex.A;

        private const TargetIndex TakeeIndex = TargetIndex.B;

        private const int EnterDelayTicks = 300;
        private Thing Takee => job.GetTarget(TargetIndex.B).Thing;

        private CompAbnormalityHolder DestHolder => job.GetTarget(TargetIndex.A).Thing.TryGetComp<CompAbnormalityHolder>();

        /// <inheritdoc />
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (Takee != null && DestHolder != null && pawn.Reserve(Takee, job, 1, -1, null, errorOnFailed))
            {
                return pawn.Reserve(DestHolder.parent, job, 1, -1, null, errorOnFailed);
            }

            return false;
        }

        /// <inheritdoc />
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.B);
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => DestHolder == null || !DestHolder.CanAcceptAbnormality(Takee, out _));
            bool isLCEntity = Takee.TryGetComp<CompAbnormality>() != null || Takee.def is ThingDef_AbnormalityEgg;
            bool isLCHolder = DestHolder?.parent is IAbnormalityContainmentUnit;

            this.FailOn(() => !isLCEntity && Takee is Pawn pawn2 && ModsConfig.AnomalyActive && !(pawn2.GetComp<CompActivity>()?.IsDormant ?? true));

            if (isLCEntity)
            {
                //LC实体情况，收容单元必须匹配
                this.FailOn(() => !(isLCEntity && isLCHolder));
            }
            else
            {
                //非LC实体情况，收容单元必须匹配
                this.FailOn(() => !(!isLCEntity && !isLCHolder));
            }

            this.FailOn(() => Takee.TryGetComp<CompAbnormalityHoldingPlatformTarget>()?.EntityHolder != DestHolder);
            if (pawn.carryTracker.CarriedThing != Takee)
            {
                yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.OnCell);
            }

            yield return Toils_Haul.StartCarryThing(TargetIndex.B);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            foreach (Toil item in ChainTakeeToPlatformToils(pawn, Takee, DestHolder, TargetIndex.A))
            {
                yield return item;
            }

            yield return Toils_General.Do(delegate
            {
                if (ModsConfig.AnomalyActive && TaleDefOf.Captured != null && Takee is Pawn pawn && (!pawn.RaceProps.Humanlike || pawn.IsMutant))
                {
                    TaleRecorder.RecordTale(TaleDefOf.Captured, base.pawn, pawn);
                }
            });
        }

        /// <summary>执行 <c>ChainTakeeToPlatformToils</c> 定义的操作。</summary>
        public static IEnumerable<Toil> ChainTakeeToPlatformToils(Pawn taker, Thing takee, CompAbnormalityHolder platform, TargetIndex platformIndex)
        {
            yield return Toils_Goto.GotoThing(platformIndex, PathEndMode.ClosestTouch);
            Toil toil = Toils_General.WaitWith(platformIndex, 300, useProgressBar: true);
            if (ModsConfig.AnomalyActive && RimWorld.SoundDefOf.ChainToPlatform != null)
                toil.PlaySustainerOrSound(RimWorld.SoundDefOf.ChainToPlatform);
            yield return toil;
            yield return Toils_General.Do(delegate
            {
                Thing thing = takee;
                CompAbnormalityHoldingPlatformTarget compHoldingPlatformTarget = thing.TryGetComp<CompAbnormalityHoldingPlatformTarget>();
                string letterLabel = compHoldingPlatformTarget?.Props.capturedLetterLabel;
                string letterText = compHoldingPlatformTarget?.Props.capturedLetterText;

                bool captured = platform.ContainmentUnit != null && platform.ContainmentUnit.TryCaptureThing(thing);

                if (captured && letterLabel != null)
                {
                    if (Util.AbnormalityUtility.MaskedName(Util.AbnormalityUtility.ResolveCodexEntry(thing.def)) is string code)
                    {
                        Find.LetterStack.ReceiveLetter("LC_MaskedCaptureTitle".Translate(code),
                            "LC_MaskedCaptureText".Translate(taker.LabelShortCap, code), LetterDefOf.NeutralEvent, platform.parent);
                        return;
                    }
                    Find.LetterStack.ReceiveLetter(letterLabel, letterText.Formatted(taker.Named("PAWN")), LetterDefOf.NeutralEvent, platform.parent);
                }
            });
        }
    }
}
