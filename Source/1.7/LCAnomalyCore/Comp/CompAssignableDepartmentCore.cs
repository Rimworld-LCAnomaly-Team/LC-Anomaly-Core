using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.UI;
using LCAnomalyCore.Util;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>
    /// 部门核心Comp
    /// </summary>
    public class CompAssignableDepartmentCore : CompAssignableToPawn
    {
        /// <summary>
        /// CompProperties
        /// </summary>
        public new CompProperties_AssignableDepartmentCore Props => (CompProperties_AssignableDepartmentCore)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            DepartmentCoreUtility.RegisterCore((Building_DepartmentCore)parent);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            DepartmentCoreUtility.UnregisterCore(map, (Building_DepartmentCore)parent);
            base.PostDeSpawn(map, mode);
        }

        /// <summary>
        /// 候选者列表
        /// </summary>
        public override IEnumerable<Pawn> AssigningCandidates
        {
            get
            {
                if (!parent.Spawned)
                {
                    return Enumerable.Empty<Pawn>();
                }

                //只有拥有员工属性Comp的单位才会出现在分配列表中
                return parent.Map.mapPawns.FreeColonists.Where(x => x.GetComp<CompPawnStatus>() != null);
            }
        }

        /// <inheritdoc />
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (ShouldShowAssignmentGizmo())
            {
                Command_Action command_Action = new Command_Action();
                command_Action.defaultLabel = "LC_AssignmentGizmo_DepartmentCore_Label".Translate();
                command_Action.icon = ContentFinder<Texture2D>.Get("UI/Commands/Assignment/DepartmentCore", true);
                command_Action.defaultDesc = "LC_AssignmentGizmo_DepartmentCore_Desc".Translate();
                command_Action.action = delegate ()
                {
                    Find.WindowStack.Add(new Dialog_LC_DepartmentCoreAssign(this));
                };

                //不存在可分配工作的单位，就禁用按钮
                if (assignedPawns.Count == 0 && !AssigningCandidates.Any())
                    command_Action.Disable("LC_AssignmentGizmo_NoAssignablePawns_Desc".Translate());

                yield return command_Action;
            }
        }

        public override AcceptanceReport CanAssignTo(Pawn pawn)
        {
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer || pawn == null || pawn.Dead
                || !pawn.IsFreeColonist || pawn.MapHeld != parent.Map || pawn.GetComp<CompPawnStatus>() == null)
                return "LC_Department_InvalidEmployee".Translate();
            if (!HasFreeSlot && !assignedPawns.Contains(pawn))
                return "LC_Department_CapacityReached".Translate(MaxAssignedPawnsCount);
            return AcceptanceReport.WasAccepted;
        }

        public override void TryAssignPawn(Pawn pawn)
        {
            // 先核对目标部门容量。直接转部保留员工状态与成长，不经过一次停用、重建。
            if (!CanAssignTo(pawn).Accepted) return;
            CompPawnStatus status = pawn.GetComp<CompPawnStatus>();
            if (status.AssignedCore != null && status.AssignedCore != parent)
                status.AssignedCore.CompDepartmentCore?.assignedPawns.Remove(pawn);
            base.TryAssignPawn(pawn);
            status.SetPawnStatusEnabled(true, (Building_DepartmentCore)parent);
        }

        public override void ForceAddPawn(Pawn pawn) => TryAssignPawn(pawn);

        public override void ForceRemovePawn(Pawn pawn)
        {
            TryUnassignPawn(pawn);
            uninstalledAssignedPawns.Remove(pawn);
        }

        public override void TryUnassignPawn(Pawn pawn, bool sort = true, bool uninstall = false)
        {
            base.TryUnassignPawn(pawn, sort, uninstall);
            CompPawnStatus status = pawn?.GetComp<CompPawnStatus>();
            if (status?.AssignedCore == parent) status.SetPawnStatusEnabled(false);
        }

        /// <summary>执行 <c>UnassignAllPawn</c> 定义的操作。</summary>
        public void UnassignAllPawn()
        {
            for (int i = assignedPawns.Count - 1; i >= 0; i--)
                TryUnassignPawn(assignedPawns[i], sort: false);
        }

        /// <summary>旧档可能同时保留多份名单。先恢复员工记录的归属，再用原名单补位。</summary>
        internal static void ReconcileAfterLoad()
        {
            var cores = Find.Maps.SelectMany(m => m.listerBuildings.AllBuildingsColonistOfClass<Building_DepartmentCore>())
                .OrderBy(c => c.thingIDNumber).ToList();
            var rosters = cores.ToDictionary(c => c, c => c.CompDepartmentCore.assignedPawns.ToArray());
            var employees = Find.Maps.SelectMany(m => m.mapPawns.FreeColonists)
                .Where(p => p.GetComp<CompPawnStatus>()?.AssignedCore != null)
                .Concat(rosters.Values.SelectMany(list => list))
                .Where(p => p != null && !p.Destroyed && p.GetComp<CompPawnStatus>() != null)
                .Distinct().OrderBy(p => p.thingIDNumber).ToList();
            var restored = new Dictionary<Pawn, Building_DepartmentCore>();
            void Restore(Pawn pawn, Building_DepartmentCore core)
            {
                if (pawn == null || pawn.Destroyed || pawn.Dead || !pawn.IsFreeColonist || restored.ContainsKey(pawn)
                    || pawn.GetComp<CompPawnStatus>() == null || core == null || !rosters.ContainsKey(core)
                    || !core.CompDepartmentCore.HasFreeSlot) return;
                core.CompDepartmentCore.assignedPawns.Add(pawn);
                restored.Add(pawn, core);
            }

            foreach (var core in cores) core.CompDepartmentCore.assignedPawns.Clear();
            foreach (Pawn pawn in employees) Restore(pawn, pawn.GetComp<CompPawnStatus>().AssignedCore);
            foreach (var core in cores)
            {
                foreach (Pawn pawn in rosters[core]) Restore(pawn, core);
                core.CompDepartmentCore.SortAssignedPawns();
            }

            int overflow = 0;
            foreach (Pawn pawn in employees)
            {
                CompPawnStatus status = pawn.GetComp<CompPawnStatus>();
                if (restored.TryGetValue(pawn, out var core))
                {
                    status.SetPawnStatusEnabled(true, core);
                }
                else
                {
                    status.SetPawnStatusEnabled(false);
                    if (!pawn.Dead && pawn.IsFreeColonist) overflow++;
                }
            }
            if (overflow > 0)
                Messages.Message("LC_Department_RepairUnassigned".Translate(overflow), MessageTypeDefOf.CautionInput, false);
        }

        /// <summary>
        /// 进行治疗
        /// </summary>
        /// <param name="employee">员工</param>
        /// <param name="curFuel">当前燃料数量</param>
        /// <returns>治疗消耗倍率</returns>
        public int DoHeal(Pawn employee, float curFuel)
        {
            if (employee?.equipment?.Primary?.def.GetModExtension<ModExtensions.FourColorWeaponExtension>()?.preventDepartmentHealing == true)
                return 0;
            int times = 0;
            float unitConsume = DepartmentCoreUtility.GetEffectiveHealFuelCost(Props.healConsumeAmount);
            int maxTimes = unitConsume > 0f ? (int)(curFuel / unitConsume) : 999;

            //治疗断肢
            List<BodyPartRecord> list_missingPart = HealthUtil.FindAllMissingBodyPart(employee);
            if (list_missingPart.Count > 0)
            {
                foreach (BodyPartRecord part in list_missingPart)
                {
                    //检查燃料是否够用
                    if (times + 2 > maxTimes)
                        return times;

                    //以两倍率消耗来修复肢体
                    employee.health.RestorePart(part);
                    times += 2;

                    DoRestoreEffect(employee, part);
                }
            }

            //治疗伤口
            List<Hediff_Injury> list_injury = [];
            employee.health.hediffSet.GetHediffs(ref list_injury);
            if (list_injury.Count > 0)
            {
                int healedInjuries = 0;
                foreach (Hediff_Injury injury in list_injury)
                {
                    //检查燃料是否够用
                    if (times + 1 > maxTimes)
                        return times;

                    //以1倍率和指定耐久来治疗伤口
                    injury.Heal(Props.healAmount);
                    times++;
                    healedInjuries++;
                }

                if (healedInjuries > 0)
                {
                    DoHealEffect(employee, Props.healAmount, healedInjuries);
                }
            }

            //安保部及安保部核心抑制永久奖励额外提供精神损伤（LC_MentalDamage）恢复
            float effectiveMentalHeal = DepartmentCoreUtility.GetEffectiveHealMentalAmount(Props.healMentalAmount);
            if (effectiveMentalHeal > 0f && Defs.HediffDefOf.LC_MentalDamage != null && times + 1 <= maxTimes)
            {
                Hediff mentalDamage = employee.health?.hediffSet?.GetFirstHediffOfDef(Defs.HediffDefOf.LC_MentalDamage);
                if (mentalDamage != null && mentalDamage.Severity > 0.001f)
                {
                    float recovered = Mathf.Min(effectiveMentalHeal, mentalDamage.Severity);
                    mentalDamage.Severity -= recovered;
                    if (mentalDamage.Severity <= 0.001f)
                    {
                        employee.health.RemoveHediff(mentalDamage);
                    }
                    times++;
                    DoMentalHealEffect(employee, recovered);
                }
            }

            return times;
        }

        /// <summary>
        /// 触发精神恢复特效
        /// </summary>
        protected void DoMentalHealEffect(Pawn employee, float recovered)
        {
            if (employee?.MapHeld == null)
            {
                return;
            }

            MoteMaker.ThrowText(employee.PositionHeld.ToVector3(), employee.MapHeld, $"SP +{Mathf.RoundToInt(recovered * 100f)}%", Color.cyan);
            FleckMaker.ThrowMetaIcon(employee.PositionHeld, employee.MapHeld, FleckDefOf.HealingCross, 0.42f);
        }

        /// <summary>
        /// 触发断肢修复特效
        /// </summary>
        /// <param name="employee">pawn</param>
        /// <param name="part">部位</param>
        protected void DoRestoreEffect(Pawn employee, BodyPartRecord part)
        {
            MoteMaker.ThrowText(employee.PositionHeld.ToVector3(), employee.MapHeld, $"{part.def.label.Translate()}", Color.cyan);
            FleckMaker.ThrowMetaIcon(employee.PositionHeld, employee.MapHeld, FleckDefOf.HealingCross, 0.42f);
        }

        /// <summary>
        /// 触发治疗特效
        /// </summary>
        /// <param name="employee">pawn</param>
        /// <param name="amount">单位治疗量</param>
        /// <param name="count">治疗部位数量</param>
        protected void DoHealEffect(Pawn employee, float amount, int count)
        {
            MoteMaker.ThrowText(employee.PositionHeld.ToVector3(), employee.MapHeld, $"{amount} * {count}", Color.green);
            FleckMaker.ThrowMetaIcon(employee.PositionHeld, employee.MapHeld, FleckDefOf.HealingCross, 0.42f);
        }
    }
}
