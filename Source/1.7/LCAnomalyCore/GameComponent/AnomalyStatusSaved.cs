using LCAnomalyCore.Buildings;
using LCAnomalyCore.Settings;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.GameComponent
{
    /// <summary>
    /// 异想体独立数据
    /// </summary>
    public struct AnomalyStatusSaved : IExposable
    {
        /// <summary>
        /// 已提取EGO武器数量
        /// </summary>
        public int ExtractedEgoWeaponAmount
        {
            get => extractedEgoWeaponAmount;
            set
            {
                if (value < 0)
                    return;

                extractedEgoWeaponAmount = value;
            }
        }

        private int extractedEgoWeaponAmount = 0;

        // 0 兼容没有镇压日期的旧存档，也允许第一天首次发奖。
        public int lastSuppressionDayPlusOne;

        /// <summary>
        /// 已提取EGO护甲数量
        /// </summary>
        public int ExtractedEgoArmorAmount
        {
            get => extractedEgoArmorAmount;
            set
            {
                if (value < 0)
                    return;

                extractedEgoArmorAmount = value;
            }
        }

        private int extractedEgoArmorAmount = 0;

        /// <summary>
        /// 已提取独立PeBox数量
        /// </summary>
        public int IndiPeBoxAmount
        {
            get => indiPeBoxAmount;
            set
            {
                if (value < 0)
                    return;

                indiPeBoxAmount = value;
            }
        }

        private int indiPeBoxAmount = 0;

        /// <summary>
        /// 研究进度
        /// </summary>
        public int StudyProgress
        {
            get => studyProgress;
            set
            {
                if (value < 0)
                    return;

                studyProgress = value;
            }
        }

        private int studyProgress = 0;

        /// <summary>初始化 <c>AnomalyStatusSaved</c> 类的新实例。</summary>
        public AnomalyStatusSaved(int extractedEgoWeaponAmount, int extractedEgoArmorAmount, int indiPeBoxAmount, int studyProgress)
        {
            ExtractedEgoWeaponAmount = extractedEgoWeaponAmount;
            ExtractedEgoArmorAmount = extractedEgoArmorAmount;
            IndiPeBoxAmount = indiPeBoxAmount;
            StudyProgress = studyProgress;
        }

        /// <summary>执行 <c>ExposeData</c> 定义的操作。</summary>
        public void ExposeData()
        {
            Scribe_Values.Look(ref lastSuppressionDayPlusOne, "lastSuppressionDayPlusOne");
            Scribe_Values.Look(ref extractedEgoWeaponAmount, "extractedEgoWeaponAmount", 0);
            Scribe_Values.Look(ref extractedEgoArmorAmount, "extractedEgoArmorAmount", 0);
            Scribe_Values.Look(ref indiPeBoxAmount, "indiPeBoxAmount", 0);
            Scribe_Values.Look(ref studyProgress, "studyProgress", 0);
        }
    }
}
