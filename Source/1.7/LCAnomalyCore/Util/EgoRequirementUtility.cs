using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Settings;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>
    /// E.G.O 装备穿戴/武装美德等级需求检查工具（可选开关，按危险等级 ZAYIN/TETH->I, HE->II, WAW->III, ALEPH->IV）。
    /// </summary>
    public static class EgoRequirementUtility
    {
        /// <summary>将脑叶危险等级映射为对应的最低员工综合等级。</summary>
        public static EPawnLevel GetMinimumEmployeeLevelForRisk(LCRiskLevel riskLevel)
        {
            switch (riskLevel)
            {
                case LCRiskLevel.HE: return EPawnLevel.II;
                case LCRiskLevel.WAW: return EPawnLevel.III;
                case LCRiskLevel.ALEPH: return EPawnLevel.IV;
                default: return EPawnLevel.I;
            }
        }

        /// <summary>查询给定 E.G.O 武器或护甲所需的最低员工综合等级与危险等级；非原创 E.G.O 装备返回 false。</summary>
        public static bool TryGetRequiredEmployeeLevel(ThingDef def, out EPawnLevel requiredLevel, out LCRiskLevel riskLevel)
        {
            requiredLevel = EPawnLevel.I;
            riskLevel = LCRiskLevel.ZAYIN;
            if (def == null)
            {
                return false;
            }

            if (def.IsWeapon && FourColorOverrides.TryGetWeaponProfile(def, out FourColorOverrides.ResolvedWeaponProfile wp) && wp.isAuthoredEgo)
            {
                riskLevel = wp.riskLevel;
                requiredLevel = def.GetModExtension<ModExtensions.FourColorWeaponExtension>()?.requireAllVirtues == true
                    ? EPawnLevel.V : GetMinimumEmployeeLevelForRisk(riskLevel);
                return true;
            }

            if (def.IsApparel && FourColorOverrides.TryGetApparelProfile(def, out FourColorOverrides.ResolvedApparelProfile ap) && ap.isAuthoredEgo)
            {
                riskLevel = ap.riskLevel;
                requiredLevel = def.GetModExtension<ModExtensions.FourColorApparelExtension>()?.requireAllVirtues == true
                    ? EPawnLevel.V : GetMinimumEmployeeLevelForRisk(riskLevel);
                return true;
            }

            return false;
        }

        /// <summary>检查殖民者当前是否满足使用或穿戴指定 E.G.O 装备的员工等级要求。</summary>
        public static bool CanPawnUseEgo(Pawn pawn, Thing thing, out string cantReason)
        {
            cantReason = null;
            if (Setting_LCAnomalyCore_Main.Settings == null || !Setting_LCAnomalyCore_Main.Settings.If_EnforceEgoStatRequirements)
            {
                return true;
            }

            if (pawn == null || thing == null || pawn.Faction != Faction.OfPlayer || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
            {
                return true;
            }

            if (!TryGetRequiredEmployeeLevel(thing.def, out EPawnLevel requiredLevel, out LCRiskLevel riskLevel))
            {
                return true;
            }

            if (requiredLevel <= EPawnLevel.I)
            {
                return true;
            }

            CompPawnStatus status = pawn.GetComp<CompPawnStatus>();
            if (status?.Enabled == true && (thing.def.GetModExtension<ModExtensions.FourColorWeaponExtension>()?.requireAllVirtues == true
                || thing.def.GetModExtension<ModExtensions.FourColorApparelExtension>()?.requireAllVirtues == true))
            {
                foreach (EPawnStatus virtue in System.Enum.GetValues<EPawnStatus>())
                    if (status.GetStudyLevel(virtue) < requiredLevel)
                    {
                        cantReason = "LC_EgoReq_AllVirtues".Translate(requiredLevel.ToString());
                        return false;
                    }
            }
            if (status == null || !status.Enabled || status.SingleLevel < requiredLevel)
            {
                string currentGrade = status != null && status.Enabled
                    ? status.SingleLevel.ToString()
                    : "LC_EgoReq_Unassigned".Translate().ToString();
                cantReason = "LC_EgoReq_InsufficientGrade".Translate(requiredLevel.ToString(), riskLevel.ToString(), currentGrade);
                return false;
            }

            return true;
        }
    }
}