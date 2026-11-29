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
}
