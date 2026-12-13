using System.Linq;
using System.Runtime.CompilerServices;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using RimWorld;
using Verse;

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

        // 寻路线程只读快照。仅在工作开始和结束时替换数组，空闲门无需扫描整张地图的终端。
        private sealed class ActiveSessions
        {
            internal volatile Building_AbnormalityContainmentTerminal[] terminals =
                System.Array.Empty<Building_AbnormalityContainmentTerminal>();
        }

        private static readonly ConditionalWeakTable<Map, ActiveSessions> sessions = new();

        internal static void SetWorkActive(Building_AbnormalityContainmentTerminal terminal, bool active)
        {
            if (terminal.Map == null) return;
            var state = sessions.GetOrCreateValue(terminal.Map);
            var current = state.terminals;
            if (active == current.Contains(terminal)) return;
            state.terminals = active ? current.Append(terminal).ToArray() : current.Where(t => t != terminal).ToArray();
        }

        /// <summary>判断指定门当前是否因邻接正在进行工作的收容室而处于锁死状态。</summary>
        /// <remarks>只读访问工作快照与 regionGrid，保证寻路后台线程安全。</remarks>
        public static bool IsDoorLockedByActiveWork(Building_Door door)
        {
            if (door?.Map == null || !sessions.TryGetValue(door.Map, out var state))
                return false;

            var terminals = state.terminals;
            for (int i = 0; i < terminals.Length; i++)
            {
                var term = terminals[i];
                if (term != null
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
