using System;
using System.Collections.Generic;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Hediffs
{
    /// <summary>
    /// Severity is the lost fraction of the pawn's maximum SP (0..1).
    /// Also tracks Lobotomy Corporation's four-virtue differentiated panic behaviors while the pawn is panicked.
    /// </summary>
    public class Hediff_LCMentalDamage : Hediff
    {
        private const int RecoveryDelayTicks = 600;
        private const float RecoveryPerDay = 2f;
        private const int PanicEffectIntervalTicks = 240;

        private int lastDamageTick;
        private int panicVirtueInt = -1;
        private bool panicActive;

        /// <summary>当前恐慌对应的最高美德类型（仅 <see cref="IsPanicActive"/> 为 true 时有效）。</summary>
        public EPawnStatus PanicVirtue => panicVirtueInt >= 0 ? (EPawnStatus)panicVirtueInt : EPawnStatus.Fortitude;

        /// <summary>当前是否处于脑叶四维分化恐慌行为激活状态。</summary>
        public bool IsPanicActive => panicActive;

        /// <inheritdoc />
        public override string LabelInBrackets => Mathf.Clamp01(1f - Severity).ToStringPercent();

        /// <inheritdoc />
        public override bool ShouldRemove => Severity <= 0.0001f && !panicActive;

        /// <summary>记录受到精神伤害的时刻，用于计算自然脱战恢复延迟。</summary>
        public void NotifyMentalDamageTaken()
        {
            lastDamageTick = Find.TickManager?.TicksGame ?? 0;
        }

        /// <summary>登记因 SP 归零触发的四维分化恐慌状态。</summary>
        public void NotifyPanicStarted(EPawnStatus highestVirtue)
        {
            panicVirtueInt = (int)highestVirtue;
            panicActive = true;
        }

        /// <summary>清除四维恐慌跟踪状态。</summary>
        public void ClearPanicState()
        {
            panicActive = false;
            panicVirtueInt = -1;
        }

        /// <inheritdoc />
        public override void Tick()
        {
            base.Tick();
            if (pawn == null)
            {
                return;
            }

            if (!pawn.InMentalState)
            {
                if (panicActive)
                {
                    ClearPanicState();
                }

                if (pawn.IsHashIntervalTick(60)
                    && Find.TickManager.TicksGame - lastDamageTick >= RecoveryDelayTicks)
                {
                    Severity -= RecoveryPerDay * 60f / 60000f;
                }
                return;
            }

            if (panicActive && pawn.Spawned && !pawn.Dead && pawn.Map != null && pawn.IsHashIntervalTick(PanicEffectIntervalTicks))
            {
                TickDifferentiatedPanicEffect();
            }
        }

        private void TickDifferentiatedPanicEffect()
        {
            Map map = pawn.Map;
            switch (PanicVirtue)
            {
                case EPawnStatus.Fortitude:
                    MoteMaker.ThrowText(pawn.DrawPos, map, "LC_PanicPulse_Fortitude".Translate(), new Color(0.95f, 0.28f, 0.28f));
                    FleckMaker.ThrowMicroSparks(pawn.DrawPos, map);
                    break;

                case EPawnStatus.Prudence:
                    float dmgAmount = (pawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f) > 0.25f ? 2.5f : 1.5f;
                    pawn.TakeDamage(new DamageInfo(RimWorld.DamageDefOf.Cut, dmgAmount, 0f, instigator: pawn));
                    FleckMaker.ThrowMetaIcon(pawn.Position, map, FleckDefOf.IncapIcon, 0.35f);
                    MoteMaker.ThrowText(pawn.DrawPos, map, "LC_PanicPulse_Prudence".Translate(), new Color(0.92f, 0.94f, 0.98f));
                    break;

                case EPawnStatus.Temperance:
                    FleckMaker.Static(pawn.DrawPos, map, FleckDefOf.PsycastAreaEffect, 2.2f);
                    MoteMaker.ThrowText(pawn.DrawPos, map, "LC_PanicPulse_Temperance".Translate(), new Color(0.78f, 0.48f, 0.98f));
                    IReadOnlyList<Pawn> allPawns = map.mapPawns?.AllPawnsSpawned;
                    if (allPawns != null)
                    {
                        DamageInfo pulseInfo = new DamageInfo(
                            Defs.DamageDefOf.LC_WhiteDamage ?? RimWorld.DamageDefOf.Psychic,
                            4f,
                            0f,
                            instigator: pawn);
                        for (int i = 0; i < allPawns.Count; i++)
                        {
                            Pawn other = allPawns[i];
                            if (other == null || other == pawn || other.Dead || other.InMentalState)
                            {
                                continue;
                            }
                            if (other.Position.InHorDistOf(pawn.Position, 4.5f) && DamageUtils.CanTakeMentalDamage(other))
                            {
                                DamageUtils.ApplyMentalDamage(other, 4f, pulseInfo);
                            }
                        }
                    }
                    break;

                case EPawnStatus.Justice:
                    TrySabotageNearestContainment(map);
                    break;
            }
        }

        private void TrySabotageNearestContainment(Map map)
        {
            IEnumerable<Building_AbnormalityContainmentTerminal> terminals = map.listerBuildings?.AllBuildingsColonistOfClass<Building_AbnormalityContainmentTerminal>();
            if (terminals == null)
            {
                return;
            }

            Building_AbnormalityContainmentTerminal nearest = null;
            int bestDistSq = 40 * 40;
            foreach (Building_AbnormalityContainmentTerminal t in terminals)
            {
                if (t == null || !t.Spawned || t.Destroyed || !t.Occupied)
                {
                    continue;
                }
                if (t.HeldAbnormality == null || !t.HeldAbnormality.QliphothEnabled || t.HeldAbnormality.QliphothCountCurrent <= 0)
                {
                    continue;
                }

                int dSq = pawn.Position.DistanceToSquared(t.Position);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = t;
                }
            }

            if (nearest == null)
            {
                return;
            }

            if (pawn.Position.InHorDistOf(nearest.Position, 2.5f))
            {
                // 计数归零可同步触发突破并解绑终端，先取得目标名称。
                var held = nearest.HeldAbnormality;
                if (held == null) return;
                string targetLabel = held.parent?.LabelCap ?? nearest.LabelCap;
                held.QliphothCountCurrent = Mathf.Max(0, held.QliphothCountCurrent - 1);
                FleckMaker.ThrowMicroSparks(nearest.DrawPos, map);
                MoteMaker.ThrowText(pawn.DrawPos, map, "LC_PanicPulse_Justice".Translate(), new Color(0.42f, 0.88f, 0.98f));
                Messages.Message("LC_PanicSabotageMsg".Translate(pawn.LabelShortCap, targetLabel), nearest, MessageTypeDefOf.NegativeEvent, historical: false);
            }
            else if (pawn.CurJobDef != RimWorld.JobDefOf.Goto && pawn.CanReach(nearest, PathEndMode.Touch, Danger.Deadly))
            {
                IntVec3 dest = nearest.InteractionCell.IsValid && nearest.InteractionCell.InBounds(map) ? nearest.InteractionCell : nearest.Position;
                pawn.jobs?.StartJob(JobMaker.MakeJob(RimWorld.JobDefOf.Goto, dest), JobCondition.InterruptForced, resumeCurJobAfterwards: false);
            }
        }

        /// <inheritdoc />
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastDamageTick, "lastMentalDamageTick");
            Scribe_Values.Look(ref panicVirtueInt, "lcPanicVirtue", -1);
            Scribe_Values.Look(ref panicActive, "lcPanicActive", false);
        }
    }
}
