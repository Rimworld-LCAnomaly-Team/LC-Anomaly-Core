using System.Collections.Generic;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Util;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Misc
{
    /// <summary>四色伤害统一受击指示所需的图标、抗性词条与数字贴图缓存。</summary>
    [StaticConstructorOnStartup]
    internal static class FourColorPopupTextures
    {
        public static readonly Texture2D IconRed = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_DamageIcon_Red", reportFailure: false);
        public static readonly Texture2D IconWhite = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_DamageIcon_White", reportFailure: false);
        public static readonly Texture2D IconBlack = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_DamageIcon_Black", reportFailure: false);
        public static readonly Texture2D IconPale = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_DamageIcon_Pale", reportFailure: false);

        public static readonly Texture2D ResistImmune = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_Resist_Immune", reportFailure: false);
        public static readonly Texture2D ResistResist = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_Resist_Resist", reportFailure: false);
        public static readonly Texture2D ResistEndure = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_Resist_Endure", reportFailure: false);
        public static readonly Texture2D ResistWeak = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_Resist_Weak", reportFailure: false);
        public static readonly Texture2D ResistFatal = ContentFinder<Texture2D>.Get("Fleck/FourColor/LC_Resist_Fatal", reportFailure: false);

        public static readonly Texture2D DigitDot = ContentFinder<Texture2D>.Get("Fleck/FourColor/Digits/LC_Digit_Dot", reportFailure: false);
        private static readonly Texture2D[] Digits = BuildDigits();

        private static Texture2D[] BuildDigits()
        {
            var arr = new Texture2D[10];
            for (int i = 0; i < 10; i++)
            {
                arr[i] = ContentFinder<Texture2D>.Get($"Fleck/FourColor/Digits/LC_Digit_{i}", reportFailure: false);
            }
            return arr;
        }

        public static Texture2D GetIcon(FourColorDamageType damageType)
        {
            switch (damageType)
            {
                case FourColorDamageType.Red: return IconRed;
                case FourColorDamageType.White: return IconWhite;
                case FourColorDamageType.Black: return IconBlack;
                case FourColorDamageType.Pale: return IconPale;
                default: return null;
            }
        }

        public static Texture2D GetTierTexture(FourColorResistanceTier tier)
        {
            switch (tier)
            {
                case FourColorResistanceTier.Immune: return ResistImmune;
                case FourColorResistanceTier.Resist: return ResistResist;
                case FourColorResistanceTier.Endure: return ResistEndure;
                case FourColorResistanceTier.Weak: return ResistWeak;
                case FourColorResistanceTier.Fatal: return ResistFatal;
                default: return null;
            }
        }

        public static Texture2D GetDigitTexture(char ch)
        {
            if (ch == '.')
            {
                return DigitDot;
            }
            if (ch >= '0' && ch <= '9')
            {
                return Digits[ch - '0'];
            }
            return null;
        }
    }
}
