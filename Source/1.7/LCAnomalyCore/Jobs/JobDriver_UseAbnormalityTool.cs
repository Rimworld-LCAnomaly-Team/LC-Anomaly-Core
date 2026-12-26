using System;
using System.Collections.Generic;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Interface;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace LCAnomalyCore.Jobs
{
    /// <summary>执行与工具型异想体交互的工作。</summary>
    public class JobDriver_UseAbnormalityTool : JobDriver
    {
        // 读档时 JobDriver 只重建 toil，已经开始的持续交互不会重跑 initAction。
        /// <summary>已经走到工具旁，尚未进入或使用。允许异想体联动响应工具接触。</summary>
        public static event Action<Pawn, CompAbnormalityTool> OnToolContact;

        private int sessionTicks;
        private int tickAccumulator;
        private bool started;
        private CompAbnormalityTool startedComp;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref sessionTicks, "lcToolJobSessionTicks", -1);
            Scribe_Values.Look(ref tickAccumulator, "lcToolJobAccumulator");
            Scribe_Values.Look(ref started, "lcToolJobStarted");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                var active = ToolComp;
                bool ownsSession = active != null && active.ActiveContinuousUser == pawn && !active.Props.enclosesUserInside;
                if (sessionTicks < 0)
                {
                    // 旧存档仅在工具上保存了上一个区间的时长。
                    started = ownsSession;
                    sessionTicks = ownsSession ? active.CurrentSessionTicks : 0;
                }
                if (started && ownsSession) startedComp = active;
            }
        }

        private CompAbnormalityTool ToolComp =>
            (TargetThingA as IAbnormalityContainmentUnit)?.HeldPawn?.TryGetComp<CompAbnormalityTool>()
            ?? TargetThingA?.TryGetComp<CompAbnormalityTool>();

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        private void NotifyContact()
        {
            if (pawn.Spawned && !pawn.Dead && ToolComp != null && ToolComp.ActiveEquipper != pawn)
                OnToolContact?.Invoke(pawn, ToolComp);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => ToolComp == null || (started && (ToolComp != startedComp || startedComp?.ActiveContinuousUser != pawn))
                || !ToolComp.CanUseTool(pawn).Accepted);

            CompAbnormalityTool comp = ToolComp;
            PathEndMode peMode = comp != null
                ? comp.GetInteractionPathEndMode(TargetThingA)
                : (TargetThingA != null && TargetThingA.def.hasInteractionCell
                    ? PathEndMode.InteractionCell
                    : PathEndMode.Touch);

            yield return Toils_Goto.GotoThing(TargetIndex.A, peMode);

            comp = ToolComp;
            if (comp?.Props?.toolMode == AbnormalityToolMode.Continuous && comp.Props.enclosesUserInside)
            {
                Toil enter = ToilMaker.MakeToil("EnterEnclosedAbnormalityTool");
                enter.initAction = delegate
                {
                    CompAbnormalityTool activeComp = ToolComp;
                    if (activeComp == null || !activeComp.TryAcceptEnclosedUser(pawn))
                    {
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }

                    if (activeComp.Props.soundUsed != null && TargetThingA?.MapHeld != null)
                    {
                        // Entrance snap sound if desired; continuous soundUsing runs inside TickEnclosedContinuous.
                    }
                };
                enter.defaultCompleteMode = ToilCompleteMode.Instant;
                enter.AddPreInitAction(NotifyContact);
                yield return enter;
                yield break;
            }

            if (comp?.Props?.toolMode == AbnormalityToolMode.Continuous)
            {
                Toil channel = ToilMaker.MakeToil("ContinuousUseAbnormalityTool");
                channel.defaultCompleteMode = ToilCompleteMode.Never;
                bool naturalCompletion = false;

                channel.initAction = delegate
                {
                    CompAbnormalityTool activeComp = ToolComp;
                    if (activeComp == null || !activeComp.CanUseTool(pawn).Accepted)
                    {
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }

                    startedComp = activeComp;
                    sessionTicks = 0;
                    tickAccumulator = 0;
                    activeComp.OnContinuousStart(pawn);
                    started = true;
                };

                channel.tickAction = delegate
                {
                    pawn.rotationTracker.FaceTarget(TargetA);
                    CompAbnormalityTool activeComp = ToolComp;
                    if (activeComp == null)
                    {
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }

                    sessionTicks++;
                    tickAccumulator++;
                    int interval = Math.Max(1, activeComp.Props.continuousTickInterval);
                    if (tickAccumulator >= interval)
                    {
                        int delta = tickAccumulator;
                        tickAccumulator = 0;
                        activeComp.OnContinuousTick(pawn, delta, sessionTicks);
                    }

                    bool maxReached = activeComp.Props.maxContinuousDurationTicks > 0
                        && sessionTicks >= activeComp.Props.maxContinuousDurationTicks;
                    if (activeComp.StopRequested || maxReached)
                    {
                        naturalCompletion = true;
                        ReadyForNextToil();
                    }
                    else if (pawn.Dead || pawn.Downed)
                    {
                        ReadyForNextToil();
                    }
                };

                channel.AddEndCondition(delegate
                {
                    CompAbnormalityTool activeComp = ToolComp;
                    if (activeComp == null || pawn.Dead || pawn.Downed)
                    {
                        return JobCondition.Incompletable;
                    }

                    bool maxReached = activeComp.Props.maxContinuousDurationTicks > 0
                        && sessionTicks >= activeComp.Props.maxContinuousDurationTicks;
                    naturalCompletion = activeComp.StopRequested || maxReached;
                    return naturalCompletion ? JobCondition.Succeeded : JobCondition.Ongoing;
                });

                channel.AddFinishAction(delegate
                {
                    CompAbnormalityTool activeComp = startedComp;
                    if (!started || activeComp == null || activeComp.ActiveContinuousUser != pawn) return;
                    started = false;
                    activeComp.OnContinuousEnd(pawn, sessionTicks, naturalCompletion);

                    if (naturalCompletion
                        && activeComp?.Props?.soundUsed != null
                        && TargetThingA?.MapHeld != null)
                    {
                        activeComp.Props.soundUsed.PlayOneShot(new TargetInfo(TargetThingA.PositionHeld, TargetThingA.MapHeld));
                    }
                });

                if (comp.Props.soundUsing != null)
                {
                    channel.PlaySustainerOrSound(comp.Props.soundUsing);
                }

                channel.AddPreInitAction(NotifyContact);
                yield return channel;
                yield break;
            }

            int duration = comp != null ? Math.Max(1, comp.Props.useDurationTicks) : 60;
            Toil wait = Toils_General.WaitWith(
                TargetIndex.A,
                duration,
                useProgressBar: true,
                face: TargetIndex.A,
                pathEndMode: peMode);

            if (comp?.Props?.soundUsing != null)
            {
                wait.PlaySustainerOrSound(comp.Props.soundUsing);
            }

            wait.AddPreInitAction(NotifyContact);
            yield return wait;

            Toil complete = ToilMaker.MakeToil("CompleteUseAbnormalityTool");
            complete.initAction = delegate
            {
                CompAbnormalityTool activeComp = ToolComp;
                if (activeComp == null || !activeComp.CanUseTool(pawn).Accepted)
                {
                    return;
                }

                Thing toolThing = TargetThingA;
                SoundDef finishSound = activeComp.Props.soundUsed;
                if (activeComp.Props.toolMode == AbnormalityToolMode.Equippable)
                {
                    if (activeComp.ActiveEquipper == pawn)
                    {
                        activeComp.OnUnequipped(pawn, activeComp.CurrentEquipTicks, returnedNormally: true);
                    }
                    else
                    {
                        activeComp.OnEquipped(pawn);
                    }
                }
                else
                {
                    activeComp.OnToolUsed(pawn);
                }

                if (finishSound != null && toolThing != null && toolThing.MapHeld != null)
                {
                    finishSound.PlayOneShot(new TargetInfo(toolThing.PositionHeld, toolThing.MapHeld));
                }
            };
            complete.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return complete;
        }
    }
}
