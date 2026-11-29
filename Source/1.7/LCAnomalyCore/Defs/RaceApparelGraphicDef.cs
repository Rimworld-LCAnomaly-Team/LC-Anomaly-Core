using System.Collections.Generic;
using Verse;

namespace LCAnomalyCore.Defs
{
    /// <summary>
    /// 声明式异种族/异种 E.G.O 穿戴贴图与穿戴放行配置 Def。
    /// 第三方贴图包与子 Mod 无需编写 C# 或 Harmony 补丁，只需添加此 Def 即可按穿戴者种族自动路由贴图。
    /// </summary>
    public class RaceApparelGraphicDef : Def
    {
        /// <summary>目标种族 ThingDef.defName（例如 MNRace、Alien_Miho）。</summary>
        public string raceDefName;

        /// <summary>可选 Biotech 异种 XenotypeDef.defName（留空则按种族匹配）。</summary>
        public string xenotypeDefName;

        /// <summary>当目标体型对应贴图缺失时的默认回退体型名（例如 Thin 或 Female）。</summary>
        public string defaultFallbackBodyType;

        /// <summary>Def 级默认穿戴放行开关，为 true 且条目 allowWear 为 true 时放行 HAR 穿衣限制。</summary>
        public bool allowWear = true;

        /// <summary>该种族/异种下的服装贴图映射列表。</summary>
        public List<RaceApparelGraphicEntry> entries = new List<RaceApparelGraphicEntry>();
    }
}
