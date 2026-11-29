using System;
using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Damage;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Interface;
using LCAnomalyCore.Misc;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(StatDrawEntry), nameof(StatDrawEntry.Draw))]
    internal static class Patch_StatDrawEntry_Draw_FourColorIcons
    {
        private const float IconSize = 16f;
        private const float IconGap = 2f;
        private const float IconPaddingRight = 4f;

        private static bool Prefix(
            StatDrawEntry __instance,
            ref float __result,
            float x,
            float y,
            float width,
            bool selected,
            bool highlightLabel,
            bool lowlightLabel,
            Action clickedCallback,
            Action mousedOverCallback,
            Vector2 scrollPosition,
            Rect scrollOutRect,
            string valueCached)
        {
            if (__instance?.stat == null || !TryResolveIcons(__instance.stat, __instance.optionalReq, out Texture2D primaryIcon, out Texture2D secondaryIcon))
            {
                return true;
            }

            int iconCount = secondaryIcon != null ? 2 : 1;
            float iconBlockWidth = iconCount * IconSize + (iconCount - 1) * IconGap + IconPaddingRight;
            float valueColWidth = width * 0.45f;
            float textWidth = Mathf.Max(20f, valueColWidth - iconBlockWidth);
            string text = valueCached ?? __instance.ValueString;
            float rowHeight = Mathf.Max(20f, Text.CalcHeight(text, textWidth));
            Rect rect = new Rect(8f, y, width, rowHeight);

            if (!(y - scrollPosition.y + rect.height < 0f) && !(y - scrollPosition.y > scrollOutRect.height))
            {
                Color prevColor = GUI.color;
                try
                {
                    GUI.color = Color.white;
                    if (selected)
                    {
                        Widgets.DrawHighlightSelected(rect);
                    }
                    else if (Mouse.IsOver(rect))
                    {
                        Widgets.DrawHighlight(rect);
                    }

                    if (highlightLabel)
                    {
                        Widgets.DrawTextHighlight(rect);
                    }

                    GUI.color = lowlightLabel ? Color.grey : Color.white;
                    Rect labelRect = rect;
                    labelRect.width -= valueColWidth;
                    Widgets.Label(labelRect, __instance.LabelCap);

                    Rect valueRect = rect;
                    valueRect.x = labelRect.xMax;
                    valueRect.width = valueColWidth;

                    float iconY = valueRect.y + 2f;
                    GUI.color = lowlightLabel ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
                    GUI.DrawTexture(new Rect(valueRect.x, iconY, IconSize, IconSize), primaryIcon);
                    if (secondaryIcon != null)
                    {
                        GUI.DrawTexture(new Rect(valueRect.x + IconSize + IconGap, iconY, IconSize, IconSize), secondaryIcon);
                    }

                    GUI.color = lowlightLabel ? Color.grey : Color.white;
                    Rect textRect = new Rect(valueRect.x + iconBlockWidth, valueRect.y, textWidth, valueRect.height);
                    Widgets.Label(textRect, text);

                    GUI.color = Color.white;
                    if (Mouse.IsOver(rect))
                    {
                        StatDef localStat = __instance.stat;
                        TooltipHandler.TipRegion(rect, new TipSignal(() => localStat.LabelCap + ": " + localStat.description, localStat.GetHashCode()));
                    }

                    if (Widgets.ButtonInvisible(rect))
                    {
                        clickedCallback?.Invoke();
                    }

                    if (Mouse.IsOver(rect))
                    {
                        mousedOverCallback?.Invoke();
                    }
                }
                finally
                {
                    GUI.color = prevColor;
                }
            }

            __result = rect.height;
            return false;
        }

        private static bool TryResolveIcons(StatDef stat, StatRequest req, out Texture2D primaryIcon, out Texture2D secondaryIcon)
        {
            primaryIcon = null;
            secondaryIcon = null;

            FourColorDamageType primary = FourColorDamageType.None;
            FourColorDamageType secondary = FourColorDamageType.None;

            if (stat == Defs.StatDefOf.LC_FourColor_ResistRed)
            {
                primary = FourColorDamageType.Red;
            }
            else if (stat == Defs.StatDefOf.LC_FourColor_ResistWhite)
            {
                primary = FourColorDamageType.White;
            }
            else if (stat == Defs.StatDefOf.LC_FourColor_ResistBlack)
            {
                primary = FourColorDamageType.Black;
            }
            else if (stat == Defs.StatDefOf.LC_FourColor_ResistPale)
            {
                primary = FourColorDamageType.Pale;
            }
            else if (stat == Defs.StatDefOf.LC_FourColor_DamageType || stat == Defs.StatDefOf.LC_FourColor_WeaponDamage)
            {
                if (!req.Empty && req.Def is ThingDef td && FourColorOverrides.TryGetWeaponProfile(td, out FourColorOverrides.ResolvedWeaponProfile wp))
                {
                    primary = wp.damageType;
                    secondary = wp.secondaryDamageType;
                }
            }
            else if (stat == Defs.StatDefOf.LC_FourColor_SkillDamage)
            {
                FourColorSkillDamageUtility.ResolveSkillIcons(req, out primary, out secondary);
            }

            primaryIcon = FourColorPopupTextures.GetIcon(primary);
            if (secondary != FourColorDamageType.None && secondary != primary)
            {
                secondaryIcon = FourColorPopupTextures.GetIcon(secondary);
            }

            if (primaryIcon == null && secondaryIcon != null)
            {
                primaryIcon = secondaryIcon;
                secondaryIcon = null;
            }

            return primaryIcon != null;
        }
    }
}
