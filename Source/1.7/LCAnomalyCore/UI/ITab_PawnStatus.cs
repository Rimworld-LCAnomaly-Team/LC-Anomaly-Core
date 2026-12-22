using System.Collections.Generic;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Hediffs;
using LCAnomalyCore.Misc;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.UI
{
    /// <summary>
    /// 脑叶员工档案信息面板（ITab）：采用脑叶黑曜金红视觉卡片展示四维等级、HP/SP、四色抗性与 E.G.O 配装。
    /// </summary>
    [StaticConstructorOnStartup]
    public class ITab_PawnStatus : ITab
    {
        private static readonly Texture2D TexPanelFrame = ContentFinder<Texture2D>.Get("UI/Codex/Codex_PanelFrame", false);
        private static readonly Texture2D TexSectionBar = ContentFinder<Texture2D>.Get("UI/Codex/Codex_SectionBar", false);
        private static readonly Texture2D TexHazardDivider = ContentFinder<Texture2D>.Get("UI/Codex/Codex_HazardDivider", false);

        private static readonly Color BgDark = new Color(0.06f, 0.07f, 0.09f, 0.96f);
        private static readonly Color CardBg = new Color(0.09f, 0.11f, 0.14f, 0.92f);
        private static readonly Color GoldAccent = new Color(0.95f, 0.84f, 0.44f, 1f);
        private static readonly Color BorderSubtle = new Color(0.35f, 0.32f, 0.24f, 0.72f);

        private static readonly FourColorDamageType[] FourColors =
        {
            FourColorDamageType.Red,
            FourColorDamageType.White,
            FourColorDamageType.Black,
            FourColorDamageType.Pale
        };

        /// <summary>comp</summary>
        protected CompPawnStatus StatusComp => base.SelPawn?.GetComp<CompPawnStatus>();

        /// <summary>是否是职员（comp不为空且阵营为殖民者）</summary>
        protected bool IsEmployee => StatusComp != null && SelPawn != null && SelPawn.Faction == Faction.OfPlayer;

        /// <inheritdoc />
        public override bool IsVisible => IsEmployee;

        /// <summary>获取 <c>DrawThingIcon</c>。</summary>
        protected virtual bool DrawThingIcon => true;

        /// <summary>初始化 <c>ITab_PawnStatus</c> 类的新实例。</summary>
        public ITab_PawnStatus()
        {
            size = new Vector2(Mathf.Min(360f, Verse.UI.screenWidth), 426f);
            labelKey = "LC_TabPawnStatusContents";
        }

        /// <inheritdoc />
        protected override void FillTab()
        {
            Pawn pawn = SelPawn;
            CompPawnStatus status = StatusComp;
            if (pawn == null || status == null)
            {
                return;
            }

            Rect canvas = new Rect(0f, 0f, size.x, size.y);
            if (TexPanelFrame != null)
            {
                GUI.DrawTexture(canvas, TexPanelFrame, ScaleMode.StretchToFill);
            }
            else
            {
                Widgets.DrawBoxSolidWithOutline(canvas, BgDark, BorderSubtle);
            }

            Rect rect = canvas.ContractedBy(12f);
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;

            try
            {
                float y = rect.y;

                // 1. Header Strip: Employee Name + Overall Grade Badge + Assigned Dept
                Rect headerBar = new Rect(rect.x, y, rect.width, 32f);
                if (TexSectionBar != null)
                {
                    GUI.DrawTexture(headerBar, TexSectionBar, ScaleMode.StretchToFill);
                }
                else
                {
                    Widgets.DrawBoxSolidWithOutline(headerBar, CardBg, BorderSubtle);
                }

                string gradeStr = status.Enabled
                    ? "LC_ITab_PawnStatus_AvgLevel".Translate() + status.SingleLevel.ToString()
                    : "LC_ITab_PawnStatus_NonTriggered".Translate() + status.SingleLevel.ToString();

                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = GoldAccent;
                Rect gradePill = new Rect(headerBar.xMax - 122f, headerBar.y + 5f, 114f, 22f);
                // 标题纹理左侧的斜金条随宽度一起缩放，姓名与右侧等级框各留一段空白。
                float nameX = headerBar.x + Mathf.Max(32f, headerBar.width * .085f);
                Widgets.LabelEllipses(new Rect(nameX, headerBar.y, gradePill.x - 8f - nameX, headerBar.height), pawn.LabelShortCap);
                Color gradeColor = status.Enabled ? GoldAccent : new Color(0.95f, 0.34f, 0.32f);
                Widgets.DrawBoxSolidWithOutline(gradePill, new Color(0.14f, 0.11f, 0.08f, 0.94f), gradeColor);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = gradeColor;
                Widgets.LabelFit(gradePill.ContractedBy(3f, 0f), gradeStr);

                y = headerBar.yMax + 4f;

                string deptName = status.Enabled && status.AssignedCore != null
                    ? status.AssignedCore.LabelCap.ToString()
                    : "LC_FacilityTab_UnassignedBadge".Translate().ToString();
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = status.Enabled ? new Color(0.66f, 0.88f, 1.0f) : ColoredText.SubtleGrayColor;
                Widgets.LabelFit(new Rect(rect.x + 4f, y, rect.width - 8f, 18f),
                    "LC_ITab_PawnStatus_DepartmentLine".Translate(deptName));
                y += 20f;

                if (TexHazardDivider != null)
                {
                    GUI.DrawTexture(new Rect(rect.x, y, rect.width, 4f), TexHazardDivider, ScaleMode.StretchToFill);
                    y += 8f;
                }
                else
                {
                    y += 4f;
                }

                // 2. Four Virtues (Fortitude / Prudence / Temperance / Justice)
                DrawVirtueRow(new Rect(rect.x, y, rect.width, 20f), "LC_ITab_PawnStatus_Fortitude".Translate(), status, EPawnStatus.Fortitude, new Color(0.95f, 0.32f, 0.32f), ColorUtil.RedTex);
                y += 23f;
                DrawVirtueRow(new Rect(rect.x, y, rect.width, 20f), "LC_ITab_PawnStatus_Prudence".Translate(), status, EPawnStatus.Prudence, new Color(0.95f, 0.95f, 0.96f), ColorUtil.WhiteTex);
                y += 23f;
                DrawVirtueRow(new Rect(rect.x, y, rect.width, 20f), "LC_ITab_PawnStatus_Temperance".Translate(), status, EPawnStatus.Temperance, new Color(0.78f, 0.45f, 0.98f), ColorUtil.PurpleTex);
                y += 23f;
                DrawVirtueRow(new Rect(rect.x, y, rect.width, 20f), "LC_ITab_PawnStatus_Justice".Translate(), status, EPawnStatus.Justice, new Color(0.42f, 0.88f, 0.98f), ColorUtil.CyanTex);
                y += 28f;

                // 3. Vitals Row (HP / SP)
                float hpPct = Mathf.Clamp01(pawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f);
                Hediff_LCMentalDamage mentalHediff = pawn.health?.hediffSet?.GetFirstHediffOfDef(Defs.HediffDefOf.LC_MentalDamage) as Hediff_LCMentalDamage;
                float spPct = Mathf.Clamp01(1f - (mentalHediff?.Severity ?? 0f));

                float halfW = (rect.width - 8f) * 0.5f;
                DrawVitalBar(new Rect(rect.x, y, halfW, 20f), $"HP {hpPct * 100f:0}%", hpPct, new Color(0.32f, 0.88f, 0.46f));
                DrawVitalBar(new Rect(rect.x + halfW + 8f, y, halfW, 20f), $"SP {spPct * 100f:0}%", spPct, new Color(0.36f, 0.82f, 0.98f));
                y += 26f;

                // 4. Four-Color Resistances Grid (2x2)
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = GoldAccent;
                Widgets.Label(new Rect(rect.x, y, rect.width, 18f), "LC_ITab_PawnStatus_ResistHeader".Translate());
                y += 20f;

                float cardW = (rect.width - 8f) * 0.5f;
                float cardH = 26f;
                for (int i = 0; i < FourColors.Length; i++)
                {
                    FourColorDamageType dmgType = FourColors[i];
                    int col = i % 2;
                    int row = i / 2;
                    Rect resRect = new Rect(rect.x + col * (cardW + 8f), y + row * (cardH + 4f), cardW, cardH);
                    Widgets.DrawBoxSolidWithOutline(resRect, CardBg, BorderSubtle);

                    Texture2D dmgIcon = FourColorPopupTextures.GetIcon(dmgType);
                    if (dmgIcon != null)
                    {
                        GUI.color = Color.white;
                        GUI.DrawTexture(new Rect(resRect.x + 5f, resRect.y + 5f, 16f, 16f), dmgIcon, ScaleMode.ScaleToFit);
                    }

                    float val = FourColorDisplayHelper.ComputeEffectivePawnResistance(pawn, dmgType, out _, out _, out _, out _, out _);
                    string resLabel = $"{FourColorDisplayHelper.FormatColoredDamageType(dmgType)}  {FourColorDisplayHelper.FormatResistanceValue(val, dmgType)}";
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleLeft;
                    GUI.color = Color.white;
                    Widgets.LabelFit(new Rect(resRect.x + 25f, resRect.y, resRect.width - 28f, resRect.height), resLabel);
                }
                y += (cardH + 4f) * 2f + 6f;

                // 5. E.G.O Loadout Strip (Weapon, Suit, Gifts)
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = GoldAccent;
                Widgets.Label(new Rect(rect.x, y, rect.width, 18f), "LC_ITab_PawnStatus_EgoLoadoutHeader".Translate());
                y += 20f;

                Thing weapon = pawn.equipment?.Primary;
                Apparel suit = FindPrimarySuit(pawn);
                int giftCount = CountWornEgoGifts(pawn);

                DrawGearRow(new Rect(rect.x, y, rect.width, 24f), "LC_ITab_PawnStatus_WeaponLabel".Translate(), weapon);
                y += 27f;
                DrawGearRow(new Rect(rect.x, y, rect.width, 24f), "LC_ITab_PawnStatus_SuitLabel".Translate(), suit);
                y += 27f;

                Rect giftRect = new Rect(rect.x, y, rect.width, 22f);
                Widgets.DrawBoxSolidWithOutline(giftRect, CardBg, BorderSubtle);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = new Color(0.84f, 0.88f, 0.94f);
                Widgets.LabelFit(giftRect.ContractedBy(6f, 0f), "LC_ITab_PawnStatus_GiftsCount".Translate(giftCount));
                y += 26f;

                DrawResonanceRow(new Rect(rect.x, y, rect.width, 26f), pawn);
            }
            finally
            {
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                GUI.color = oldColor;
            }
        }

        private static void DrawVirtueRow(Rect rect, string label, CompPawnStatus status, EPawnStatus type, Color textColor, Texture2D fillTex)
        {
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = textColor;
            string levelTag = $"{label} {status.GetPawnStatusELevel(type)}";
            Widgets.LabelFit(new Rect(rect.x, rect.y, 108f, rect.height), levelTag);

            int val = status.GetPawnStatusLevel(type).Status;
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(rect.x + 110f, rect.y, 34f, rect.height), val.ToString());

            Rect barRect = new Rect(rect.x + 150f, rect.y + 3f, rect.width - 150f, rect.height - 6f);
            Widgets.DrawBoxSolidWithOutline(barRect, new Color(0.05f, 0.06f, 0.08f, 0.95f), BorderSubtle);
            float pct = Mathf.Clamp01(val / 130f);
            if (pct > 0f && fillTex != null)
            {
                Rect inner = barRect.ContractedBy(1.5f);
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(inner.x, inner.y, Mathf.Max(2f, inner.width * pct), inner.height), fillTex, ScaleMode.StretchToFill);
            }
            GUI.color = Color.white;
        }

        private static void DrawVitalBar(Rect rect, string label, float pct, Color fillColor)
        {
            Widgets.DrawBoxSolidWithOutline(rect, new Color(0.05f, 0.06f, 0.08f, 0.95f), BorderSubtle);
            Rect inner = rect.ContractedBy(1.5f);
            if (pct > 0f)
            {
                Widgets.DrawBoxSolid(new Rect(inner.x, inner.y, Mathf.Max(2f, inner.width * pct), inner.height), new Color(fillColor.r * 0.55f, fillColor.g * 0.55f, fillColor.b * 0.55f, 0.95f));
            }
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Color.white;
            Widgets.Label(rect, label);
        }

        private static void DrawGearRow(Rect rect, string prefix, Thing item)
        {
            Widgets.DrawBoxSolidWithOutline(rect, CardBg, BorderSubtle);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;

            GUI.color = ColoredText.SubtleGrayColor;
            Widgets.LabelFit(new Rect(rect.x + 6f, rect.y, 64f, rect.height), prefix);

            if (item != null)
            {
                Widgets.ThingIcon(new Rect(rect.x + 70f, rect.y + 2f, 20f, 20f), item);
                GUI.color = Color.white;
                Widgets.LabelEllipses(new Rect(rect.x + 94f, rect.y, rect.width - 122f, rect.height), item.LabelCap);
                Widgets.InfoCardButton(rect.xMax - 24f, rect.y + 1f, item);
            }
            else
            {
                GUI.color = ColoredText.SubtleGrayColor;
                Widgets.Label(new Rect(rect.x + 70f, rect.y, rect.width - 76f, rect.height), "-");
            }
            GUI.color = Color.white;
        }

        private static void DrawResonanceRow(Rect rect, Pawn pawn)
        {
            EgoResonanceProfile profile = EgoSetResonanceUtility.Evaluate(pawn);
            bool active = profile.IsActive;
            Color accent = !active
                ? BorderSubtle
                : (profile.Tier >= 3 ? GoldAccent : new Color(0.42f, 0.85f, 0.96f, 1f));

            Widgets.DrawBoxSolidWithOutline(
                rect,
                active ? new Color(0.12f, 0.14f, 0.18f, 0.95f) : CardBg,
                accent);

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = active ? accent : ColoredText.SubtleGrayColor;

            if (!active)
            {
                Widgets.LabelFit(rect.ContractedBy(6f, 0f), "LC_EgoResonance_None".Translate());
            }
            else
            {
                int outPct = Mathf.RoundToInt((profile.OutgoingDamageMultiplier - 1f) * 100f);
                int inPct = Mathf.RoundToInt((1f - profile.IncomingDamageFactor) * 100f);
                int movePct = Mathf.RoundToInt(profile.MoveSpeedOffset * 100f);
                int workPct = Mathf.RoundToInt(profile.WorkSpeedOffset * 100f);

                ThingDef codexTarget = DefDatabase<ThingDef>.GetNamedSilentFail(profile.SetKey);
                string setTitle = codexTarget != null ? codexTarget.LabelCap.ToString() : profile.SetKey;
                string line = "LC_EgoResonance_Active".Translate(profile.Tier, setTitle, outPct, inPct);
                Widgets.LabelFit(rect.ContractedBy(6f, 0f), line);

                string sigText = profile.Tier >= 3 && !string.IsNullOrEmpty(profile.SignatureKey)
                    ? profile.SignatureKey.Translate().ToString()
                    : "LC_EgoResonance_Sig_None".Translate().ToString();
                string tip = "LC_EgoResonance_Tooltip".Translate(
                    setTitle,
                    profile.Tier,
                    profile.RiskLevel.ToString(),
                    outPct,
                    inPct,
                    movePct,
                    workPct,
                    sigText);
                TooltipHandler.TipRegion(rect, tip);
            }

            GUI.color = Color.white;
        }

        private static Apparel FindPrimarySuit(Pawn pawn)
        {
            if (pawn?.apparel?.WornApparel == null)
            {
                return null;
            }

            Apparel best = null;
            foreach (Apparel ap in pawn.apparel.WornApparel)
            {
                if (ap == null) continue;
                if (FourColorOverrides.TryGetApparelProfile(ap.def, out var prof) && prof.isAuthoredEgo)
                {
                    return ap;
                }
                if (best == null && (ap.def.thingCategories == null || !ap.def.thingCategories.Any(c => c.defName == "LC_Apparel_Accessory_EGO")))
                {
                    best = ap;
                }
            }
            return best;
        }

        private static int CountWornEgoGifts(Pawn pawn)
        {
            if (pawn?.apparel?.WornApparel == null)
            {
                return 0;
            }

            int count = 0;
            foreach (Apparel ap in pawn.apparel.WornApparel)
            {
                if (ap?.def?.thingCategories != null
                    && ap.def.thingCategories.Any(c => c.defName == "LC_Apparel_Accessory_EGO"))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
