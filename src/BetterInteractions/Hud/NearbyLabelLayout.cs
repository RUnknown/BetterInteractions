using UnityEngine;

namespace KingdomMod.BetterInteractions.Hud;

/// <summary>
/// 附近标签的纯像素布局：名称/间隔/价格作为整块平移钳制，放不下就返回“不画”。
/// </summary>
internal static class NearbyLabelLayout
{
    /// <summary>标签与指示器整摞的竖向间距。</summary>
    internal const float Gap = 22f;

    /// <summary>视口左右保留。</summary>
    internal const float MarginX = 6f;

    /// <summary>视口上下保留。</summary>
    internal const float MarginY = 2f;

    /// <summary>锚点左右各留的空档半宽。</summary>
    internal const float CenterGap = 14f;

    /// <summary>名称与价格两块矩形。</summary>
    internal struct Rects
    {
        /// <summary>名称矩形。</summary>
        public Rect Name;

        /// <summary>价格矩形。</summary>
        public Rect Price;
    }

    /// <summary>
    /// 试放名称与价格；任一侧越界、纵向无空间或锚点不在两块之间时返回 false。
    /// </summary>
    /// <param name="topCenter">指示器整摞顶边中心（GUI 坐标）。</param>
    /// <param name="bottomY">指示器整摞底边（GUI 坐标）。</param>
    /// <param name="nameSize">名称尺寸。</param>
    /// <param name="priceSize">价格尺寸。</param>
    /// <param name="viewport">所属相机视口（屏幕坐标）。</param>
    /// <param name="viewportTop">视口顶边的 GUI y。</param>
    /// <param name="viewportBottom">视口底边的 GUI y。</param>
    /// <param name="rects">成功时的两块矩形；失败时保持默认值。</param>
    internal static bool TryPlace(Vector2 topCenter, float bottomY, Vector2 nameSize, Vector2 priceSize,
        Rect viewport, float viewportTop, float viewportBottom, out Rects rects)
    {
        rects = default;
        var lineHeight = nameSize.y > priceSize.y ? nameSize.y : priceSize.y;
        var above = topCenter.y - Gap - lineHeight;
        float y;
        if (above >= viewportTop + MarginY)
        {
            y = above;
        }
        else
        {
            y = bottomY + Gap;
            if (y + lineHeight > viewportBottom - MarginY) return false;
        }

        var minX = viewport.x + MarginX;
        var maxX = viewport.x + viewport.width - MarginX;
        var nameLeft = topCenter.x - CenterGap - nameSize.x;
        var priceLeft = topCenter.x + CenterGap;
        var priceRight = priceLeft + priceSize.x;

        var shift = 0f;
        if (nameLeft < minX) shift = minX - nameLeft;
        if (priceRight + shift > maxX) shift = maxX - priceRight;
        if (nameLeft + shift < minX || priceRight + shift > maxX) return false;

        // 整块平移后锚点仍须夹在名称右缘与价格左缘之间，否则文字会覆盖指示器。
        var nameRight = nameLeft + nameSize.x + shift;
        var shiftedPriceLeft = priceLeft + shift;
        if (nameRight > topCenter.x || shiftedPriceLeft < topCenter.x) return false;

        rects = new Rects
        {
            Name = new Rect(nameLeft + shift, y, nameSize.x, nameSize.y),
            Price = new Rect(shiftedPriceLeft, y, priceSize.x, priceSize.y),
        };
        return true;
    }
}
