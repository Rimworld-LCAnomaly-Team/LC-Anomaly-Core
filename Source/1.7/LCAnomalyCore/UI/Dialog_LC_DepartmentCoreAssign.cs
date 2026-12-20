using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace LCAnomalyCore.UI
{
    /// <summary>部门名单与分配。所有写入均由部门组件再次校验。</summary>
    public class Dialog_LC_DepartmentCoreAssign : Window
    {
        private readonly CompAssignableDepartmentCore assignable;
        private Vector2 scrollPosition;
        private readonly List<Pawn> roster = new();

        public override Vector2 InitialSize => new Vector2(680f, 510f);

        public Dialog_LC_DepartmentCoreAssign(CompAssignableDepartmentCore assignable)
        {
            this.assignable = assignable;
            doCloseButton = doCloseX = closeOnClickedOutside = absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (!assignable.parent.Spawned) { Close(); return; }
            Text.Font = GameFont.Small;
            var assigned = assignable.AssignedPawnsForReading;
            int current = assigned.Count;
            using (new TextBlock(TextAnchor.MiddleLeft))
            {
                Widgets.LabelFit(new Rect(0, 0, inRect.width - 35f, 30f),
                    $"{assignable.parent.LabelCap}    {current} / {assignable.MaxAssignedPawnsCount}");
            }

            // 一帧只画一份名单，避免点击解除时同一名员工又出现在待分配行。
            roster.Clear();
            roster.AddRange(assigned);
            roster.SortBy(p => p.LabelShort);
            roster.AddRange(assignable.AssigningCandidates.Where(p => !assigned.Contains(p)).OrderBy(p => p.LabelShort));
            var outer = inRect;
            outer.yMin += 40f;
            outer.yMax -= 48f;
            const float rowHeight = 40f;
            var view = new Rect(0f, 0f, outer.width - 18f, roster.Count * rowHeight + 8f);
            Widgets.BeginScrollView(outer, ref scrollPosition, view);
            try
            {
                for (int i = 0; i < roster.Count; i++)
                {
                    float y = i * rowHeight;
                    if (current > 0 && i >= current) y += 8f;
                    if (current > 0 && i == current) Widgets.DrawLineHorizontal(0f, y - 4f, view.width);
                    if (y + rowHeight < scrollPosition.y || y > scrollPosition.y + outer.height) continue;
                    DrawRow(new Rect(0f, y, view.width, rowHeight), roster[i], i < current, i % 2 == 1);
                }
            }
            finally { Widgets.EndScrollView(); }
        }

        private void DrawRow(Rect rect, Pawn pawn, bool assigned, bool stripe)
        {
            if (stripe) Widgets.DrawLightHighlight(rect);
            var status = pawn.GetComp<CompPawnStatus>();
            bool transfer = !assigned && status?.AssignedCore != null;
            var approval = assignable.CanAssignTo(pawn);
            bool allowed = assigned || approval.Accepted;
            string action = assigned ? "LC_AssignableEntity_EntityUnassign" :
                transfer ? "LC_Department_Transfer" : "LC_AssignableEntity_EntityAssign";

            Widgets.ThingIcon(new Rect(0f, rect.y + 3f, 34f, 34f), pawn);
            var button = new Rect(rect.xMax - 132f, rect.y + 4f, 128f, rect.height - 8f);
            using (new TextBlock(TextAnchor.MiddleLeft))
            {
                Widgets.LabelEllipses(new Rect(43f, rect.y, 170f, rect.height), pawn.LabelCap);
                string info = assigned ? "LC_FacilityTab_GradePrefix".Translate(status.SingleLevel.ToString()).ToString()
                    : transfer ? status.AssignedCore.LabelCap.ToString() : "LC_FacilityTab_UnassignedBadge".Translate().ToString();
                var detail = new Rect(218f, rect.y, button.x - 224f, rect.height);
                Widgets.LabelEllipses(detail, info);
                if (!allowed) TooltipHandler.TipRegion(rect, approval.Reason);
                else if (transfer) TooltipHandler.TipRegion(rect, "LC_Department_TransferTip".Translate(info, assignable.parent.LabelCap));
            }
            if (Widgets.ButtonText(button, action.Translate(), active: allowed) && allowed)
            {
                if (assigned) assignable.TryUnassignPawn(pawn);
                else assignable.TryAssignPawn(pawn);
                SoundDefOf.Click.PlayOneShotOnCamera();
            }
        }
    }
}
