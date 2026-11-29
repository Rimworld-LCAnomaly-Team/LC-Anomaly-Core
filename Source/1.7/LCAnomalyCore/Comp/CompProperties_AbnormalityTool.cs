using LCAnomalyCore.Comp.Pawns;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>工具型异想体通用组件配置。</summary>
    public class CompProperties_AbnormalityTool : CompProperties
    {
        public AbnormalityToolMode toolMode = AbnormalityToolMode.SingleUse;
        public ToolStudyMetric studyMetric = ToolStudyMetric.UseCount;

        public int useDurationTicks = 120;
        public int cooldownTicks = 0;

        public int continuousTickInterval = 60;
        public int maxContinuousDurationTicks = 0;
        public bool allowManualStopContinuous = true;
        /// <summary>持续使用时是否将殖民者实际收入内部封闭容器并从地图隐藏。</summary>
        public bool enclosesUserInside = false;
        public string stopGizmoLabelKey = "LC_Tool_StopGizmoLabel";
        public string stopGizmoDescKey = "LC_Tool_StopGizmoDesc";
        public float expGainPerContinuousSecond = 0f;

        public string useLabelKey = "LC_Tool_UseFloatMenu";
        public string useGizmoLabelKey = "LC_Tool_UseGizmoLabel";
        public string useGizmoDescKey = "LC_Tool_UseGizmoDesc";

        public HediffDef equipHediffDef;
        public string returnLabelKey = "LC_Tool_ReturnFloatMenu";
        public string returnGizmoLabelKey = "LC_Tool_ReturnGizmoLabel";
        public string returnGizmoDescKey = "LC_Tool_ReturnGizmoDesc";
        public int equipTickInterval = 60;

        [NoTranslate]
        public string emptyPlatformTexPath;

        [NoTranslate]
        public string useIconPath;

        /// <summary>离开收容平台后还原成的异想体蛋定义。</summary>
        public ThingDef eggDef;

        public SoundDef soundUsing;
        public SoundDef soundUsed;

        public EPawnStatus expStatusType = EPawnStatus.Prudence;
        public float expGainOnUse = 0f;

        public int minFortitudeLevel = 0;
        public int minPrudenceLevel = 0;
        public int minTemperanceLevel = 0;
        public int minJusticeLevel = 0;

        public CompProperties_AbnormalityTool()
        {
            compClass = typeof(CompAbnormalityTool);
        }
    }
}
