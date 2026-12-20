using LCAnomalyCore.Settings;
using LCAnomalyCore.Singleton;
using RimWorld;
using System.ComponentModel;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>
    /// 音乐工具
    /// </summary>
    public static class MusicUtils
    {
        private static int WarningTier(int points) => points >= 80 ? 3 : points >= 50 ? 2 : points >= 10 ? 1 : 0;

        // 视觉提示只在警报升级时触发，和当前曲目、音乐设置无关。
        internal static void ShowEscalation(int previous, int current)
        {
            int tier = WarningTier(current);
            if (tier > WarningTier(previous) && Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarningOverlay)
                LCCanvasSingleton.Instance.ShowWarningUI((EWarningLevel)(tier - 1));
        }

        /// <summary>执行 <c>PlayMusic_LC</c> 定义的操作。</summary>
        public static void PlayMusic_LC(int points)
        {
            //如果未启用警报音乐，就不播放音乐
            if (!Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarningMusic)
                return;

            MusicManagerPlay musicManager = Find.MusicManagerPlay;

            int tier = WarningTier(points);
            if (tier == 3)
            {
                if (musicManager.CurrentSong != Defs.SongDefOf.ThirdWarning)
                {
                    LogUtil.Warning("WaringMusic：Play tier3 music");
                    musicManager.ForcePlaySong(Defs.SongDefOf.ThirdWarning, false);
                }
                return;
            }

            if (tier == 2)
            {
                if (musicManager.CurrentSong != Defs.SongDefOf.SecondWarning)
                {
                    //播放比自己高的警报后，不会向下自动递减警报音乐
                    if (musicManager.CurrentSong == Defs.SongDefOf.ThirdWarning)
                        return;

                    LogUtil.Warning("WaringMusic：Play tier2 music");
                    musicManager.ForcePlaySong(Defs.SongDefOf.SecondWarning, false);
                }

                return;
            }

            if (tier == 1)
            {
                if (musicManager.CurrentSong != Defs.SongDefOf.FirstWarning)
                {
                    //播放比自己高的警报后，不会向下自动递减警报音乐
                    if (musicManager.CurrentSong == Defs.SongDefOf.ThirdWarning || musicManager.CurrentSong == Defs.SongDefOf.SecondWarning)
                        return;

                    LogUtil.Warning("WaringMusic：Play tier1 music");
                    musicManager.ForcePlaySong(Defs.SongDefOf.FirstWarning, false);
                }

                return;
            }

            //警报点数小于10时，重置音乐
            if (musicManager.CurrentSong == Defs.SongDefOf.FirstWarning
                || musicManager.CurrentSong == Defs.SongDefOf.SecondWarning
                || musicManager.CurrentSong == Defs.SongDefOf.ThirdWarning)
            {
                LogUtil.Warning("WaringMusic：Reset");
                musicManager.StartNewSong();
            }
        }

        /// <summary>执行 <c>LevelTag2Points</c> 定义的操作。</summary>
        public static int LevelTag2Points(string tag)
        {
            switch (tag)
            {
                case "ZAYIN":
                    return 5;

                case "TETH":
                    return 20;

                case "HE":
                    return 40;

                case "WAW":
                    return 60;

                case "ALEPH":
                    return 75;

                default:
                    throw new InvalidEnumArgumentException($"未知的异想体等级：{tag}");
            }
        }

        /// <summary>表示 <c>EWarningLevel</c> 类型。</summary>
        public enum EWarningLevel
        {
            /// <summary>表示 <c>First</c>。</summary>
            First,
            /// <summary>表示 <c>Second</c>。</summary>
            Second,
            /// <summary>表示 <c>Third</c>。</summary>
            Third
        }
    }
}
