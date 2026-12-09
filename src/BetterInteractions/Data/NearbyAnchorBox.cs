namespace KingdomMod.BetterInteractions.Data;

/// <summary>指示器外接矩形累加器：多枚圆点、可能两行，纯算术。</summary>
internal struct NearbyAnchorBox
{
    private float _minX;
    private float _maxX;
    private float _topY;
    private float _bottomY;

    /// <summary>已累加的点数。</summary>
    internal int Count;

    /// <summary>是否至少有一个点。</summary>
    internal bool HasAny => Count > 0;

    /// <summary>水平中线。</summary>
    internal float CenterX => (_minX + _maxX) * 0.5f;

    /// <summary>整摞顶边（GUI y 最小）。</summary>
    internal float TopY => _topY;

    /// <summary>整摞底边（GUI y 最大）。</summary>
    internal float BottomY => _bottomY;

    /// <summary>累加一个已投影到 GUI 坐标的点。</summary>
    internal void Add(float x, float y)
    {
        if (Count == 0)
        {
            _minX = x;
            _maxX = x;
            _topY = y;
            _bottomY = y;
        }
        else
        {
            if (x < _minX) _minX = x;
            if (x > _maxX) _maxX = x;
            if (y < _topY) _topY = y;
            if (y > _bottomY) _bottomY = y;
        }
        Count++;
    }
}
