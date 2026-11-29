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
    /// <summary>
    /// 房间活体收容补丁：
    /// 1) 处于房间收容态的异想体对外视为非敌对、非威胁，允许员工推门工作而不被炮塔锁敌或触发恐慌逃跑；
    /// 2) 接管房间收容态异想体的任务派发，限制其仅在所属收容室内漫步或定点待机，绝不砸门而出。
    /// </summary>
    public static class Patch_RoomContainment
    {
        /// <summary>判断目标当前是否正处于房间收容控制终端的安全收容中。</summary>
        public static bool IsContainedInRoom(Thing thing)
        {
            return thing is Pawn p
                && !p.Dead
                && p.Spawned
                && p.TryGetComp<CompAbnormalityHoldingPlatformTarget>()?.CurrentlyContainedInRoom == true;
        }

        /// <summary>判断目标是否为已突破收容（处于出逃态且未重新被收容）的异想体。</summary>
        public static bool IsBreachedAbnormality(Pawn p)
        {
            if (p == null || p.Dead || p.Downed || IsContainedInRoom(p))
            {
                return false;
            }

            if (p.TryGetComp<CompAbnormality>()?.Escaped == true)
            {
                return true;
            }

            return p.TryGetComp<CompAbnormalityHoldingPlatformTarget>()?.isEscaping == true;
        }

        /// <summary>判断指定门当前是否因邻接正在进行工作的收容室而处于锁死状态。</summary>
        /// <remarks>只读访问 Map.listerThings 与 regionGrid，保证寻路后台线程安全。</remarks>
        public static bool IsDoorLockedByActiveWork(Building_Door door)
        {
            if (door == null || !door.Spawned || door.Map?.listerThings == null || door.Map.regionGrid == null)
            {
                return false;
            }

            ThingDef terminalDef = Defs.ThingDefOf.LC_ContainmentTerminal;
            List<Thing> terminals = terminalDef != null ? door.Map.listerThings.ThingsOfDef(terminalDef) : null;
            if (terminals == null || terminals.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < terminals.Count; i++)
            {
                if (terminals[i] is Building_AbnormalityContainmentTerminal term
                    && term.Spawned
                    && term.Occupied
                    && term.IsStudySessionActive)
                {
                    Room termRoom = door.Map.regionGrid.GetValidRegionAt_NoRebuild(term.Position)?.Room;
                    if (termRoom == null || termRoom.TouchesMapEdge)
                    {
                        continue;
                    }

                    for (int d = 0; d < GenAdj.CardinalDirections.Length; d++)
                    {
                        IntVec3 adj = door.Position + GenAdj.CardinalDirections[d];
                        if (adj.InBounds(door.Map) && door.Map.regionGrid.GetValidRegionAt_NoRebuild(adj)?.Room == termRoom)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }
    }
}
