using UnityEngine;

namespace KingdomMod.ModShared.Core;

/// <summary>
/// 世界坐标 → GUI 坐标的投影（本层而非 Hud：世界到屏幕的换算是数据整形，
/// 且 UI 层不得被下层反向引用）。
/// </summary>
internal static class StaminaProjection
{
    /// <summary>
    /// 相机视口坐标 → GUI 坐标（含 y 翻转与分屏 <c>pixelRect</c> 映射）。
    /// 用视口坐标而非 <c>WorldToScreenPoint</c>：后者在同机双人分屏下给的是相机各自视口内的坐标，
    /// 直接翻转会把 P2 的条画到错误半屏（参考实现正是这里的落后版本）。
    /// </summary>
    /// <param name="insetX">水平保持距（像素）：条与背衬必须完整留在相机矩形内。0 = 不钳（旧行为）。</param>
    /// <param name="insetBottom">下方保持距（像素）：条画在锚点下方，底部要留足。0 = 不钳。</param>
    /// <returns>false 表示不可见（相机背后 / 视口外且超出保持距换算的容差）——调用方应跳过。</returns>
    /// <remarks>
    /// 联机时岛界处相机会止步而玩家继续移动（客机日志 offScreen 1/0
    /// 振荡即此），锚点到达视口边缘时条半出窗、越过边界直接消失。现在保持距内的越界不再丢弃，
    /// 而是把锚点钳到边缘——条贴在边上，而不是飞出去或闪没；超出容差仍是真·视野外（隐藏）。
    /// </remarks>
    public static bool TryProject(Vector3 viewport, Rect pixelRect, float screenHeight, out Vector2 gui,
        float insetX = 0f, float insetBottom = 0f)
    {
        gui = default;
        if (viewport.z <= 0f) return false;                   // 相机背后
        // 退化矩形（宽/高 ≤ 2×保持距）时钳制失效，容差必须同时归零——
        // 否则容差仍按 inset/width 放大（极小 rect 下可达数倍视口），条照旧飞出窗口，
        // 正是实测中「经常飞出窗口」在分屏/异常 rect 下的形态。
        var clampX = insetX > 0f && pixelRect.width > insetX * 2f;
        var clampY = insetBottom > 0f && pixelRect.height > insetBottom * 2f;
        // 容差 = 保持距换算成视口比例（保持距能跨过的视口距离仍算可见）
        // clampX/clampY 已蕴含 width/height > 2×inset > 0，无需再判 > 0
        var tolX = clampX ? insetX / pixelRect.width : 0f;
        var tolY = clampY ? insetBottom / pixelRect.height : 0f;
        if (viewport.x < -tolX || viewport.x > 1f + tolX) return false; // 视野左右外（超出容差）
        if (viewport.y < -tolY || viewport.y > 1f + tolY) return false; // 视野上下外（超出容差）
        var x = pixelRect.x + viewport.x * pixelRect.width;
        var y = screenHeight - (pixelRect.y + viewport.y * pixelRect.height);
        if (clampX)
        {
            // 纯算术钳制（不引 Mathf：本类是数据整形，锚点测试替身无 Unity 数学替身）
            var minX = pixelRect.x + insetX;
            var maxX = pixelRect.x + pixelRect.width - insetX;
            if (x < minX) x = minX;
            else if (x > maxX) x = maxX;
        }
        if (clampY)
        {
            var minY = screenHeight - pixelRect.y - pixelRect.height; // 相机矩形顶（IMGUI 坐标）
            var maxY = screenHeight - pixelRect.y - insetBottom;      // 留足条与背衬的底
            if (y < minY) y = minY;
            else if (y > maxY) y = maxY;
        }
        gui = new Vector2(x, y);
        return true;
    }
}
