using LCAnomalyCore.Defs;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Util;
using RimWorld;
using System;
using System.Collections.Generic;
using Verse;

namespace LCAnomalyCore.Comp
{
    /// <summary>表示 <c>CompEgoExtractable</c> 类型。</summary>
    public class CompEgoExtractable : ThingComp
    {
        /// <summary>任意异想体成功提取 E.G.O 时触发。</summary>
        public static event Action<CompEgoExtractable, EGO_TYPE, ThingDef> OnAnyEgoExtracted;
        #region 字段

        /// <summary>
        /// CompProperties
        /// </summary>
        public CompProperties_EgoExtractable Props => (CompProperties_EgoExtractable)props;

        /// <summary>
        /// CompEntity
        /// </summary>
        public CompAbnormality EntityComp => parent.GetComp<CompAbnormality>();

        /// <summary>
        /// 提取所需PeBox的Def
        /// </summary>
        protected CompPeBoxProduce PeBoxComp => parent.GetComp<CompPeBoxProduce>();

        /// <summary>
        /// CompHoldingPlatformTarget
        /// </summary>
        protected CompAbnormalityHoldingPlatformTarget HoldingTargetComp => parent.GetComp<CompAbnormalityHoldingPlatformTarget>();

        /// <summary>获取 <c>component</c>。</summary>
        protected GameComponent_LC component => Current.Game.GetComponent<GameComponent_LC>();

        /// <summary>
        /// 当前已被提取的EGO武器数量
        /// </summary>
        public int CurAmountWeapon
        {
            get
            {
                component.TryGetAnomalyStatusSaved(parent.def, out AnomalyStatusSaved saved);
                return saved.ExtractedEgoWeaponAmount;
            }
            set
            {
                component.TryGetAnomalyStatusSaved(parent.def, out AnomalyStatusSaved saved);
                saved.ExtractedEgoWeaponAmount = value;
                component.AnomalyStatusSavedDict[parent.def] = saved;
            }
        }

        /// <summary>
        /// 当前已被提取的EGO护甲数量
        /// </summary>
        public int CurAmountArmor
        {
            get
            {
                component.TryGetAnomalyStatusSaved(parent.def, out AnomalyStatusSaved saved);
                return saved.ExtractedEgoArmorAmount;
            }
            set
            {
                component.TryGetAnomalyStatusSaved(parent.def, out AnomalyStatusSaved saved);
                saved.ExtractedEgoArmorAmount = value;
                component.AnomalyStatusSavedDict[parent.def] = saved;
            }
        }

        #endregion 字段

        #region 工具方法

        /// <summary>
        /// EGO提取的PeBox消耗
        /// </summary>
        /// <returns></returns>
        protected virtual bool ConsumePebox(EGO_TYPE type)
        {
            //如果没有PeBoxComp，就不能提取
            if (PeBoxComp == null)
            {
                //Log.Warning($"提取EGO：{parent.def.label.Translate()}没有PeBoxComp，无法提取");
                return false;
            }

            //如果PeBoxComp没有PeBoxDef，就不能提取
            var peBoxDef = PeBoxComp.Props.peBoxDef;
            if (peBoxDef == null)
            {
                //Log.Warning($"提取EGO：{PeBoxComp.ToString()}没有PeBoxDef，无法提取");
                return false;
            }

            //消耗独立PeBox（含研发部核心折扣）
            int delta = GetExtractPeBoxCost(type);
            if (delta <= PeBoxComp.CurAmountIndiPebox)
            {
                PeBoxComp.CurAmountIndiPebox -= delta;
                return true;
            }
            else
            {
                //Log.Warning($"提取EGO：{parent.Label.Translate()}的独立pebox数量不足，无法提取");
                return false;
            }
        }

        /// <summary>
        /// 获取考虑研发部核心折扣后的当前 E.G.O 提取 PE-Box 消耗。
        /// </summary>
        public virtual int GetExtractPeBoxCost(EGO_TYPE type)
        {
            int baseCost = type == EGO_TYPE.Weapon ? Props.weaponExtractedNeed : Props.armorExtractedNeed;
            return DepartmentCoreUtility.ApplyEgoExtractionCost(baseCost, parent?.MapHeld);
        }

