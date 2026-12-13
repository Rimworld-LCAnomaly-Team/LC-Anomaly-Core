using UnityEngine;

namespace LCAnomalyCore.UI
{
    /// <summary>
    /// 室内地板不含墙。每间收容室只使用自己的北墙和西墙，四个墙角留空。
    /// 所有尺寸均为投影后的 GUI 单位，空矩形表示当前空间不足以显示该元素。
    /// </summary>
    internal struct ContainmentRoomHudLayout
    {
        internal Rect Header;
        internal Rect Counter;
        internal Rect Warning;
        internal Rect Gauge;
        internal Rect Readout;
        internal Rect Result;
        internal Rect NarrationArea;
        internal bool Detailed;
        internal bool InlineReadout;

        // 平移镜头时，两端投影相减会产生微小误差。只对尺寸取整，保留锚点的连续移动。
        private static float StableSize(float value) => Mathf.Round(value * 100f) / 100f;

        internal static ContainmentRoomHudLayout Calculate(Rect floor, float cell, bool details, bool showDistant,
            bool melting, Rect westWall, bool showResult, bool negative)
        {
            var layout = new ContainmentRoomHudLayout();
            cell = StableSize(cell);
            float width = Mathf.Floor(StableSize(floor.width)) - 2f;
            if (width <= 0f || cell <= 0f || floor.height <= 0f)
                return layout;

            // 先给计数器留宽度，主面板和计数器作为一个整体在北墙居中。
            float height = Mathf.Floor(Mathf.Min(114f, Mathf.Min(cell * 1.15f, width / 4f)));
            layout.Detailed = details && height >= 48f && width >= 200f;
            float pod;
            float total;
            if (layout.Detailed)
            {
                pod = Mathf.Round(height * 0.875f);
                total = Mathf.Min(width, Mathf.Round(height * 4.4f));
            }
            else if (cell >= 17f && width >= 90f)
            {
                height = Mathf.Round(Mathf.Clamp(cell * 0.66f, 20f, 44f));
                pod = Mathf.Min(height, width - 68f);
                total = Mathf.Min(width, Mathf.Round(height * 8.5f));
            }
            else if (cell >= 17f || showDistant || melting)
            {
                height = Mathf.Min(width, Mathf.Clamp(cell * 0.72f, 18f, 32f));
                height = Mathf.Min(height, floor.height + cell - 2f);
                if (height < 4f) return layout;
                pod = total = height;
            }
            else
            {
                return layout;
            }

            // 小面板对齐墙心；超过一格的部分只能向室内延伸。
            float x = floor.center.x - total * 0.5f;
            float y = floor.yMin - cell + Mathf.Max(1f, (cell - height) * 0.5f);
            if (total > pod)
            {
                float main = Mathf.Round((total - pod) / 0.97f);
                layout.Header = new Rect(x, y, main, height);
            }
            layout.Counter = new Rect(x + total - pod, y + (height - pod) * 0.5f, pod, pod);
            float below = Mathf.Max(floor.yMin, y + height) + 2f;
            if (melting)
            {
                float warningHeight = layout.Detailed ? Mathf.Round(height * 0.46f) : 18f;
                float warningWidth = Mathf.Min(width, Mathf.Max(layout.Header.width, 46f));
                warningHeight = Mathf.Min(warningHeight, floor.yMax - below - 1f);
                if (warningHeight >= 4f)
                {
                    float warningX = layout.Header.width > 0f ? x : floor.center.x - warningWidth * 0.5f;
                    layout.Warning = new Rect(warningX, below, warningWidth, warningHeight);
                    below = layout.Warning.yMax + 2f;
                }
            }

            westWall.width = StableSize(westWall.width);
            westWall.height = StableSize(westWall.height);
            if (westWall.width >= 18f)
                layout.PlaceGauge(westWall, showResult, negative);

            float left = floor.xMin + 2f;
            if (left < floor.xMax - 2f && below < floor.yMax - 2f)
                layout.NarrationArea = Rect.MinMaxRect(left, below, floor.xMax - 2f, floor.yMax - 2f);
            return layout;
        }

        private void PlaceGauge(Rect wall, bool showResult, bool negative)
        {
            // 两边各留出阈值刻线，结算头像和两行读数也计入西墙的高度预算。
            float cell = wall.width;
            float w = Mathf.Min(cell - 8f, Mathf.Round(Mathf.Clamp(cell * 0.54f, 12f, 46f)));
            float center = wall.center.x;
            float available = wall.height - 4f;
            if (available < 24f) return;
            float badge = Mathf.Clamp(Mathf.Round(available * 0.22f), 16f, Mathf.Max(16f, w * 1.15f));
            float tagWidth = Mathf.Min(cell - 2f, 60f);
            InlineReadout = tagWidth >= 43f && available < 150f;
            float line = tagWidth >= 56f ? 20f : 15f;
            float tagHeight = line * (InlineReadout ? 1f : 2f) + 4f;
            float above = available >= 30f + badge + 3f ? badge + 3f : 0f;
            float below = tagWidth >= 23f && available >= above + 30f + tagHeight + 3f ? tagHeight + 3f : 0f;
            float h = Mathf.Min(360f, available - above - below);
            w = Mathf.Min(w, Mathf.Max(10f, h * 0.4f));
            float y = wall.center.y + (above - below - h) * 0.5f;
            Gauge = new Rect(center - w * 0.5f, y, w, h);
            if (showResult && above > 0f)
                Result = new Rect(center - badge * 0.5f, y - above, badge, badge);
            if (below > 0f)
            {
                Readout = new Rect(center - tagWidth * 0.5f, Gauge.yMax + 3f, tagWidth, negative ? tagHeight : line + 4f);
            }
        }
    }
}
