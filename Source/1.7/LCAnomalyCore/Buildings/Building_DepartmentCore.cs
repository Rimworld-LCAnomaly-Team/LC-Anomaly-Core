using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Buildings
{
    /// <summary>
    /// 部门核心建筑
    /// </summary>
    public class Building_DepartmentCore : Verse.Building
    {
        /// <summary>
        /// 部门comp
        /// </summary>
        public CompAssignableDepartmentCore CompDepartmentCore
        {
            get
            {
                compDepartmentCore ??= GetComp<CompAssignableDepartmentCore>();
                return compDepartmentCore;
            }
        }

        private CompAssignableDepartmentCore compDepartmentCore;

        /// <summary>
        /// 电力comp
        /// </summary>
        public CompPowerTrader CompPower
        {
            get
            {
                compPower ??= GetComp<CompPowerTrader>();
                return compPower;
            }
        }

        private CompPowerTrader compPower;

        /// <summary>
        /// 燃料Comp
        /// </summary>
        public CompRefuelable CompRefuelable
        {
            get
            {
                compRefuelable ??= GetComp<CompRefuelable>();
                return compRefuelable;
            }
        }

        private CompRefuelable compRefuelable;

        private const int HealPulseDurationTicks = 75;
        private GenDraw.FillableBarRequest fillableBarRequest;
        private int healTimer;
        private int healPulseTicksRemaining;
        private List<int> pulseContacts = new();
        private readonly DepartmentHealWave wave = new();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref healTimer, "lcHealTimer");
            Scribe_Values.Look(ref healPulseTicksRemaining, "lcPulseTicksRemaining");
            Scribe_Collections.Look(ref pulseContacts, "lcPulseContacts", LookMode.Value);
            pulseContacts ??= new List<int>();
        }

        /// <inheritdoc />
        protected override void Tick()
        {
            base.Tick();

            if (healPulseTicksRemaining > 0)
            {
                AdvancePulse();
            }

            //通电才能工作
            if (CompPower.PowerOn)
            {
                healTimer++;

                //按设定的时间间隔进行房间治疗
                if (healTimer >= CompDepartmentCore.Props.healDuration)
                {
                    healTimer = 0;
                    TryHeal();
                }
            }
        }

        /// <inheritdoc />
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                yield return gizmo;
            }

            foreach (Gizmo bulletGizmo in ManagerBulletUtility.GetBulletGizmos(this))
            {
                yield return bulletGizmo;
            }
        }

        /// <inheritdoc />
        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            //清理所有已分配员工
            StopPulse();
            wave.Dispose();
            CompDepartmentCore.UnassignAllPawn();
            base.DeSpawn(mode);
        }

        private Room ResolveHealRoom()
        {
            if (!Spawned || !CompPower.PowerOn
                || GameComponent.GameComponent_LC.Instance?.SuppressionHealLocked == true)
                return null;
            Room room = InteractionCell.GetRoom(Map) ?? this.GetRoom();
            return room != null && !room.TouchesMapEdge ? room : null;
        }

        /// <summary>仅发射能量波。治疗与扣费均发生在波前抵达员工时。</summary>
        public void TryHeal()
        {
            if (healPulseTicksRemaining > 0 || ResolveHealRoom() is not Room room
                || CompRefuelable.Fuel < DepartmentCoreUtility.GetEffectiveHealFuelCost(CompDepartmentCore.Props.healConsumeAmount))
                return;

            wave.Prepare(room, DrawPos);
            pulseContacts.Clear();
            healPulseTicksRemaining = HealPulseDurationTicks;
        }

        private void StopPulse()
        {
            healPulseTicksRemaining = 0;
            pulseContacts.Clear();
        }

        private float PulseRadius => wave.MaxRadius * (1f - (float)healPulseTicksRemaining / HealPulseDurationTicks);

        private void AdvancePulse()
        {
            Room room = ResolveHealRoom();
            if (room == null)
            {
                StopPulse();
                return;
            }

            wave.Prepare(room, DrawPos);
            float previous = PulseRadius;
            healPulseTicksRemaining--;
            float radius = PulseRadius;
            float cost = DepartmentCoreUtility.GetEffectiveHealFuelCost(CompDepartmentCore.Props.healConsumeAmount);
            var employees = Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
            for (int i = 0; i < employees.Count; i++)
            {
                Pawn pawn = employees[i];
                if (!pawn.Spawned || pawn.Dead || pawn.GetComp<CompPawnStatus>()?.Enabled != true
                    || pulseContacts.Contains(pawn.thingIDNumber))
                    continue;

                // 使用本帧扫过的环带，避免大房间中跨格漏判。已走过的中心不会补发治疗。
                float distance = (pawn.Position.ToVector3Shifted() - DrawPos).Yto0().magnitude;
                if (distance < previous - DepartmentHealWave.ContactWidth
                    || distance > radius + DepartmentHealWave.ContactWidth || pawn.GetRoom() != room)
                    continue;

                float fuel = CompRefuelable.Fuel;
                if (fuel < cost)
                    break;
                pulseContacts.Add(pawn.thingIDNumber);
                int used = CompDepartmentCore.DoHeal(pawn, fuel);
                if (used > 0 && cost > 0f)
                    CompRefuelable.ConsumeFuel(cost * used);
            }
            if (healPulseTicksRemaining == 0)
                pulseContacts.Clear();
        }

        private Color GetHealOverlayColor(float alpha)
        {
            Color dept = CompDepartmentCore?.Props?.fillableBarColor ?? new Color(0.28f, 0.92f, 0.60f, 1f);
            Color blended = Color.Lerp(dept, new Color(0.28f, 0.96f, 0.62f, 1f), 0.55f);
            blended.a = alpha;
            return blended;
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            if (!Spawned) return;
            Room room = InteractionCell.GetRoom(Map) ?? this.GetRoom();
            if (room == null || room.TouchesMapEdge) return;

            wave.Prepare(room, DrawPos);
            GenDraw.DrawFieldEdges(wave.Cells, GetHealOverlayColor(0.85f));
        }

        /// <summary>
        /// 绘制方法
        /// </summary>
        /// <param name="drawLoc">位置</param>
        /// <param name="flip">是否翻转</param>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            //base.DrawAt(drawLoc, flip);
            var offsetPos = drawLoc + Vector3.up * 0.1f;

            GraphicUtil
                .DepartmentCore_GetCachedBaseGraphic(CompRefuelable.FuelPercentOfMax)
                .Draw(drawLoc + Altitudes.AltIncVect * 2f, base.Rotation, this, 0f);

            GraphicUtil
                .DepartmentCore_GetCachedTopGraphic()[CompDepartmentCore.Props.departmentType.ToString()]
                .Draw(offsetPos + Altitudes.AltIncVect * 2f, base.Rotation, this, 0f);

            ProgressBarDraw(offsetPos);
            DrawHealPulseOverlay(drawLoc);
        }

        private void DrawHealPulseOverlay(Vector3 drawLoc)
        {
            if (healPulseTicksRemaining <= 0 || !UnityData.IsInMainThread || ResolveHealRoom() is not Room room)
                return;
            wave.Prepare(room, DrawPos);
            wave.Draw(drawLoc, PulseRadius, GetHealOverlayColor(0.85f));
        }

        /// <summary>
        /// 绘制再生进度条
        /// </summary>
        private void ProgressBarDraw(Vector3 drawLoc)
        {
            if (fillableBarRequest.filledMat == null)
            {
                LogUtil.Warning("部门核心建筑进度条为null，准备初始化");

                fillableBarRequest = default;
                fillableBarRequest.center = drawLoc + Vector3.back * 1.294f + Vector3.left * 0.12f;
                fillableBarRequest.size = new Vector2(1.94f, 0.29f);
                fillableBarRequest.filledMat = SolidColorMaterials.SimpleSolidColorMaterial(CompDepartmentCore.Props.fillableBarColor);
                fillableBarRequest.unfilledMat = SolidColorMaterials.SimpleSolidColorMaterial(Color.clear);
                fillableBarRequest.margin = 0.15f;
            }

            fillableBarRequest.fillPercent = 1.0f * healTimer / CompDepartmentCore.Props.healDuration;
            GenDraw.DrawFillableBar(fillableBarRequest);
        }
    }
}