        /// <summary>
        /// 获取考虑惩戒部核心加成后的当前 E.G.O 最大提取上限。
        /// </summary>
        public virtual int GetMaxExtractAmount(EGO_TYPE type)
        {
            int baseMax = type == EGO_TYPE.Weapon ? Props.amountMaxWeapon : Props.amountMaxArmor;
            if (baseMax <= 0 || (type == EGO_TYPE.Weapon && Props.weaponSuppressionOnly))
            {
                return baseMax;
            }

            return baseMax + DepartmentCoreUtility.GetEgoExtractionCapBonus(parent?.MapHeld);
        }

        private bool AvailableForExtraction(EGO_TYPE type) => type switch
        {
            EGO_TYPE.Weapon => Props.weaponExtracted != null && !Props.weaponSuppressionOnly,
            EGO_TYPE.Armor => Props.armorExtracted != null,
            _ => false
        };

        /// <summary>仅由真实镇压回调调用。按全局游戏日计数，落地成功才消耗次数。</summary>
        public bool TryGrantSuppressionWeapon(Map map, IntVec3 cell)
        {
            if (!Props.weaponSuppressionOnly || Props.weaponExtracted == null ||
                map == null || !cell.InBounds(map) || !EntityComp.Escaped) return false;
            component.TryGetAnomalyStatusSaved(parent.def, out var saved);
            int day = GenTicks.TicksGame / GenDate.TicksPerDay + 1;
            if (saved.lastSuppressionDayPlusOne == day ||
                saved.ExtractedEgoWeaponAmount >= Props.amountMaxWeapon) return false;

            Thing gift = ThingMaker.MakeThing(Props.weaponExtracted);
            if (gift == null || !GenPlace.TryPlaceThing(gift, cell, map, ThingPlaceMode.Near) || !gift.Spawned)
                return false;
            saved.lastSuppressionDayPlusOne = day;
            saved.ExtractedEgoWeaponAmount++;
            component.AnomalyStatusSavedDict[parent.def] = saved;
            OnAnyEgoExtracted?.Invoke(this, EGO_TYPE.Weapon, Props.weaponExtracted);
            Messages.Message("EGOExtractSucceedText".Translate() + gift.LabelCap, gift,
                MessageTypeDefOf.TaskCompletion, false);
            return true;
        }

        /// <summary>
        /// EGO提取检查
        /// </summary>
        /// <param name="type">EGO类型</param>
        /// <returns></returns>
        protected virtual bool CheckIfExtractEGO(EGO_TYPE type)
        {
            return AvailableForExtraction(type) && !HasReachedMaxExtractAmount(type) && PeBoxComp?.Props.peBoxDef != null
                && PeBoxComp.CurAmountIndiPebox >= GetExtractPeBoxCost(type);
        }

