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
    /// LC游戏组件
    /// </summary>
    public class GameComponent_LC : Verse.GameComponent
    {
        public Singleton.LCCanvasSingleton WarningOverlay { get; } = new Singleton.LCCanvasSingleton();

        public override void GameComponentOnGUI()
        {
            UI.ManagerBulletHudDrawer.DrawOnGUI();
            UI.EscapedAbnormalityOverlayDrawer.DrawOffscreenThreatRadarOnGUI();
        }

        /// <summary>
        /// 当前的警报点数
        /// </summary>
        public int CurWarningPoints
        {
            get => curWarningPoints;
            set
            {
                //如果未启用警报系统，就不处理
                if (!Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarning) return;

                if (value == curWarningPoints) return;
                if (value < 0) return;
                if (value > 100) return;

                curWarningPoints = value;
                //Log.Message($"警报点数：警报点数更新，当前警报点数为：{curWarningPoints}");

                Util.MusicUtils.PlayMusic_LC(curWarningPoints);
            }
        }

        private int curWarningPoints;

        private int waringPointsCounter;

        public const string CoreSuppression_Malkuth = "CoreSuppression_Malkuth";
        public const string CoreSuppression_Yesod = "CoreSuppression_Yesod";
        public const string CoreSuppression_Hod = "CoreSuppression_Hod";
        public const string CoreSuppression_Netzach = "CoreSuppression_Netzach";
        public const string CoreSuppression_Gebura = "CoreSuppression_Gebura";
        public const string CoreSuppression_Binah = "CoreSuppression_Binah";
        public const string CoreSuppression_Tiphereth = "CoreSuppression_Tiphereth";
        public const string CoreSuppression_Chesed = "CoreSuppression_Chesed";
        public const string CoreSuppression_Hokma = "CoreSuppression_Hokma";
        public const string CoreSuppression_Architecture = "CoreSuppression_Architecture";

        private HashSet<string> discoveredAbnormalities = new HashSet<string>();

        private Dictionary<string, int> unlockedCodexIntel = new Dictionary<string, int>();
        private Dictionary<string, int> ordealKillCounts = new Dictionary<string, int>();

        private Dictionary<int, float> blessedWeaponBonusDict = new Dictionary<int, float>();

        private HashSet<int> autoCastEgoWeaponIds = new HashSet<int>();

        private HashSet<string> completedCoreSuppressions = new HashSet<string>();
        private bool suppressionHealLocked;

        private int managerBulletCharges;
        private int managerBulletRechargeCounter;
        private bool managerBulletsInitialized;

        public static GameComponent_LC Instance => Current.Game?.GetComponent<GameComponent_LC>();

        /// <summary>当前是否处于安保部核心抑制的再生器封锁期间。</summary>
        public bool SuppressionHealLocked
        {
            get => suppressionHealLocked;
            set => suppressionHealLocked = value;
        }

        /// <summary>当前是否处于控制部核心抑制的工作指令扰乱期间。</summary>
        public bool SuppressionWorkScrambled { get; set; }

        /// <summary>控制部工作指令扰乱轮换种子（由抑制效果定期轮替）。</summary>
        public int SuppressionWorkScrambleSeed { get; set; }

        /// <summary>福利部或终局考核激活的周期性四色脆弱属性。</summary>
        public Damage.FourColorDamageType SuppressionVulnerableDamageType { get; set; } = Damage.FourColorDamageType.None;

        /// <summary>周期性四色脆弱倍率（1 表示未启用）。</summary>
        public float SuppressionVulnerabilityFactor { get; set; } = 1f;

        /// <summary>是否隐藏情报遥测（情报部核心抑制期间生效）。</summary>
        public bool SuppressionHideTelemetry { get; set; }

        /// <summary>是否激活记录部时序戒律（禁止随意暂停惩罚）。</summary>
        public bool SuppressionTimeLockActive { get; set; }

        /// <summary>当前核心抑制全屏滤镜样式键（如 Yesod/Netzach/Malkuth/Chesed/Hokma/Gebura/Binah/Tiphereth）。</summary>
        public string ActiveSuppressionOverlayKind { get; set; }

        /// <summary>当前核心抑制 HUD 提示文本。</summary>
        public string ActiveSuppressionBannerText { get; set; }

        /// <summary>按当前控制部核心抑制状态解析实际执行的工作类型（开启扰乱时始终映射到另一个工作）。</summary>
        public Util.EAnomalyWorkType ResolveEffectiveWorkType(Util.EAnomalyWorkType displayed)
        {
            if (!SuppressionWorkScrambled)
            {
                return displayed;
            }

            int offset = 1 + (System.Math.Abs(SuppressionWorkScrambleSeed) % 3);
            return (Util.EAnomalyWorkType)(((int)displayed + offset) % 4);
        }

        /// <summary>清除所有非持久化核心抑制运行时特效标记。</summary>
        public void ClearSuppressionRuntimeEffects()
        {
            suppressionHealLocked = false;
            SuppressionWorkScrambled = false;
            SuppressionWorkScrambleSeed = 0;
            SuppressionVulnerableDamageType = Damage.FourColorDamageType.None;
            SuppressionVulnerabilityFactor = 1f;
            SuppressionHideTelemetry = false;
            SuppressionTimeLockActive = false;
            ActiveSuppressionOverlayKind = null;
            ActiveSuppressionBannerText = null;
        }

        /// <summary>已完成的核心抑制数量。</summary>
        public int CompletedCoreSuppressionCount => completedCoreSuppressions?.Count ?? 0;

        /// <summary>检查指定的核心抑制永久强化是否已完成。</summary>
        public bool HasCoreSuppression(string suppressionId)
        {
            return !string.IsNullOrEmpty(suppressionId)
                && completedCoreSuppressions != null
                && completedCoreSuppressions.Contains(suppressionId);
        }

        /// <summary>永久激活指定的核心抑制强化并刷新所有在线员工的部门增益。</summary>
        public bool CompleteCoreSuppression(string suppressionId)
        {
            if (string.IsNullOrEmpty(suppressionId))
            {
                return false;
            }

            completedCoreSuppressions ??= new HashSet<string>();
            completedCoreSuppressions.Add(suppressionId);

            if (Find.Maps != null)
            {
                foreach (Map map in Find.Maps)
                {
                    foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
                    {
                        Hediff h = pawn.health?.hediffSet?.GetFirstHediffOfDef(Defs.HediffDefOf.LC_PawnStatus);
                        (h as Hediffs.HediffComp_PawnStatus)?.RefreshStatus();
                    }
                }
            }

            return true;
        }

        /// <summary>获取指定地图当前可用的主管战术子弹充能次数。</summary>
        public int GetManagerBulletCharges(Map map)
        {
            int max = Util.ManagerBulletUtility.GetMaxBulletCharges(map);
            if (max <= 0)
            {
                return 0;
            }

            if (!managerBulletsInitialized)
            {
                managerBulletCharges = max;
                managerBulletsInitialized = true;
            }

            if (managerBulletCharges > max)
            {
                managerBulletCharges = max;
            }

            return managerBulletCharges;
        }

        /// <summary>尝试消耗 1 发主管战术子弹。</summary>
        public bool TryConsumeManagerBullet(Map map)
        {
            int cur = GetManagerBulletCharges(map);
            if (cur <= 0)
            {
                return false;
            }

            managerBulletCharges = cur - 1;
            return true;
        }

        /// <summary>将主管战术子弹充能补满至当前地图上限。</summary>
        public void RefillManagerBullets(Map map)
        {
            int max = Util.ManagerBulletUtility.GetMaxBulletCharges(map);
            managerBulletCharges = max;
            managerBulletsInitialized = max > 0;
            managerBulletRechargeCounter = 0;
        }

        /// <summary>获取下一发主管战术子弹生效充能冷却间隔（结合 Binah 抑制与图鉴 75% 里程碑）。</summary>
        public int GetEffectiveBulletRechargeIntervalTicks()
        {
            int interval = HasCoreSuppression(CoreSuppression_Binah)
                ? Util.ManagerBulletUtility.BinahBulletRechargeIntervalTicks
                : Util.ManagerBulletUtility.BulletRechargeIntervalTicks;
            float milestoneFactor = Util.CodexIntelUtility.GetManagerBulletRechargeFactor();
            return Mathf.Max(1000, Mathf.RoundToInt(interval * milestoneFactor));
        }

        /// <summary>返回下一发主管战术子弹充能进度（0~1，满充或未解锁返回 1）。</summary>
        public float GetManagerBulletRechargeProgress(Map map)
        {
            int max = Util.ManagerBulletUtility.GetMaxBulletCharges(map);
            int cur = GetManagerBulletCharges(map);
            if (max <= 0 || cur >= max)
            {
                return 1f;
            }

            int interval = GetEffectiveBulletRechargeIntervalTicks();
            return interval > 0 ? Mathf.Clamp01((float)managerBulletRechargeCounter / interval) : 1f;
        }

        /// <summary>返回距离下一发主管战术子弹完成充能的剩余秒数（满充返回 0）。</summary>
        public float GetManagerBulletRechargeSecondsRemaining(Map map)
        {
            int max = Util.ManagerBulletUtility.GetMaxBulletCharges(map);
            int cur = GetManagerBulletCharges(map);
            if (max <= 0 || cur >= max)
            {
                return 0f;
            }

            int interval = GetEffectiveBulletRechargeIntervalTicks();
            return Mathf.Max(0f, (interval - managerBulletRechargeCounter) / 60f);
        }

        public bool IsWeaponBlessed(Thing weapon)
        {
            return weapon != null
                && blessedWeaponBonusDict != null
                && blessedWeaponBonusDict.TryGetValue(weapon.thingIDNumber, out float mult)
                && mult > 1.0001f;
        }

        public float GetWeaponBlessingMultiplier(Thing weapon)
        {
            if (weapon != null
                && blessedWeaponBonusDict != null
                && blessedWeaponBonusDict.TryGetValue(weapon.thingIDNumber, out float mult)
                && mult > 1f)
            {
                return mult;
            }

            return 1f;
        }

        public void SetWeaponBlessing(Thing weapon, float multiplier)
        {
            if (weapon == null) return;
            blessedWeaponBonusDict ??= new Dictionary<int, float>();
            if (multiplier <= 1.0001f)
            {
                blessedWeaponBonusDict.Remove(weapon.thingIDNumber);
            }
            else
            {
                blessedWeaponBonusDict[weapon.thingIDNumber] = Mathf.Clamp(multiplier, 1f, 3f);
            }
        }

        public void RemoveWeaponBlessing(Thing weapon)
        {
            if (weapon == null || blessedWeaponBonusDict == null) return;
            blessedWeaponBonusDict.Remove(weapon.thingIDNumber);
        }

        public bool IsEgoWeaponAutoCastEnabled(Thing weapon)
        {
            return weapon != null
                && autoCastEgoWeaponIds != null
                && autoCastEgoWeaponIds.Contains(weapon.thingIDNumber);
        }

        public void SetEgoWeaponAutoCast(Thing weapon, bool enabled)
        {
            if (weapon == null)
            {
                return;
            }

            autoCastEgoWeaponIds ??= new HashSet<int>();
            if (enabled)
            {
                autoCastEgoWeaponIds.Add(weapon.thingIDNumber);
            }
            else
            {
                autoCastEgoWeaponIds.Remove(weapon.thingIDNumber);
            }
        }

        public bool ToggleEgoWeaponAutoCast(Thing weapon)
        {
            if (weapon == null)
            {
                return false;
            }

            bool nextState = !IsEgoWeaponAutoCastEnabled(weapon);
            SetEgoWeaponAutoCast(weapon, nextState);
            return nextState;
        }

        public void DiscoverAbnormality(ThingDef thingDef)
        {
            if (thingDef == null) return;
            foreach (var entry in DefDatabase<Defs.AbnormalityCodexEntryDef>.AllDefsListForReading)
            {
                if (entry.defName == thingDef.defName || (entry.linkedThings != null && entry.linkedThings.Contains(thingDef)))
                {
                    discoveredAbnormalities.Add(entry.defName);
                    if (entry.ResolvedEntryKind == Defs.CodexEntryKind.Ordeal)
                    {
                        UnlockCodexIntelFree(entry, Defs.CodexIntelSection.BasicInfo);
                    }
                }
            }
        }

        public bool IsAbnormalityDiscovered(Defs.AbnormalityCodexEntryDef entry)
        {
            return entry != null && discoveredAbnormalities.Contains(entry.defName);
        }

        public void SetAbnormalityDiscovered(Defs.AbnormalityCodexEntryDef entry, bool discovered)
        {
            if (entry == null) return;
            if (discovered)
            {
                discoveredAbnormalities.Add(entry.defName);
                if (entry.ResolvedEntryKind == Defs.CodexEntryKind.Ordeal)
                {
                    UnlockCodexIntelFree(entry, Defs.CodexIntelSection.BasicInfo);
                }
            }
            else
            {
                discoveredAbnormalities.Remove(entry.defName);
                unlockedCodexIntel?.Remove(entry.defName);
            }
        }

        /// <summary>获取指定图鉴条目已解锁的情报模块掩码（合并已购买与研究/击杀自动解锁）。</summary>
        public Defs.CodexIntelSection GetUnlockedCodexIntel(Defs.AbnormalityCodexEntryDef entry)
        {
            if (entry == null)
            {
                return Defs.CodexIntelSection.None;
            }

            int stored = 0;
            if (unlockedCodexIntel != null && unlockedCodexIntel.TryGetValue(entry.defName, out int val))
            {
                stored = val;
            }

            Defs.CodexIntelSection combined = (Defs.CodexIntelSection)stored
                | Util.CodexIntelUtility.ComputeAutoUnlockedIntel(entry, this);
            return combined & entry.ApplicableIntelSections;
        }

        /// <summary>判断指定图鉴条目的某一情报模块是否已解锁。</summary>
        public bool HasCodexIntel(Defs.AbnormalityCodexEntryDef entry, Defs.CodexIntelSection section)
        {
            if (entry == null || section == Defs.CodexIntelSection.None)
            {
                return false;
            }

            return (GetUnlockedCodexIntel(entry) & section) == section;
        }

        /// <summary>免费解锁指定条目的若干情报模块并确保条目标记为已发现。</summary>
        public void UnlockCodexIntelFree(Defs.AbnormalityCodexEntryDef entry, Defs.CodexIntelSection sections)
        {
            if (entry == null)
            {
                return;
            }

            discoveredAbnormalities ??= new HashSet<string>();
            unlockedCodexIntel ??= new Dictionary<string, int>();
            discoveredAbnormalities.Add(entry.defName);

            int filtered = (int)(sections & entry.ApplicableIntelSections);
            if (filtered == 0)
            {
                return;
            }

            unlockedCodexIntel.TryGetValue(entry.defName, out int existing);
            unlockedCodexIntel[entry.defName] = existing | filtered;
        }

        /// <summary>消耗该异想体的独立 PE-Box 解锁指定情报模块。</summary>
        public bool TryUnlockCodexIntelWithPeBox(Defs.AbnormalityCodexEntryDef entry, Defs.CodexIntelSection section, out string failReason)
        {
            failReason = string.Empty;
            if (entry == null)
            {
                failReason = "LC_Codex_UnlockInvalid".Translate().ToString();
                return false;
            }

            if (!IsAbnormalityDiscovered(entry))
            {
                discoveredAbnormalities.Add(entry.defName);
            }

            if ((entry.ApplicableIntelSections & section) != section)
            {
                failReason = "LC_Codex_UnlockNotApplicable".Translate().ToString();
                return false;
            }

            if (HasCodexIntel(entry, section))
            {
                return true;
            }

            int cost = entry.IntelUnlockCost;
            int available = Util.CodexIntelUtility.GetTotalIndiPeBox(entry, this);
            if (!DebugSettings.godMode && available < cost)
            {
                failReason = "LC_Codex_InsufficientPeBox".Translate(cost, available).ToString();
                return false;
            }

            if (!DebugSettings.godMode && !Util.CodexIntelUtility.TryConsumeIndiPeBox(entry, this, cost))
            {
                failReason = "LC_Codex_InsufficientPeBox".Translate(cost, available).ToString();
                return false;
            }

            UnlockCodexIntelFree(entry, section);
            return true;
        }

        /// <summary>记录考验实体的镇压/击杀次数，并自动解锁其基础信息与四色战斗抗性档案。</summary>
        public void RecordOrdealKill(ThingDef raceDef)
        {
            if (raceDef == null)
            {
                return;
            }

            Defs.AbnormalityCodexEntryDef entry = Util.AbnormalityUtility.ResolveCodexEntry(raceDef);
            if (entry == null)
            {
                return;
            }

            discoveredAbnormalities ??= new HashSet<string>();
            ordealKillCounts ??= new Dictionary<string, int>();
            discoveredAbnormalities.Add(entry.defName);
            ordealKillCounts.TryGetValue(entry.defName, out int prev);
            ordealKillCounts[entry.defName] = prev + 1;
            UnlockCodexIntelFree(entry, Defs.CodexIntelSection.BasicInfo | Defs.CodexIntelSection.EscapeCombat);
        }

        /// <summary>获取指定考验图鉴条目的累计镇压/击杀次数。</summary>
        public int GetOrdealKillCount(Defs.AbnormalityCodexEntryDef entry)
        {
            if (entry == null || ordealKillCounts == null)
            {
                return 0;
            }

            return ordealKillCounts.TryGetValue(entry.defName, out int count) ? count : 0;
        }

        /// <summary>开发者模式：一键发现全部可见图鉴条目并解锁全部情报模块。</summary>
        public void UnlockAllCodexIntel()
        {
            foreach (Defs.AbnormalityCodexEntryDef entry in DefDatabase<Defs.AbnormalityCodexEntryDef>.AllDefsListForReading)
            {
                if (entry != null && entry.Visible)
                {
                    UnlockCodexIntelFree(entry, entry.ApplicableIntelSections);
                }
            }
        }

        /// <summary>表示 <c>LCGameComponentTickEvent</c>。</summary>
        public LCGameComponentTick LCGameComponentTickEvent;

        /// <summary>
        /// 异想体独立数据字典
        /// </summary>
        public Dictionary<ThingDef, AnomalyStatusSaved> AnomalyStatusSavedDict
        {
            get
            {
                anomalyStatusSavedDict ??= new Dictionary<ThingDef, AnomalyStatusSaved>();
                return anomalyStatusSavedDict;
            }
        }

        /// <summary>表示 <c>anomalyStatusSavedDict</c>。</summary>
        protected Dictionary<ThingDef, AnomalyStatusSaved> anomalyStatusSavedDict;

        /// <summary>初始化 <c>GameComponent_LC</c> 类的新实例。</summary>
        public GameComponent_LC(Game game)
        {
        }

        /// <inheritdoc />
        public override void StartedNewGame()
        {
            base.StartedNewGame();
            ClearSuppressionRuntimeEffects();
            Util.EgoSetResonanceUtility.ClearRuntimeCaches();
            Render.Weapon.EgoWeaponAnimationManager.ClearAll();
        }

        /// <inheritdoc />
        public override void LoadedGame()
        {
            base.LoadedGame();
            ClearSuppressionRuntimeEffects();
            Util.EgoSetResonanceUtility.ClearRuntimeCaches();
            Render.Weapon.EgoWeaponAnimationManager.ClearAll();
        }

        /// <summary>
        /// Tick
        /// </summary>
        public override void GameComponentTick()
        {
            Render.Weapon.EgoWeaponAnimationManager.TickAll();
            WarningOverlay.Tick();
            LCGameComponentTickEvent?.Invoke();

            TickManagerBulletRecharge();

            //如果启用警报系统，就自动更新警报点数
            if (Setting_LCAnomalyCore_Main.Settings.If_EnableLCWarning)
            {
                //警报点数大于0时，才能降低点数
                if (CurWarningPoints > 0)
                {
                    //每xTick降低y点警报点数
                    waringPointsCounter++;
                    if (waringPointsCounter >= Setting_LCAnomalyCore_Main.Settings.PointsOfWarning_FadeDuration)
                    {
                        CurWarningPoints -= Setting_LCAnomalyCore_Main.Settings.PointsOfWarning_FadeAmount;
                        waringPointsCounter = 0;
                    }
                    //计时器值不得小于0
                    else if (waringPointsCounter < 0)
                    {
                        waringPointsCounter = 0;
                    }
                }
            }
        }

        /// <inheritdoc />
        public override void ExposeData()
        {
            Scribe_Values.Look(ref curWarningPoints, "curWarningPoints", 0);
            Scribe_Values.Look(ref waringPointsCounter, "waringPointsCounter", 0);
            Scribe_Collections.Look(ref anomalyStatusSavedDict, "anomalyStatusSavedDict", LookMode.Def, LookMode.Deep);
            Scribe_Collections.Look(ref discoveredAbnormalities, "lcDiscoveredAbnormalities", LookMode.Value);
            Scribe_Collections.Look(ref unlockedCodexIntel, "lcUnlockedCodexIntel", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref ordealKillCounts, "lcOrdealKillCounts", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref blessedWeaponBonusDict, "lcBlessedWeaponBonusDict", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref autoCastEgoWeaponIds, "lcAutoCastEgoWeaponIds", LookMode.Value);
            Scribe_Collections.Look(ref completedCoreSuppressions, "lcCompletedCoreSuppressions", LookMode.Value);
            Scribe_Values.Look(ref suppressionHealLocked, "lcSuppressionHealLocked", false);
            Scribe_Values.Look(ref managerBulletCharges, "lcManagerBulletCharges", 0);
            Scribe_Values.Look(ref managerBulletRechargeCounter, "lcManagerBulletRechargeCounter", 0);
            Scribe_Values.Look(ref managerBulletsInitialized, "lcManagerBulletsInitialized", false);
            discoveredAbnormalities ??= new HashSet<string>();
            unlockedCodexIntel ??= new Dictionary<string, int>();
            ordealKillCounts ??= new Dictionary<string, int>();
            blessedWeaponBonusDict ??= new Dictionary<int, float>();
            autoCastEgoWeaponIds ??= new HashSet<int>();
            completedCoreSuppressions ??= new HashSet<string>();
        }

        private void TickManagerBulletRecharge()
        {
            if (Find.Maps == null || Find.Maps.Count == 0)
            {
                return;
            }

            int maxAcrossColony = 0;
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                int mapMax = Util.ManagerBulletUtility.GetMaxBulletCharges(Find.Maps[i]);
                if (mapMax > maxAcrossColony)
                {
                    maxAcrossColony = mapMax;
                }
            }

            if (maxAcrossColony <= 0)
            {
                return;
            }

            if (!managerBulletsInitialized)
            {
                managerBulletCharges = maxAcrossColony;
                managerBulletsInitialized = true;
                return;
            }

            if (managerBulletCharges >= maxAcrossColony)
            {
                managerBulletCharges = maxAcrossColony;
                managerBulletRechargeCounter = 0;
                return;
            }

            int rechargeInterval = GetEffectiveBulletRechargeIntervalTicks();
            managerBulletRechargeCounter++;
            if (managerBulletRechargeCounter >= rechargeInterval)
            {
                managerBulletRechargeCounter = 0;
                managerBulletCharges++;
            }
        }

        /// <summary>执行 <c>TryGetAnomalyStatusSaved</c> 定义的操作。</summary>
        public void TryGetAnomalyStatusSaved(ThingDef key, out AnomalyStatusSaved saved)
        {
            if (!AnomalyStatusSavedDict.ContainsKey(key))
            {
                //Log.Warning($"LC组件：AnomalyStatusSavedDict中未找到对应的ThingDef Key：{key.defName}，将新建一个");
                AnomalyStatusSavedDict.Add(key, new AnomalyStatusSaved(0, 0, 0, 0));
            }

            saved = AnomalyStatusSavedDict[key];
        }
    }
}
