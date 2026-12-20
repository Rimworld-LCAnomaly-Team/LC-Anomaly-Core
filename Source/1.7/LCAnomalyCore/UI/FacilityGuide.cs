using System.Collections.Generic;
using System.Linq;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Defs;
using LCAnomalyCore.GameComponent;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.UI
{
    /// <summary>只在设施入门页可见时检查现状。建筑可跳转，完成条件不改变游戏进度。</summary>
    internal sealed class FacilityGuide
    {
        private readonly List<(string title, string hint, bool done, Thing target)> steps = new();
        private readonly Color gold = new(0.96f, 0.84f, 0.44f);
        private readonly Color green = new(0.43f, 0.82f, 0.70f);
        private Vector2 scroll;
        private float nextCheck;
        private int lastMap = -1;
        private int lastGameStart;

        private void Refresh(Map map)
        {
            var state = GameComponent_LC.Instance;
            var extraction = MapComponent_LCExtraction.GetFor(map);
            var terminals = map.listerBuildings.AllBuildingsColonistOfClass<Building_AbnormalityContainmentTerminal>().ToList();
            var cores = map.listerBuildings.AllBuildingsColonistOfClass<Building_DepartmentCore>().ToList();
            bool Powered(Building_DepartmentCore core) => core.CompPower == null || core.CompPower.PowerOn;
            var staffed = cores.FirstOrDefault(c => Powered(c) && c.CompDepartmentCore.AssignedPawnsForReading.Any(p =>
                p?.Map == map && p.IsFreeColonist && p.GetComp<CompPawnStatus>() is { Enabled: true } status && status.AssignedCore == c));
            var active = staffed ?? cores.FirstOrDefault(Powered);
            Building_AbnormalityContainmentTerminal room = null;
            Building_AbnormalityContainmentTerminal noDoor = null;
            foreach (var candidate in terminals)
            {
                if (!candidate.IsRoomValidForContainment(out _)) continue;
                if (candidate.ContainmentRoom.ContainedAndAdjacentThings.Any(t => t is RimWorld.Building_Door))
                {
                    room = candidate;
                    break;
                }
                noDoor ??= candidate;
            }
            var occupied = terminals.FirstOrDefault(t => t.Occupied);
            var standard = terminals.FirstOrDefault(t => t.Occupied && !t.IsHoldingTool);
            var well = extraction?.FindOperationalTerminal();
            bool worked = map.GetComponent<MapComponent_LCQliphothMeltdown>()?.HasCompletedWork == true
                || terminals.Any(t => !t.IsHoldingTool && t.HeldAbnormality?.StudiableComp?.studyPoints > 0);
            bool gear = state.AnomalyStatusSavedDict.Values.Any(s => s.ExtractedEgoArmorAmount > 0 || s.ExtractedEgoWeaponAmount > 0);
            bool intel = DefDatabase<AbnormalityCodexEntryDef>.AllDefsListForReading.Any(e =>
                e.ResolvedEntryKind != CodexEntryKind.Ordeal && state.HasCodexIntel(e, CodexIntelSection.BasicInfo));
            string roomHint = null;
            if (room == null && noDoor != null)
                roomHint = "LC_GuideNoDoor".Translate();
            else if (room == null && terminals.Count > 0)
                terminals[0].IsRoomValidForContainment(out roomHint);

            steps.Clear();
            void Step(string key, bool done, Thing target = null, string reason = null)
            {
                steps.Add((("LC_Guide" + key).Translate(), reason ?? ("LC_Guide" + key + "Hint").Translate().ToString(), done, target));
            }
            Step("Research", DefDatabase<ResearchProjectDef>.GetNamed("LC_EntityContainment").IsFinished &&
                DefDatabase<ResearchProjectDef>.GetNamed("ExtractAbnormalityRiturals").IsFinished);
            string coreHint = null;
            if (cores.Count == 0)
            {
                var def = DefDatabase<ThingDef>.GetNamed("LC_DepartmentCore_ControlTeam");
                string cost = string.Join(", ", def.CostList.Select(v => $"{v.count} × {v.thingDef.LabelCap}"));
                coreHint = "LC_GuideCoreCost".Translate(cost, def.constructionSkillPrerequisite,
                    def.GetCompProperties<RimWorld.CompProperties_Power>().PowerConsumption.ToString("0"));
            }
            else if (active == null) coreHint = "LC_GuideCoreOff".Translate();
            Step("Core", staffed != null, active ?? cores.FirstOrDefault(), coreHint);
            Step("Room", room != null, room ?? noDoor ?? terminals.FirstOrDefault(), roomHint);
            Step("Well", well != null, well ?? extraction?.FindAnyBuiltTerminal(),
                well == null && extraction?.FindAnyBuiltTerminal() != null ? "LC_Extract_NeedPower".Translate().ToString() : null);
            Step("Draw", extraction?.TotalExtractions > 0, well);
            Step("Capture", occupied != null, occupied ?? room);
            Step("Work", worked, standard ?? occupied,
                !worked && standard == null && occupied != null ? "LC_GuideTool".Translate().ToString() : null);
            Step("Intel", intel);
            Step("Gear", gear, standard);
            Step("Breach", state.BreachGuideRead);
        }

        public void Draw(Rect rect, Map map)
        {
            int gameID = Current.Game.GetHashCode();
            if (map.uniqueID != lastMap || lastGameStart != gameID || Time.realtimeSinceStartup >= nextCheck || steps.Count == 0)
            {
                if (map.uniqueID != lastMap || lastGameStart != gameID) scroll = Vector2.zero;
                lastMap = map.uniqueID;
                lastGameStart = gameID;
                Refresh(map);
                nextCheck = Time.realtimeSinceStartup + 0.5f;
            }

            int current = steps.FindIndex(s => !s.done);
            int done = steps.Count(s => s.done);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = gold;
            Widgets.LabelFit(new Rect(rect.x, rect.y, rect.width, 26f), "LC_GuideSummary".Translate(done, steps.Count));
            GUI.color = Color.white;
            var track = new Rect(rect.x, rect.y + 30f, rect.width, 3f);
            Widgets.DrawBoxSolid(track, new Color(0.24f, 0.23f, 0.21f));
            track.width *= done / (float)steps.Count;
            Widgets.DrawBoxSolid(track, green);
            rect.yMin += 43f;
            float width = rect.width - 19f;
            float titleWidth = Mathf.Min(185f, width * 0.22f);
            float hintWidth = width - titleWidth - 164f;
            float Height(string hint) => Mathf.Max(52f, Text.CalcHeight(hint, hintWidth) + 14f);
            var view = new Rect(0f, 0f, width, steps.Sum(s => Height(s.hint) + 4f));
            Widgets.BeginScrollView(rect, ref scroll, view);
            try
            {
                float y = 0;
                for (int i = 0; i < steps.Count; i++)
                {
                    var step = steps[i];
                    float h = Height(step.hint);
                    Color accent = step.done ? green : i == current ? gold : Color.gray;
                    Widgets.DrawBoxSolid(new Rect(0f, y, width, h), new Color(accent.r, accent.g, accent.b, i == current ? 0.13f : 0.055f));
                    Widgets.DrawBoxSolid(new Rect(0f, y, 3f, h), accent);
                    GUI.color = accent;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.LabelFit(new Rect(7f, y, 42f, h), step.done ? "OK" : (i+1).ToString("00"));
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.LabelFit(new Rect(54f, y, titleWidth - 10f, h), step.title);
                    GUI.color = Color.white;
                    Widgets.Label(new Rect(54f + titleWidth, y, hintWidth, h), step.hint);
                    var button = new Rect(width - 94f, y + h / 2f - 14f, 84f, 28f);
                    if (step.target?.Spawned == true && Widgets.ButtonText(button, "LC_FacilityTab_BtnJump".Translate()))
                        CameraJumper.TryJumpAndSelect(step.target);
                    if (i == steps.Count - 1 && !step.done && Widgets.ButtonText(button, "LC_GuideRead".Translate()))
                    {
                        GameComponent_LC.Instance.BreachGuideRead = true;
                        nextCheck = 0f;
                    }
                    y += h + 4f;
                }
            }
            finally { Widgets.EndScrollView(); }
        }
    }
}