        /// <summary>
        /// 提取EGO
        /// </summary>
        /// <param name="type">EGO类型</param>
        protected virtual void ExtractEGO(EGO_TYPE type)
        {
            if (!CheckIfExtractEGO(type))
            {
                Messages.Message("EGOExtractFailedByPeBoxConsumeText".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            Map map = parent.MapHeld;
            ThingDef ego = type == EGO_TYPE.Weapon ? Props.weaponExtracted : Props.armorExtracted;
            if (map == null || ego == null || !parent.PositionHeld.InBounds(map))
            {
                Messages.Message("LC_Ego_PlacementFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            // E.G.O 单件不可堆叠。落地后再扣款，如果放置回调改变了余额则回收本次生成的装备。
            Thing thing = ThingMaker.MakeThing(ego);
            if (thing == null || !GenPlace.TryPlaceThing(thing, parent.PositionHeld, map, ThingPlaceMode.Near)
                || !thing.Spawned)
            {
                Messages.Message("LC_Ego_PlacementFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (HasReachedMaxExtractAmount(type) || !ConsumePebox(type))
            {
                thing.Destroy();
                Messages.Message("EGOExtractFailedByPeBoxConsumeText".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            if (type == EGO_TYPE.Weapon) CurAmountWeapon++;
            else CurAmountArmor++;
            OnAnyEgoExtracted?.Invoke(this, type, ego);
            Messages.Message("EGOExtractSucceedText".Translate() + thing.LabelCap, MessageTypeDefOf.TaskCompletion, false);
        }

        /// <summary>
        /// EGO提取是否已解锁
        /// </summary>
        /// <returns></returns>
        protected virtual bool CheckIfEGOExtractUnlocked()
        {
            //没有收容和研究组件固定不允许提取
            if (HoldingTargetComp == null || EntityComp?.StudyUnlocksComp == null)
                return false;

            //逃离中不允许提取
            if (HoldingTargetComp.isEscaping)
                return false;

            // 保留原有虚方法作为总开关。单项缺失或仅镇压掉落时，不提前开放提取。
            return CanShowExtraction(EGO_TYPE.Weapon) || CanShowExtraction(EGO_TYPE.Armor);
        }

        private bool CanShowExtraction(EGO_TYPE type)
        {
            if (!AvailableForExtraction(type)) return false;
            int required = type == EGO_TYPE.Weapon ? Props.WeaponUnlockLevel : Props.ArmorUnlockLevel;
            return EntityComp.StudyUnlocksComp.Progress >= required;
        }

        private void TryExtractFromCommand(EGO_TYPE type)
        {
            // 命令可能在出逃、换绑或读档前生成。执行时再核实收容状态和该项的观察等级。
            if (parent.Destroyed || HoldingTargetComp?.CurrentlyHeld != true ||
                !CheckIfEGOExtractUnlocked() || !CanShowExtraction(type)) return;
            ExtractEGO(type);
        }

        /// <summary>
        /// E.G.O是否已经达到提取最大量
        /// </summary>
        /// <param name="type">类型</param>
        /// <returns></returns>
        protected virtual bool HasReachedMaxExtractAmount(EGO_TYPE type)
        {
            switch (type)
            {
                case EGO_TYPE.Weapon:
                    return CurAmountWeapon >= GetMaxExtractAmount(EGO_TYPE.Weapon);

                case EGO_TYPE.Armor:
                    return CurAmountArmor >= GetMaxExtractAmount(EGO_TYPE.Armor);

                default:
                    //Log.Error("提取EGO:EGO类型不存在");
                    return true;
            }
        }

        #endregion 工具方法

        #region UI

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

            //在收容单元（平台或房间终端）内才能提取
            if (HoldingTargetComp != null && HoldingTargetComp.CurrentlyHeld)
            {
                //科技研究完成后才能提取
                if (CheckIfEGOExtractUnlocked())
                {
                    component.TryGetAnomalyStatusSaved(parent.def, out AnomalyStatusSaved saved);
                    int maxWeapon = GetMaxExtractAmount(EGO_TYPE.Weapon);
                    int weaponCost = GetExtractPeBoxCost(EGO_TYPE.Weapon);
                    int maxArmor = GetMaxExtractAmount(EGO_TYPE.Armor);
                    int armorCost = GetExtractPeBoxCost(EGO_TYPE.Armor);

                    if (CanShowExtraction(EGO_TYPE.Weapon))
                    {
                        yield return new Command_Action
                        {
                            icon = ContentFinder<UnityEngine.Texture2D>.Get(Props.weaponIconPath),
                            defaultLabel = "ExtractEGOWeaponCommandText".Translate(),
                            defaultDesc = $"{"ExtractEGOCommandText".Translate()}{CurAmountWeapon}/{maxWeapon}"
                            + $"\n{"ExtractEGONeedPeboxAmountCommandText".Translate()}{weaponCost}"
                            + $"\n{"IndiPeBoxAmountCommandText".Translate()}{saved.IndiPeBoxAmount}",
                            Disabled = HasReachedMaxExtractAmount(EGO_TYPE.Weapon),
                            disabledReason = "ExtractEGODisabledReasonText".Translate(),
                            action = delegate
                            {
                                TryExtractFromCommand(EGO_TYPE.Weapon);
                            }
                        };
                    }

                    if (CanShowExtraction(EGO_TYPE.Armor))
                    {
                        yield return new Command_Action
                        {
                            icon = ContentFinder<UnityEngine.Texture2D>.Get(Props.armorIconPath),
                            defaultLabel = "ExtractEGOArmorCommandText".Translate(),
                            defaultDesc = $"{"ExtractEGOCommandText".Translate()}{CurAmountArmor}/{maxArmor}"
                            + $"\n{"ExtractEGONeedPeboxAmountCommandText".Translate()}{armorCost}"
                            + $"\n{"IndiPeBoxAmountCommandText".Translate()}{saved.IndiPeBoxAmount}",
                            Disabled = HasReachedMaxExtractAmount(EGO_TYPE.Armor),
                            disabledReason = "ExtractEGODisabledReasonText".Translate(),
                            action = delegate
                            {
                                TryExtractFromCommand(EGO_TYPE.Armor);
                            }
                        };
                    }
                }
            }
        }

        #endregion UI
    }
}
