using System.Reflection;
using LCAnomalyCore.Buildings;
using UnityEngine;
using Verse;

namespace LC17Validation;

internal static class RoomHudValidation
{
    // 直接检查已加载 Core 的布局，避免为测试扩展正式模组的公共 API。
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly MethodInfo GetLayout = typeof(Building_AbnormalityContainmentTerminal)
        .GetMethod("GetRoomHudLayout", Instance);
    private static readonly MethodInfo Calculate = GetLayout.ReturnType
        .GetMethod("Calculate", BindingFlags.Static | BindingFlags.NonPublic);

    internal static void CheckRoom(Building_AbnormalityContainmentTerminal terminal)
    {
        terminal.DrawGUIOverlay();
        CellRect cells = CellRect.FromCellList(terminal.ContainmentRoom.Cells);
        Vector2 nw = new Vector3(cells.minX, 0f, cells.maxZ + 1f).MapToUIPosition();
        Vector2 se = new Vector3(cells.maxX + 1f, 0f, cells.minZ).MapToUIPosition();
        Rect floor = Rect.MinMaxRect(nw.x, nw.y, se.x, se.y);
        float cell = floor.height / cells.Height;
        object layout = GetLayout.Invoke(terminal, null);
        CheckBounds(layout, floor, cell);
        if (cell >= 18.1f && (Read(layout, "Counter").width == 0f
            || (terminal.IsInMeltdown && Read(layout, "Warning").width == 0f)
            || (terminal.IsStudySessionActive && Read(layout, "Gauge").width == 0f)))
            throw new InvalidOperationException($"Missing containment HUD in {cells} at {cell} px/cell.");
    }

    internal static int CheckZoomLevels()
    {
        int count = 0;
        foreach (var (w, h) in new[] { (1, 1), (2, 3), (3, 3), (5, 4), (9, 2), (11, 8) })
        foreach (float cell in new[] { 7f, 12f, 16.99f, 17f, 18f, 21f, 28f, 33.33f, 41.99f, 42f, 46f, 49.09f, 65.45f, 89.2f, 120.5f })
        foreach (bool details in new[] { false, true })
        foreach (bool melting in new[] { false, true })
        foreach (bool working in new[] { false, true })
        {
            Rect floor = new Rect(-12.25f, 97.625f, w * cell, h * cell);
            Rect west = working ? new Rect(floor.x - cell, floor.y, cell, floor.height) : default;
            object layout = Calculate.Invoke(null, new object[] { floor, cell, details, true, melting, west, true, true });
            CheckBounds(layout, floor, cell);
            if (w == 5 && h == 4 && cell >= 46f && (Read(layout, "Header").width == 0f
                || (bool)GetLayout.ReturnType.GetField("Detailed", Instance).GetValue(layout) != details
                || (Read(layout, "Warning").width > 0f) != melting
                || (Read(layout, "Gauge").width > 0f) != working
                || (Read(layout, "Result").width > 0f) != working
                || (Read(layout, "Readout").width > 0f) != working))
                throw new InvalidOperationException($"Missing shared-wall HUD element at {cell} px/cell.");
            count++;
        }

        // 同一缩放下跨过像素边界，西墙中间有门，只能在下方两格画完整进度条。
        foreach (float zoom in new[] { 45f, 46f, 49.09f, 65.45f })
        {
            Rect previous = default;
            foreach (float delta in new[] { -0.0002f, 0f, 0.0002f })
            {
                float cell = zoom + delta;
                Rect floor = new Rect(400.25f, 200.5f, 5f * cell, 4f * cell);
                Rect west = new Rect(floor.x - cell, floor.y + 2f * cell, cell, 2f * cell);
                object layout = Calculate.Invoke(null, new object[] { floor, cell, true, false, false, west, true, true });
                CheckBounds(layout, floor, cell);
                Rect header = Read(layout, "Header");
                if (header.width <= 0f || (previous.width > 0f && header.size != previous.size)
                    || Read(layout, "Result").yMin < west.yMin || Read(layout, "Gauge").yMin < west.yMin
                    || Read(layout, "Readout").width == 0f || !(bool)GetLayout.ReturnType.GetField("InlineReadout", Instance).GetValue(layout))
                    throw new InvalidOperationException($"Unstable header or overlapping door at {cell} px/cell.");
                previous = header;
                count++;
            }
        }
        return count;
    }

    private static Rect Read(object layout, string name) =>
        (Rect)GetLayout.ReturnType.GetField(name, Instance).GetValue(layout);

    private static void CheckBounds(object layout, Rect floor, float cell)
    {
        // 四邻房间只分享一格墙。北侧不占墙角，西侧不越过室内上下边界。
        Rect north = new Rect(floor.x, floor.y - cell, floor.width, floor.height + cell);
        Rect west = new Rect(floor.x - cell, floor.y, cell, floor.height);
        foreach (string name in new[] { "Header", "Counter", "Warning", "Gauge", "Result", "Readout", "NarrationArea" })
        {
            Rect rect = Read(layout, name);
            if (rect == default) continue;
            Rect limit = name switch
            {
                "Header" or "Counter" => north,
                "Gauge" or "Result" or "Readout" => west,
                _ => floor
            };
            if (!(rect.width > 0 && rect.height > 0 && rect.xMin >= limit.xMin - 0.01f && rect.xMax <= limit.xMax + 0.01f
                && rect.yMin >= limit.yMin - 0.01f && rect.yMax <= limit.yMax + 0.01f))
                throw new InvalidOperationException($"{name} {rect} outside {limit} at {cell} px/cell.");
        }
        bool Overlap(string name, string other)
        {
            Rect a = Read(layout, name), b = Read(layout, other);
            return a.width > 0f && b.width > 0f && a.Overlaps(b);
        }
        if (Overlap("Warning", "Header") || Overlap("Warning", "Counter") || Overlap("Warning", "NarrationArea")
            || Overlap("Gauge", "Result") || Overlap("Gauge", "Readout") || Overlap("Header", "NarrationArea")
            || Overlap("Counter", "NarrationArea"))
            throw new InvalidOperationException($"Overlapping room HUD elements in {floor} at {cell} px/cell.");
    }
}
