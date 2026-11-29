using System;
using System.Collections.Generic;
using HarmonyLib;
using LCAnomalyCore.Hediffs;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>表示 <c>PatchPawnUtils</c> 类型。</summary>
    public static class PatchPawnUtils
    {
        /// <summary>执行 <c>CalculateWarningPoints</c> 定义的操作。</summary>
        public static void CalculateWarningPoints(Pawn pawn)
        {
            //LC组件null直接返回原方法
            if (Components.LC == null)
            {
                //Log.Error("警报点数（Pawn）：GameComponent_LC is null");
                return;
            }

            //Pawn不能为null
            if (pawn == null)
            {
                //Log.Error("警报点数（Pawn）：Pawn is null");
                return;
            }

            //如果未启用警报机制，就返回原方法
            if (!Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarning)
            {
                //Log.Warning("警报点数（Pawn）：未启用警报机制");
                return;
            }

            //如果未启用死亡警报机制，就返回原方法
            if (!Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarningDeath)
            {
                //Log.Warning("警报点数（Pawn）：未启用死亡警报机制");
                return;
            }

            //非人类不提供点数
            if (!pawn.RaceProps.Humanlike)
            {
                //Log.Message("警报点数（Pawn）：非人类死亡不提供点数");
                return;
            }

            //如果是无派系人就和中立派系死亡相同
            if (pawn.Faction == null)
            {
                //Log.Message($"警报点数（Pawn）：无派系人类死亡，点数 +{Setting_LCAnomalyLibrary_Main.Settings.PointsOfWarning_NeturalFactionDie}");
                Components.LC.CurWarningPoints += Setting_LCAnomalyCore_Main.Settings.PointsOfWarning_NeturalFactionDie;
                return;
            }

            //如果是玩家派系死亡
            if (pawn.Faction.IsPlayer)
            {
                //Log.Message($"警报点数（Pawn）：玩家派系人类死亡，点数 +{Setting_LCAnomalyLibrary_Main.Settings.PointsOfWarning_PlayerFactionDie}");
                Components.LC.CurWarningPoints += Setting_LCAnomalyCore_Main.Settings.PointsOfWarning_PlayerFactionDie;
                return;
            }

            //如果是盟友和中立派系死亡
            if (!pawn.Faction.HostileTo(Faction.OfPlayer))
            {
                if (pawn.Faction.PlayerRelationKind == FactionRelationKind.Ally)
                {
                    //Log.Message($"警报点数（Pawn）：盟友派系人类死亡，点数 +{Setting_LCAnomalyLibrary_Main.Settings.PointsOfWarning_AllyFactionDie}");
                    Components.LC.CurWarningPoints += Setting_LCAnomalyCore_Main.Settings.PointsOfWarning_AllyFactionDie;
                }
                else
                {
                    //Log.Message($"警报点数（Pawn）：中立派系人类死亡，点数 +{Setting_LCAnomalyLibrary_Main.Settings.PointsOfWarning_NeturalFactionDie}");
                    Components.LC.CurWarningPoints += Setting_LCAnomalyCore_Main.Settings.PointsOfWarning_NeturalFactionDie;
                }
            }
        }
    }
}
