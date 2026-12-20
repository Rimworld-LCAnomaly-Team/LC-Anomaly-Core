using LCAnomalyCore.Comp;
using LCAnomalyCore.Defs;
using RimWorld;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>Identity, discovery and presentation owned by LC, independent of DLC content.</summary>
    public static class AbnormalityUtility
    {
        public static void Burst(IntVec3 position, Map map, float scale = 1f)
        {
            if (map == null || !position.InBounds(map)) return;
            FleckMaker.Static(position, map, DefDatabase<FleckDef>.GetNamed("BloodSplash"), scale);
            FleckMaker.ThrowDustPuff(position.ToVector3Shifted(), map, scale);
        }

        /// <summary>死亡演出结束时原位置可能已被建筑占用，蛋必须落在安全的可站立格。</summary>
        public static bool TryPlaceReturnedEgg(Thing egg, IntVec3 position, Map map)
        {
            if (egg == null || map == null || !position.InBounds(map)) return false;
            bool CanDrop(IntVec3 cell) => cell.InBounds(map) && cell.Standable(map) && cell.GetEdifice(map) == null;
            if (GenPlace.TryPlaceThing(egg, position, map, ThingPlaceMode.Near, extraValidator: CanDrop))
                return true;

            // GenPlace 的近邻搜索受距离和可达性限制，例如实体在密闭岩层内化蛋。
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(position, 40f, true))
            {
                if (CanDrop(cell) && cell.GetFirstItem(map) == null &&
                    GenPlace.TryPlaceThing(egg, cell, map, ThingPlaceMode.Direct)) return true;
            }
            // 极大山体内可能连 40 格范围都没有落点。只在近邻搜索失败后扫描整张地图。
            IntVec3 nearest = IntVec3.Invalid;
            int shortest = int.MaxValue;
            foreach (IntVec3 cell in map.AllCells)
            {
                int distance = position.DistanceToSquared(cell);
                if (distance >= shortest || !CanDrop(cell) || cell.GetFirstItem(map) != null) continue;
                nearest = cell;
                shortest = distance;
            }
            if (nearest.IsValid && GenPlace.TryPlaceThing(egg, nearest, map, ThingPlaceMode.Direct)) return true;
            Log.Warning($"[LC] No safe cell for {egg.def.defName} near {position}.");
            return false;
        }

        public static void Discover(ThingDef thingDef)
        {
            Components.LC?.DiscoverAbnormality(thingDef);
        }

        // 图鉴只缓存静态条目，显示名每次根据本局基础情报解析。发现不等于解锁。
        public static string MaskedName(AbnormalityCodexEntryDef entry)
        {
            if (entry == null || entry.ResolvedEntryKind == CodexEntryKind.Ordeal) return null;
            var lc = GameComponent.GameComponent_LC.Instance;
            if (lc == null || lc.HasCodexIntel(entry, CodexIntelSection.BasicInfo)) return null;
            string code = entry.ResolvedContainmentCode;
            return code.NullOrEmpty() || code == entry.defName ? "???" : code;
        }

        public static string GetDisplayName(ThingDef def)
        {
            AbnormalityCodexEntryDef entry = ResolveCodexEntry(def);
            if (entry != null) return MaskedName(entry) ?? entry.LabelCap.ToString();
            return def != null ? def.LabelCap.ToString() : "???";
        }

        /// <summary>根据实体或异想体蛋的 Def 查找对应的管理手册条目。</summary>
        public static AbnormalityCodexEntryDef ResolveCodexEntry(ThingDef thingDef)
        {
            if (thingDef == null)
            {
                return null;
            }

            foreach (AbnormalityCodexEntryDef entry in DefDatabase<AbnormalityCodexEntryDef>.AllDefsListForReading)
            {
                if (entry.defName == thingDef.defName || (entry.linkedThings != null && entry.linkedThings.Contains(thingDef)))
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>解析管理手册条目对应的主异想体实体 Def。</summary>
        public static ThingDef ResolvePrimaryAbnormalityDef(AbnormalityCodexEntryDef entry)
        {
            if (entry == null)
            {
                return null;
            }

            ThingDef direct = DefDatabase<ThingDef>.GetNamedSilentFail(entry.defName);
            if (IsPrimaryAbnormalityDef(direct))
            {
                return direct;
            }

            if (entry.linkedThings != null)
            {
                foreach (ThingDef linked in entry.linkedThings)
                {
                    if (IsPrimaryAbnormalityDef(linked))
                    {
                        return linked;
                    }
                }
            }

            return direct;
        }

        private static bool IsPrimaryAbnormalityDef(ThingDef def)
        {
            if (def == null)
            {
                return false;
            }

            if (def.race != null && def.HasComp(typeof(CompAbnormality)))
            {
                return true;
            }

            return def is ThingDef_AbnormalityTool || def.HasComp(typeof(CompAbnormalityTool));
        }
    }
}
