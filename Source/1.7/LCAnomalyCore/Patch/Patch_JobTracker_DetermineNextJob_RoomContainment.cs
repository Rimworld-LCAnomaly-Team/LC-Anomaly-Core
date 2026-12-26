using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using RimWorld;
using Verse;
using Verse.AI;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(Pawn_JobTracker), "DetermineNextJob")]
    public static class Patch_JobTracker_DetermineNextJob_RoomContainment
    {
        private static readonly List<IntVec3> tmpRoomCells = new List<IntVec3>();

        public static bool Prefix(Pawn ___pawn, ref ThinkResult __result, out ThinkTreeDef thinkTree)
        {
            thinkTree = null;

            if (!Patch_RoomContainment.IsContainedInRoom(___pawn) || ___pawn.Downed)
            {
                return true;
            }

            Building_AbnormalityContainmentTerminal terminal = ___pawn.TryGetComp<CompAbnormalityHoldingPlatformTarget>()?.BoundTerminal;
            if (terminal == null || !terminal.Spawned || terminal.Map != ___pawn.Map)
            {
                return true;
            }

            bool canWander = ___pawn.TryGetComp<CompAbnormality>()?.Props.canWanderInContainmentRoom == true
                && ___pawn.TryGetComp<CompAbnormalityTool>() == null
                && ___pawn.GetStatValue(StatDefOf.MoveSpeed) > 0.01f;

            Job job = null;
            if (terminal.IsStudySessionActive || ___pawn.TryGetComp<CompAbnormality>()?.OnContainmentExcursion == true)
            {
                job = JobMaker.MakeJob(RimWorld.JobDefOf.Wait, 60);
            }
            else if (canWander)
            {
                Room room = terminal.GetRoom();
                if (room != null && !room.TouchesMapEdge && !Rand.Chance(0.45f))
                {
                    tmpRoomCells.Clear();
                    foreach (IntVec3 c in room.Cells)
                    {
                        if (c != terminal.Position && c.InBounds(___pawn.Map) && c.Standable(___pawn.Map) && c.GetDoor(___pawn.Map) == null && ___pawn.CanReach(c, PathEndMode.OnCell, Danger.None))
                        {
                            tmpRoomCells.Add(c);
                        }
                    }

                    if (tmpRoomCells.Count > 0)
                    {
                        IntVec3 dest = tmpRoomCells.RandomElement();
                        tmpRoomCells.Clear();
                        job = JobMaker.MakeJob(RimWorld.JobDefOf.GotoWander, dest);
                        job.expiryInterval = Rand.Range(120, 240);
                        job.canBashDoors = false;
                    }
                }

                if (job == null)
                {
                    job = JobMaker.MakeJob(RimWorld.JobDefOf.Wait_Wander, Rand.Range(90, 180));
                }
            }
            else
            {
                IntVec3 standCell = terminal.GetContainmentSpawnCell();
                if (___pawn.Position != standCell
                    && standCell.IsValid
                    && ___pawn.GetStatValue(StatDefOf.MoveSpeed) > 0.01f
                    && ___pawn.CanReach(standCell, PathEndMode.OnCell, Danger.None))
                {
                    job = JobMaker.MakeJob(RimWorld.JobDefOf.Goto, standCell);
                    job.expiryInterval = 180;
                    job.canBashDoors = false;
                }
                else
                {
                    job = JobMaker.MakeJob(RimWorld.JobDefOf.Wait, 120);
                }
            }

            __result = new ThinkResult(job, null);
            return false;
        }
    }
}
