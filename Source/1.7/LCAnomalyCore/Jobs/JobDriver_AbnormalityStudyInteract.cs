using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Interface;
using LCAnomalyCore.Util;
using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Jobs
{
    /// <summary>表示 <c>JobDriver_AbnormalityStudyInteract</c> 类型。</summary>
    public class JobDriver_AbnormalityStudyInteract : JobDriver
    {
        private const TargetIndex ThingToStudyIndex = TargetIndex.A;

        private const TargetIndex AdjacentCellIndex = TargetIndex.B;

        private const TargetIndex RoomPawnIndex = TargetIndex.C;

        private const int BaseDurationTicks = 600;

        private const int PawnTargetStudyDurationFactor = 2;

        /// <summary>表示 <c>ElectroharvesterFactor</c>。</summary>
        public const float ElectroharvesterFactor = 0.5f;

        private int studyInteractions;
        private bool studyStarted;
        private bool respondingToMeltdown;
        private int durationTicks;
        private int intervalTicks;
        private int temporaryTemperance;

        // Only resize the remaining work on a temporary buff transition. Preserve completed boxes and
        // the current fraction of the next box, including when the song starts during an existing job.
        private void UpdateStudySpeed(CompPawnStatus status)
        {
            int bonus = status.GetStudyStatusOffset(EPawnStatus.Temperance);
            if (bonus == temporaryTemperance || intervalTicks <= 0) return;
            float baseline = 1f + status.GetPawnStatusLevel(EPawnStatus.Temperance).Status * .01f
                + (StudyComp?.GetWorkSpeedOffset() ?? 0f);
            float speed = pawn.GetStatValue(Defs.StatDefOf.LC_AbnormalityStudyRate);
            int next = BoxInterval((baseline + bonus * .01f) * speed);
            int progress = durationTicks % intervalTicks;
            int adjusted = (int)((long)progress * next / intervalTicks);
            int remaining = (ticksLeftThisToil + progress + 1) / intervalTicks;
            if (remaining > 0)
                ticksLeftThisToil = System.Math.Max(1, ticksLeftThisToil + (next - intervalTicks) * remaining + progress - adjusted);
            durationTicks = durationTicks / intervalTicks * next + adjusted;
            temporaryTemperance = bonus;
            intervalTicks = next;
        }

        /// <inheritdoc />
        public override bool PlayerInterruptable => playerInterruptable;
        /// <summary>表示 <c>playerInterruptable</c>。</summary>
        protected bool playerInterruptable = true;

        private IAbnormalityContainmentUnit Unit => base.TargetThingA as IAbnormalityContainmentUnit;

        /// <summary>获取 <c>ThingToStudy</c>。</summary>
        public Thing ThingToStudy => Unit?.HeldPawn ?? base.TargetThingA;

        private CompAbnormalityStudiable StudyComp => ThingToStudy?.TryGetComp<CompAbnormalityStudiable>();

        private int BoxInterval(float rate) =>
            System.Math.Max(1, (int)((StudyComp?.Props.ticksPerBox ?? 300) / System.Math.Max(.01f, rate)));

        /// <inheritdoc />
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (Unit != null)
            {
                if (pawn.Reserve(Unit.UnitThing, job, 1, -1, null, errorOnFailed))
                {
                    return ThingToStudy == null || ThingToStudy == Unit.UnitThing || pawn.Reserve(ThingToStudy, job, 1, -1, null, errorOnFailed);
                }
                return false;
            }

            return pawn.Reserve(base.TargetThingA, job, 1, -1, null, errorOnFailed);
        }

        /// <inheritdoc />
        protected override IEnumerable<Toil> MakeNewToils()
        {
            bool targetIsPawn = base.TargetThingA is Pawn;
            // PostLoadInit 重建 toil 时房内 Pawn 尚未 SpawnSetup，是否在房内应在执行时校验。
            bool isRoomContainment = Unit?.IsRoomContainment == true;
            if (isRoomContainment && job.targetC.Thing == null)
            {
                job.SetTarget(RoomPawnIndex, ThingToStudy);
            }

            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => StudyComp?.CurrentlyStudiable(respondingToMeltdown) != true
                || WorkGiver_AbnormalityStudyInteract.RestrictionFor(pawn, ThingToStudy) != null);
            if (isRoomContainment)
            {
                this.FailOn(() => !(ThingToStudy is Pawn rp) || rp != job.targetC.Thing || !rp.Spawned || rp.Dead || rp.Downed || rp.TryGetComp<CompAbnormalityHoldingPlatformTarget>()?.CurrentlyContainedInRoom != true);
            }

            AddFinishAction(delegate
            {
                if (StudyComp != null && (!isRoomContainment || job.targetC.Thing == ThingToStudy))
                {
                    StudyComp.studyInteractions += studyInteractions;
                }
                if (studyStarted && Unit is LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal term)
                {
                    term.Notify_StudySessionEnded();
                }
            });

            int numModified = 0;
            //Log.Warning(base.TargetThingA.def.defName);
            if (ThingToStudy != null)
            {
                CompPeBoxProduce comp = ThingToStudy.TryGetComp<CompPeBoxProduce>();
                if (comp != null)
                {
                    //每点自律提供1%工作速度加成
                    float statusRate = pawn.GetComp<CompPawnStatus>().GetPawnStatusLevel(EPawnStatus.Temperance).Status * 0.01f;
                    float unlockRate = ThingToStudy.TryGetComp<CompAbnormalityStudiable>().GetWorkSpeedOffset();
                    float workSpeed = pawn.GetStatValue(Defs.StatDefOf.LC_AbnormalityStudyRate);
                    if (intervalTicks <= 0)
                        intervalTicks = BoxInterval((1 + statusRate + unlockRate) * workSpeed);
                    numModified = intervalTicks * (comp.Props.amountProdueMax + 1);
                }
            }

            CompPawnStatus compPawnStatus = pawn.GetComp<CompPawnStatus>();

            Toil findAdjacentCell = Toils_General.Do(delegate
            {
                IntVec3 adjacentInteractionCell_NewTemp = SocialInteractionUtility.GetAdjacentInteractionCell(pawn, job.GetTarget(TargetIndex.A).Thing, job.playerForced);
                pawn.Map.pawnDestinationReservationManager.Reserve(pawn, job, adjacentInteractionCell_NewTemp);
                job.targetB = adjacentInteractionCell_NewTemp;
            });
            Toil goToAdjacentCell = Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);
            Toil studyToil;
            if (targetIsPawn)
            {
                studyToil = StudyPawn(TargetIndex.A, numModified);
            }
            else if (isRoomContainment)
            {
                studyToil = StudyPawn(RoomPawnIndex, numModified);
            }
            else
            {
                studyToil = Toils_General.WaitWith(TargetIndex.A, numModified, useProgressBar: true, maintainPosture: false, maintainSleep: false, TargetIndex.A);
                studyToil.AddPreTickIntervalAction(delegate (int delta)
                {
                    ThingToStudy.TryGetComp<CompObelisk>()?.Notify_InteractedTick(pawn, delta);
                });
            }

            studyToil.AddPreInitAction(delegate
            {
                if (!studyStarted && ThingToStudy?.TryGetComp<CompPeBoxProduce>() != null)
                {
                    studyStarted = true;
                    // 开工会解除房间警报。仅本次已获准的作业可继续越过上轮冷却。
                    respondingToMeltdown = Unit is Buildings.Building_AbnormalityContainmentTerminal { IsInMeltdown: true };
                    Unit?.Notify_StudyStart(pawn);
                }
            });

            studyToil.AddPreTickAction(delegate
            {
                //Log.Warning($"正在进行对 [{ThingToStudy.def.label.Translate()}] 的研究工作");
                playerInterruptable = false;
                Unit?.Notify_Studying(pawn);
                if (intervalTicks > 0)
                {
                    if (durationTicks == 0 || pawn.IsHashIntervalTick(60)) UpdateStudySpeed(compPawnStatus);
                    durationTicks++;
                    if (durationTicks % intervalTicks == 0)
                    {
                        //Log.Warning("触发一次成功率判断");
                        Unit?.Notify_StudyInterval(compPawnStatus);
                    }
                }
                //pawn.skills.Learn(SkillDefOf.Intellectual, 0.1f);
            });
            studyToil.AddFinishAction(delegate
            {
                // Delay 到期在 preTick 之前切换，剩余 tick 比临时累加值更可靠。
                if (studyStarted && ticksLeftThisToil > 0)
                {
                    studyStarted = false;
                    Thing original = isRoomContainment ? job.targetC.Thing : ThingToStudy;
                    original?.TryGetComp<CompAbnormality>()?.QueueInterruptedStudy(pawn);
                }
            });

            if (ModsConfig.AnomalyActive && EffecterDefOf.StudyHoraxian != null)
                studyToil.WithEffect(() => EffecterDefOf.StudyHoraxian, isRoomContainment ? ThingToStudy : base.TargetThingA);

            Toil finishInteraction = ToilMaker.MakeToil("Interaction finish");
            finishInteraction.initAction = DoStudyInteraction;
            yield return Toils_Goto.GotoThing(isRoomContainment ? RoomPawnIndex : TargetIndex.A, PathEndMode.Touch);
            int interactions = StudyComp.StudyTimesPeriod - StudyComp.studyInteractions;
            for (int i = 0; i < interactions; i++)
            {
                if (i > 0)
                {
                    if (isRoomContainment)
                    {
                        yield return Toils_Goto.GotoThing(RoomPawnIndex, PathEndMode.Touch);
                    }
                    else if (!targetIsPawn)
                    {
                        yield return findAdjacentCell;
                        yield return goToAdjacentCell;
                    }
                }

                yield return studyToil;
                yield return finishInteraction;
            }

            Toil toil = ToilMaker.MakeToil("Study finish");
            toil.initAction = delegate
            {
                studyInteractions = 0;
                StudyComp.studyInteractions = 0;
                StudyComp.lastStudiedTick = Find.TickManager.TicksGame;
                ThingToStudy.TryGetComp<CompAbnormality>()?.Notify_Studied(pawn);
                if (ModsConfig.AnomalyActive && TaleDefOf.StudiedEntity != null && ThingToStudy is Pawn entityPawn && (!entityPawn.RaceProps.Humanlike || entityPawn.IsMutant))
                {
                    TaleRecorder.RecordTale(TaleDefOf.StudiedEntity, base.pawn, entityPawn);
                }
            };
            yield return toil;
        }

        private Toil StudyPawn(TargetIndex pawnIndex, int duration)
        {
            Toil study = ToilMaker.MakeToil("Study pawn");
            study.initAction = delegate
            {
                Pawn actor = study.actor;
                actor.pather.StopDead();
                if (actor.CurJob.GetTarget(pawnIndex).Thing is Pawn recipient)
                {
                    if (recipient.Spawned && !recipient.Dead && !recipient.Downed)
                    {
                        Job waitJob = JobMaker.MakeJob(RimWorld.JobDefOf.Wait, study.actor);
                        waitJob.expiryInterval = 90;
                        recipient.jobs?.StartJob(waitJob, JobCondition.InterruptForced, null, resumeCurJobAfterwards: false);
                    }
                    if (ModsConfig.AnomalyActive && InteractionDefOf.PrisonerStudyAnomaly != null)
                        actor.interactions.TryInteractWith(recipient, InteractionDefOf.PrisonerStudyAnomaly);
                }
            };
            study.tickAction = delegate
            {
                study.actor.rotationTracker.FaceTarget(study.actor.CurJob.GetTarget(pawnIndex));
                if (study.actor.CurJob.GetTarget(pawnIndex).Thing is Pawn recipient && recipient.Spawned)
                {
                    recipient.pather?.StopDead();
                    recipient.rotationTracker?.FaceCell(study.actor.Position);
                    if (recipient.CurJobDef == RimWorld.JobDefOf.Wait && recipient.CurJob != null && Find.TickManager != null)
                    {
                        recipient.CurJob.startTick = Find.TickManager.TicksGame;
                    }
                }
            };
            study.AddFinishAction(delegate
            {
                if (study.actor?.CurJob?.GetTarget(pawnIndex).Thing is Pawn recipient
                    && recipient.Spawned
                    && !recipient.Dead
                    && !recipient.Downed
                    && recipient.CurJobDef == RimWorld.JobDefOf.Wait)
                {
                    recipient.jobs?.EndCurrentJob(JobCondition.Succeeded, startNewJob: true);
                }
            });
            study.handlingFacing = true;
            study.defaultCompleteMode = ToilCompleteMode.Delay;
            study.defaultDuration = duration;
            study.WithProgressBarToilDelay(pawnIndex);
            return study;
        }

        private void DoStudyInteraction()
        {
            StudyComp.Study(base.pawn, 0.87f);
            studyInteractions++;
            if (ThingToStudy is Pawn pawn)
            {
                pawn.mindState.lastAssignedInteractTime = Find.TickManager.TicksGame;
                pawn.mindState.interactionsToday++;
            }
        }

        /// <inheritdoc />
        public override bool? IsSameJobAs(Job j)
        {
            return j.targetA == base.TargetThingA;
        }

        /// <inheritdoc />
        protected override string ReportStringProcessed(string str)
        {
            return JobUtility.GetResolvedJobReport(str, ThingToStudy);
        }

        /// <inheritdoc />
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref studyInteractions, "studyInteractions", 0);
            Scribe_Values.Look(ref studyStarted, "lcStudyStarted");
            Scribe_Values.Look(ref respondingToMeltdown, "lcRespondingToMeltdown");
            Scribe_Values.Look(ref durationTicks, "lcStudyElapsed");
            Scribe_Values.Look(ref intervalTicks, "lcStudyInterval");
            Scribe_Values.Look(ref temporaryTemperance, "lcStudyTemperance");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && CurToilIndex == 1 && intervalTicks > 0)
            {
                if (!studyStarted)
                {
                    // 旧存档仍有原版保存的剩余时长。
                    int maxBoxes = ThingToStudy?.TryGetComp<CompPeBoxProduce>()?.Props.amountProdueMax ?? 0;
                    durationTicks = System.Math.Max(0, intervalTicks * (maxBoxes + 1) - ticksLeftThisToil);
                    studyStarted = true;
                }
                playerInterruptable = false;
            }
        }
    }
}
