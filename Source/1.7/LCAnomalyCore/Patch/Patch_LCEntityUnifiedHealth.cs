using HarmonyLib;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>
    /// 为非人类脑叶实体（异想体与考验实体）替换为脑叶公司式统一血池机制：
    /// 1) 禁止截肢、器官破坏、失血与疼痛休克倒地；
    /// 2) 全部物理伤害汇聚至核心血池，避免分摊/低血上限部位截断导致伤害丢失；
    /// 3) 仅在累计伤害耗尽完整血池（LethalDamageThreshold = 150 * HealthScale）时死亡。
    /// </summary>
    public static class Patch_LCEntityUnifiedHealth
    {
        public struct FinalizeInjuryState
        {
            public bool active;
            public float prevTotalDealt;
            public float expectedDamage;
        }
    }
}
