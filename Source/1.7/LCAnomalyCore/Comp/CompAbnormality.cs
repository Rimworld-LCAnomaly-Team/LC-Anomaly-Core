using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Interface;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using System;
using System.Collections.Generic;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>
    /// LC基础实体Comp
    /// </summary>
    public class CompAbnormality : ThingComp
    {
        #region 事件与平台扩展

        /// <summary>任意标准异想体开始工作/研究时触发（供妖精盛宴等跨异想体规则监听）。</summary>
        public static event Action<Pawn, CompAbnormality> OnAnyAbnormalityStudyStarted;

        /// <summary>任意标准异想体完成一次工作/研究结算时触发（供狂徒笔记等跨异想体规则监听）。</summary>
        public static event Action<Pawn, CompAbnormality, LC_StudyResult> OnAnyAbnormalityStudyCompleted;

        /// <summary>任意异想体突破收容时触发（供小红帽雇佣兵、黑森林三鸟联动等监听）。</summary>
        public static event Action<CompAbnormality> OnAnyAbnormalityEscaped;

        #endregion 事件与平台扩展

        #region 变量

        /// <summary>
        /// CompProperties
        /// </summary>
        public CompProperties_Abnormality Props => (CompProperties_Abnormality)props;

        /// <summary>
        /// 研究阶段解锁
        /// </summary>
        public CompAbnormalityStudyUnlocks StudyUnlocksComp
        {
            get
            {
                if (studyUnlocksComp == null)
                    return studyUnlocksComp = parent.GetComp<CompAbnormalityStudyUnlocks>();
                else
                    return studyUnlocksComp;
            }
        }

        /// <summary>表示 <c>studyUnlocksComp</c>。</summary>
        protected CompAbnormalityStudyUnlocks studyUnlocksComp;

        /// <summary>表示 <c>AbnormalityCategory</c>。</summary>
        public AbnormalityCategoryDef AbnormalityCategory
        {
            get
            {
                AbnormalityCategoryDef category = parent.def.GetModExtension<ModExtension_AbnormalityCategory>()?.abnormalityCategoryDef;
                if (category != null)
                {
                    return category;
                }

                return DefDatabase<AbnormalityCodexEntryDef>.GetNamedSilentFail(parent.def.defName)?.category;
            }
        }

        /// <summary>
        /// 研究组件
        /// </summary>
        public CompAbnormalityStudiable StudiableComp
        {
            get
            {
                if (studiableComp == null)
                    return studiableComp = parent.GetComp<CompAbnormalityStudiable>();
                else
                    return studiableComp;
            }
        }

        /// <summary>表示 <c>studiableComp</c>。</summary>
        protected CompAbnormalityStudiable studiableComp;

        /// <summary>
        /// 首饰组件
        /// </summary>
        public CompAccessoryable AccessoryableComp
        {
            get
            {
                if (accessoryableComp == null)
                    return accessoryableComp = parent.GetComp<CompAccessoryable>();
                else
                    return accessoryableComp;
            }
        }

        /// <summary>表示 <c>accessoryableComp</c>。</summary>
        protected CompAccessoryable accessoryableComp;

        /// <summary>
        /// PeBox组件
        /// </summary>
        public CompPeBoxProduce PeBoxComp
        {
            get
            {
                if (peBoxComp == null)
                    return peBoxComp = parent.GetComp<CompPeBoxProduce>();
                else
                    return peBoxComp;
            }
        }

        /// <summary>表示 <c>peBoxComp</c>。</summary>
        protected CompPeBoxProduce peBoxComp;

        /// <summary>
        /// 收容控制组件
        /// </summary>
        public CompAbnormalityHoldingPlatformTarget HoldingPlaformTargetComp
        {
            get
            {
                if (holdingPlatformTargetComp == null)
                    return holdingPlatformTargetComp = parent.GetComp<CompAbnormalityHoldingPlatformTarget>();
                else
                    return holdingPlatformTargetComp;
            }
        }

        /// <summary>表示 <c>holdingPlatformTargetComp</c>。</summary>
        protected CompAbnormalityHoldingPlatformTarget holdingPlatformTargetComp;

        /// <summary>
        /// XML引用：逆卡巴拉计数器最大值
        /// </summary>
        public int QliphothCountMax => Props.qliphothCountMax;

        /// <summary>
        /// 逆卡巴拉机制是否启用
        /// </summary>
        public bool QliphothEnabled => QliphothCountMax > 0;

        /// <summary>
        /// XML引用：警报点数
        /// </summary>
        public int WarningPoints
        {
            get
            {
                //强制不提供警报点数就返回0
                if (!Props.ifProvideWarningPoints)
                {
                    //Log.Message($"警报点数：{parent.def.label.Translate()}不提供警报点数");
                    return 0;
                }

                //如果警报点数大于0就返回警报点数，否则返回等级对应的点数
                if (Props.customWarningPoints > 0)
                {
                    //Log.Message($"警报点数：{parent.def.label.Translate()}提供自定义警报点数{Props.customWarningPoints}点");
                    return Props.customWarningPoints;
                }
                else
                {
                    string categoryDefName = AbnormalityCategory?.defName;
                    if (categoryDefName.NullOrEmpty())
                    {
                        Log.WarningOnce($"LC anomaly {parent.def.defName} has no abnormality category; warning points default to 0.", parent.def.shortHash);
                        return 0;
                    }

                    var points = MusicUtils.LevelTag2Points(categoryDefName);
                    //Log.Message($"警报点数：{parent.def.label.Translate()}提供根据等级的警报点数{points}点");

                    return points;
                }
            }
        }

        /// <summary>
        /// 逆卡巴拉计数器当前值
        /// </summary>
        public int QliphothCountCurrent
        {
            get
            {
                //无逆卡巴拉值的情况下只会返回-1
                if (!QliphothEnabled)
                    return -1;

                return qliphothCountCurrent;
            }
            set
            {
                //无逆卡巴拉值的情况下修改无效
                if (!QliphothEnabled)
                    return;

                //值相同则修改无效
                if (qliphothCountCurrent == value)
                    return;

                //小于0强制归零，大于最大值时若当前值已经异常就强制归最大，其他情况正常变化
                if (value <= 0)
                {
                    qliphothCountCurrent = 0;
                    //Log.Message($"逆卡巴拉计数：{parent.def.defName} 的逆卡巴拉计数器变化，变为：0");
                    QliphothMeltdown();
                }
                else if (value > Props.qliphothCountMax)
                {
                    qliphothCountCurrent = Props.qliphothCountMax;
                }
                else
                {
                    qliphothCountCurrent = value;
                    //Log.Message($"逆卡巴拉计数：{parent.def.defName} 的逆卡巴拉计数器变化，变为：{QliphothCountCurrent}");
                }
            }
        }

        private int qliphothCountCurrent;

        /// <summary>
        /// 是否已出逃
        /// </summary>
        public bool Escaped => escaped;

        /// <summary>授权外出期间保留终端绑定，收容室本身仍须完整。</summary>
        public virtual bool OnContainmentExcursion => false;

        /// <summary>不自动锁定的出逃目标仍可通过手动攻击指令选取。</summary>
        public virtual bool SuppressAutoTarget => false;
        public virtual bool HideBreachOverlay => false;
        public virtual bool ReplacesStandardWork => false;
        public virtual string StudyRestrictionFor(Pawn pawn) => null;
        public virtual string WorkLabel(EAnomalyWorkType type) => null;

        /// <summary>表示 <c>escaped</c>。</summary>
        protected bool escaped = false;

        /// <summary>若为 true，该异想体死亡或退出战斗时不再化成蛋（用于废弃支部等一次性野生出逃体）。</summary>
        public bool suppressEggOnDeath = false;

        /// <summary>直接将异想体标记为游荡出逃状态而不触发基地警报信封与警报等级加成。</summary>
        public void MarkRoamingWithoutAlert()
        {
            escaped = true;
        }

        /// <summary>表示 <c>PeBoxProducedTemp</c>。</summary>
        protected int PeBoxProducedTemp = 0;
        /// <summary>表示 <c>NeBoxProducedTemp</c>。</summary>
        protected int NeBoxProducedTemp = 0;

        #endregion 变量

        #region 触发事件

        /// <summary>
        /// PostPostMake初始化
        /// </summary>
        public override void PostPostMake()
        {
            base.PostPostMake();

            //初始化逆卡巴拉计数
            QliphothCountCurrent = Props.qliphothCountMax;
        }

        /// <summary>
        /// 逃脱收容后执行的操作
        /// </summary>
        public virtual void Notify_Escaped()
        {
            //避免重复出逃
            if (escaped)
                return;
            else
                escaped = true;

            //如果出逃提醒就弹出逃信封和计算警报点数
            if (Props.shouldNotifyWhenEscape)
            {
                SendEscapeLetter();

                //如果未启用警报系统，就不更新警报点数
                if (Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarning)
                {
                    if (Components.LC != null)
                    {
                        Components.LC.CurWarningPoints += WarningPoints;
                    }
                    else
                    {
                        Log.Warning("GameComponent_LC is null");
                    }
                }
            }

            OnAnyAbnormalityEscaped?.Invoke(this);
        }

        /// <summary>子类可替换出逃说明，警报积分与跨实体通知仍由基类统一派发。</summary>
        protected virtual void SendEscapeLetter()
        {
            string entityLabel = parent?.LabelCap ?? "???";
            Find.LetterStack.ReceiveLetter("LC_AbnormalityEscapedLabel".Translate(),
                "LC_AbnormalityEscapedText".Translate(entityLabel), LetterDefOf.ThreatBig, parent);
        }

        private bool resolvingInterruptedStudy;
        private Pawn interruptedStudier;

        // 结算可能导致出逃、员工倒地或进入容器。Toil.Cleanup 尚未释放当前任务，
        // 在其回调内执行这些操作会再次清理同一个任务。先解锁房门，由异想体接管结算。
        internal void QueueInterruptedStudy(Pawn studier)
        {
            if (parent.Spawned && !parent.Destroyed) interruptedStudier = studier;
        }

        public override void CompTick()
        {
            base.CompTick();
            ResolveInterruptedStudy();
        }

        private void ResolveInterruptedStudy()
        {
            if (interruptedStudier == null) return;
            Pawn previous = interruptedStudier;
            interruptedStudier = null;
            Notify_Studied(previous, interrupted: true);
        }
        internal int CurrentWorkPe => PeBoxProducedTemp;
        internal int CurrentWorkNe => NeBoxProducedTemp;

        /// <summary>中断时保留已发生的工作收益与风险，不计入完成次数或熔毁进度。</summary>
        public virtual void Notify_Studied(Pawn studier, bool interrupted = false)
        {
            resolvingInterruptedStudy = interrupted;
            try
            {
                if (PeBoxComp == null) return;

                LC_StudyResult result;
                if (PeBoxProducedTemp > PeBoxComp.Props.amountProdueRangeNormal.max)
                {
                    result = LC_StudyResult.Good;
                    StudyEvent_Good(studier);
                }
                else if (PeBoxProducedTemp < PeBoxComp.Props.amountProdueRangeNormal.min)
                {
                    result = LC_StudyResult.Bad;
                    StudyEvent_Bad(studier);
                }
                else
                {
                    result = LC_StudyResult.Normal;
                    StudyEvent_Normal(studier);
                }
                if (!interrupted) HoldingPlaformTargetComp?.BoundTerminal?.Notify_StudyFinished(result);
            }
            finally
            {
                resolvingInterruptedStudy = false;
                PeBoxProducedTemp = 0;
                NeBoxProducedTemp = 0;
            }
        }

        /// <summary>
        /// 正在被研究时执行的操作
        /// </summary>
        public virtual void Notify_Studying(Pawn studier)
        {
        }

        /// <summary>开始对当前收容异想体进行工作/研究时调用。</summary>
        public virtual void Notify_StudyStart(Pawn studier)
        {
            ResolveInterruptedStudy();
            OnAnyAbnormalityStudyStarted?.Invoke(studier, this);
        }

        /// <summary>执行 <c>Notify_StudyInterval</c> 定义的操作。</summary>
        public virtual bool Notify_StudyInterval(CompPawnStatus studier, EAnomalyWorkType workType)
        {
            StudierExpCalculate(studier, workType);

            float rate = StudySuccessRateCalculate(studier, workType);
            if (Rand.Chance(rate))
            {
                LogUtil.Message($"Study success，final success rate：{rate}");
                PeBoxProducedTemp++;
                return true;
            }
            else
            {
                LogUtil.Warning($"Study failure，final success rate：{rate}");
                NeBoxProducedTemp++;
                return false;
            }
        }

        /// <summary>
        /// 绑到收容平台上的操作
        /// </summary>
        public virtual void Notify_Holded()
        {
        }

        /// <summary>使用独立结果规则的异想体可覆盖默认的良好加一、差评减一。</summary>
        protected virtual bool UseDefaultStudyCounter => true;

        /// <summary>
        /// 研究质量：优秀
        /// </summary>
        /// <param name="studier">研究者</param>
        protected virtual void StudyEvent_Good(Pawn studier)
        {
            int peBoxAmount = PeBoxProducedTemp;
            if (peBoxAmount > 0 && Rand.Chance(DepartmentCoreUtility.GetBonusPeBoxChance(studier)))
            {
                peBoxAmount++;
            }

            PeBoxComp?.CheckSpawnPeBox(studier, peBoxAmount);
            StudyUtil.DoStudyResultEffect(studier, (Pawn)parent, LC_StudyResult.Good);
            AccessoryableComp?.CheckGiveAccessory(studier);

            if (UseDefaultStudyCounter) QliphothCountCurrent++;
            if (!resolvingInterruptedStudy) OnAnyAbnormalityStudyCompleted?.Invoke(studier, this, LC_StudyResult.Good);
        }

        /// <summary>
        /// 研究质量：良好
        /// </summary>
        /// <param name="studier">研究者</param>
        protected virtual void StudyEvent_Normal(Pawn studier)
        {
            int peBoxAmount = PeBoxProducedTemp;
            if (peBoxAmount > 0 && Rand.Chance(DepartmentCoreUtility.GetBonusPeBoxChance(studier)))
            {
                peBoxAmount++;
            }

            PeBoxComp?.CheckSpawnPeBox(studier, peBoxAmount);
            StudyUtil.DoStudyResultEffect(studier, (Pawn)parent, LC_StudyResult.Normal);
            AccessoryableComp?.CheckGiveAccessory(studier);
            if (!resolvingInterruptedStudy) OnAnyAbnormalityStudyCompleted?.Invoke(studier, this, LC_StudyResult.Normal);
        }

        /// <summary>
        /// 研究质量：差
        /// </summary>
        /// <param name="studier">研究者</param>
        protected virtual void StudyEvent_Bad(Pawn studier)
        {
            PeBoxComp?.CheckSpawnPeBox(studier, PeBoxProducedTemp);
            StudyUtil.DoStudyResultEffect(studier, (Pawn)parent, LC_StudyResult.Bad);
            AccessoryableComp?.CheckGiveAccessory(studier);

            if (UseDefaultStudyCounter) QliphothCountCurrent--;
            if (!resolvingInterruptedStudy) OnAnyAbnormalityStudyCompleted?.Invoke(studier, this, LC_StudyResult.Bad);
        }

        /// <summary>
        /// 逆卡巴拉熔毁事件
        /// </summary>
        protected virtual void QliphothMeltdown()
        {
            //Log.Message($"收容：{parent.def.label.Translate()} 的收容单元发生了熔毁");
            HoldingPlaformTargetComp.Escape();
        }

        #endregion 触发事件

        #region 生命周期

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!parent.Position.Fogged(parent.Map)) AbnormalityUtility.Discover(parent.def);
        }

        /// <summary>
        /// 我不知道这是什么，好像和数据保存有关
        /// </summary>
        public override void PostExposeData()
        {
            Scribe_Values.Look(ref escaped, "escaped", defaultValue: false);
            Scribe_Values.Look(ref suppressEggOnDeath, "suppressEggOnDeath", defaultValue: false);
            Scribe_Values.Look(ref qliphothCountCurrent, "qliphothCountCurrent", defaultValue: QliphothCountMax);

            Scribe_Values.Look(ref PeBoxProducedTemp, "PeBoxProducedTemp");
            Scribe_Values.Look(ref NeBoxProducedTemp, "NeBoxProducedTemp");
            Scribe_References.Look(ref interruptedStudier, "lcInterruptedStudier");
        }

        #endregion 生命周期

        #region 工具功能

        /// <summary>指示该异想体当前是否允许常规研究作业（例如冰雪女皇封冻员工期间禁止常规研究并提示决斗救援）。</summary>
        public virtual bool CanBeStudiedNow(out string blockReason)
        {
            blockReason = null;
            return true;
        }

        /// <summary>
        /// 获取研究成功率
        /// </summary>
        /// <param name="studier">研究者</param>
        /// <param name="workType">工作类型</param>
        /// <returns>研究成功率</returns>
        protected virtual float StudySuccessRateCalculate(CompPawnStatus studier, EAnomalyWorkType workType)
        {
            //默认基本成功率为 每点正义值x0.2%
            float baseRate = studier != null ? studier.GetStudyStatus(EPawnStatus.Justice) * 0.002f : 0f;
            //观察等级解锁的成功率
            float unlockRate = StudiableComp?.GetWorkSuccessRateOffset() ?? 0f;
            //情报部员工额外成功率加成
            Pawn studierPawn = studier?.parent as Pawn;
            float deptBonus = DepartmentCoreUtility.GetStudySuccessRateBonus(studierPawn);
            //状态 Hediff 研究工作成功率修正（如癫狂研究员的笔记）
            float modifierBonus = ModExtensions.EgoGiftBonus.Total(studierPawn, true, parent?.def) * .01f;
            List<Hediff> hediffs = studierPawn?.health?.hediffSet?.hediffs;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (!(hediffs[i] is HediffWithComps hwc) || hwc.comps == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < hwc.comps.Count; j++)
                    {
                        if (hwc.comps[j] is ILCPawnStudyModifier modifier)
                        {
                            modifierBonus += modifier.GetStudySuccessRateBonus(studierPawn, this, workType);
                        }
                    }
                }
            }

            return baseRate + unlockRate + deptBonus + modifierBonus;
        }

        /// <summary>
        /// 工作后的数值经验增长
        /// </summary>
        /// <param name="studier"></param>
        /// <param name="workType"></param>
        protected virtual void StudierExpCalculate(CompPawnStatus studier, EAnomalyWorkType workType)
        {
            string abnormalityCategory = AbnormalityCategory?.defName;
            if (!string.IsNullOrEmpty(abnormalityCategory))
            {
                float value = StudyUtil.GetPawnStatusIncreaseValue(studier, workType, abnormalityCategory);
                value *= 0.05f * DepartmentCoreUtility.GetExpGainMultiplier(studier?.parent as Pawn);

                switch (workType)
                {
                    case EAnomalyWorkType.Instinct:
                        studier.GetPawnStatusLevel(EPawnStatus.Fortitude).Exp += value;
                        break;
                    case EAnomalyWorkType.Attachment:
                        studier.GetPawnStatusLevel(EPawnStatus.Temperance).Exp += value;
                        break;
                    case EAnomalyWorkType.Insight:
                        studier.GetPawnStatusLevel(EPawnStatus.Prudence).Exp += value;
                        break;
                    case EAnomalyWorkType.Repression:
                        studier.GetPawnStatusLevel(EPawnStatus.Justice).Exp += value;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException("Unknown EAnomalyWorkType");
                }
            }
            else
            {
                LogUtil.Warning("CompAbnormality.StudierExpCalculate:::abnormalityCategory is null!");
            }
        }

        /// <summary>
        /// 检查研究者研究成功率百分比
        /// </summary>
        /// <param name="studier">研究者</param>
        /// <param name="workType">工作类型</param>
        /// <returns></returns>
        public virtual float CheckStudierSkillRequire(CompPawnStatus studier, EAnomalyWorkType workType)
        {
            return StudySuccessRateCalculate(studier, workType);
        }

        /// <summary>
        /// Debug：调试用逆卡巴拉强制熔毁
        /// </summary>
        protected void ForceQliphothMeltdown()
        {
            QliphothCountCurrent = 0;
        }

        #endregion 工具功能

        #region UI

        /// <summary>供收容平台转发展示的异想体专属 Gizmo（如魔弹射手请求射击、雪皇后决斗救援）。</summary>
        public virtual IEnumerable<Verse.Gizmo> GetPlatformGizmos()
        {
            yield break;
        }

        /// <summary>供收容平台转发的异想体专属右键交互菜单（如韦尔奇牌汽水机直接饮用汽水）。</summary>
        public virtual IEnumerable<FloatMenuOption> GetPlatformFloatMenuOptions(Pawn selPawn)
        {
            yield break;
        }

        /// <summary>供收容平台附加展示的异想体状态检查文本。</summary>
        public virtual string GetPlatformInspectString() => null;

        /// <summary>
        /// Gizmos
        /// </summary>
        /// <returns></returns>
        public override IEnumerable<Verse.Gizmo> CompGetGizmosExtra()
        {
            foreach (Verse.Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }

            if (HoldingPlaformTargetComp == null || !HoldingPlaformTargetComp.CurrentlyHeld)
            {
                yield return Util.Gizmos.Get_EntityCodex(parent);
            }

            if (DebugSettings.ShowDevGizmos)
            {
                yield return new Command_Action
                {
                    defaultLabel = "kill",
                    action = delegate
                    {
                        parent.Kill(null);
                    }
                };

                //逆卡巴拉值有效情况
                if (QliphothEnabled)
                {
                    yield return new Command_Action
                    {
                        defaultLabel = "Force Meltdown",
                        action = delegate
                        {
                            LogUtil.Warning($"Dev：{parent.def.label.Translate()} 的收容单元发生了强制熔毁");
                            ForceQliphothMeltdown();
                        }
                    };

                    yield return new Command_Action
                    {
                        defaultLabel = "QliphothCount +1",
                        action = delegate
                        {
                            LogUtil.Warning($"Dev：{parent.def.label.Translate()} 的逆卡巴拉计数器上升了1点");
                            QliphothCountCurrent++;
                        }
                    };

                    yield return new Command_Action
                    {
                        defaultLabel = "QliphothCount -1",
                        action = delegate
                        {
                            LogUtil.Warning($"Dev：{parent.def.label.Translate()} 的逆卡巴拉计数器下降了1点");
                            QliphothCountCurrent--;
                        }
                    };
                }

                //yield return new Command_Action
                //{
                //    defaultLabel = "show text",
                //    action = delegate
                //    {
                //        Log.Warning($"Dev：Show screen text");
                //        LCCanvasSingleton.Instance.ShowText("s2as2s3sss32321ssssssssss1231ssssssssss1231sssssssssss");
                //    }
                //};
            }
        }

        #endregion UI
    }
}
