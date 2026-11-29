using System.Collections.Generic;
using Verse;

namespace LCAnomalyCore.Defs
{
    /// <summary>
    /// 单件 E.G.O 服装/饰品在指定种族或异种基因型下的穿戴贴图映射条目。
    /// </summary>
    public class RaceApparelGraphicEntry
    {
        /// <summary>目标原版服装或饰品的 defName（例如 Apparel_OneSinSuit）。</summary>
        public string apparelDefName;

        /// <summary>替换后的穿戴贴图基础路径（不含 _BodyType 后缀与方向后缀）。</summary>
        public string wornGraphicPath;

        /// <summary>是否允许该种族绕过 HAR 穿衣白名单限制直接穿戴此物品。</summary>
        public bool allowWear = true;

        /// <summary>可选条目级回退体型名（如 Thin、Female）；为空时继承所属 Def 的 defaultFallbackBodyType。</summary>
        public string fallbackBodyType;
    }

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
