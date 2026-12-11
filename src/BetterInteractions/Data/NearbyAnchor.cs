using System;
using KingdomMod.ModShared.Core;
using KingdomMod.ModShared.Ktc;
using UnityEngine;

namespace KingdomMod.BetterInteractions.Data;

/// <summary>
/// 附近交互标签锚点：从原生货币指示器取位置、价格与名称，按槽位投影。
/// </summary>
/// <remarks>
/// 名称走共享 MapNameTexts（经 MapNames 注入），不读用户自定义 Language cfg。
/// 帧缓存按 <c>Time.unscaledTime</c>；Reset 必须同时清时间与结果，防止同刻重放旧帧。
/// </remarks>
internal static class NearbyAnchor
{
    /// <summary>同机玩家槽位数。</summary>
    internal const int Slots = 2;

    private const int MaxIcons = 128;
    private const int ResolveBudgetPerFrame = 16;
    private const float IncompleteRetrySeconds = 0.25f;

    private static float _cachedTime = float.NegativeInfinity;
    private static readonly NearbyAnchorResult[] Cached = new NearbyAnchorResult[Slots];
    private static readonly bool[] CachedHasResult = new bool[Slots];
    private static readonly Identity[] _identity = new Identity[Slots];

    /// <summary>收集本机各槽位当前选中 payable 的锚点；绝不抛异常。</summary>
    internal static void Collect(NearbyAnchorResult[] buffer, bool[] hasResult)
    {
        if (buffer == null || hasResult == null || buffer.Length < Slots || hasResult.Length < Slots) return;
        var time = Time.unscaledTime;
        if (time == _cachedTime)
        {
            for (var i = 0; i < Slots; i++)
            {
                buffer[i] = Cached[i];
                hasResult[i] = CachedHasResult[i];
            }
            return;
        }
        _cachedTime = time;
        for (var i = 0; i < hasResult.Length; i++) hasResult[i] = false;
        try
        {
            CollectCore(buffer, hasResult, time);
        }
        catch (Exception)
        {
            for (var i = 0; i < hasResult.Length; i++) hasResult[i] = false;
        }
        for (var i = 0; i < Slots; i++)
        {
            Cached[i] = buffer[i];
            CachedHasResult[i] = hasResult[i];
        }
    }

    private static void CollectCore(NearbyAnchorResult[] buffer, bool[] hasResult, float now)
    {
        var m = Managers._Inst;
        if (!m || !m.game) return;
        var kingdom = m.kingdom;
        if (kingdom == null) return;
        var split = ScreenViewport.IsLocalSplit(kingdom, m.game);
        Add(m.game, kingdom.playerOne, 0, split, buffer, hasResult, now);
        Add(m.game, kingdom.playerTwo, 1, split, buffer, hasResult, now);
    }

    private static bool Add(Game game, Player player, int slot, bool split,
        NearbyAnchorResult[] buffer, bool[] hasResult, float now)
    {
        if (!player) return false;
        var local = player.hasLocalAuthority;
        var active = player.gameObject.activeInHierarchy;
        if (!active || !local || slot >= buffer.Length) return false;

        var payable = player.selectedPayable;
        if (!payable) return false;
        var playerId = player.playerId;
        if (!InteractionTarget.HasVisibleIcons(player, payable)) return false;
        var icons = playerId == 0 ? payable._coinIndicatorsP1 : payable._coinIndicatorsP2;
        var expected = icons.Count;

        var camera = ScreenViewport.CameraFor(game, slot == 1);
        if (!ScreenViewport.IsUsable(camera)) return false;
        var screenRect = ScreenViewport.Of(camera, slot, split);
        if (screenRect.width < Screen.width * 0.25f || screenRect.height < Screen.height * 0.25f) return false;

        var price = payable.Price;
        var limit = expected > MaxIcons ? MaxIcons : expected;
        var pointer = payable.Pointer.ToInt64();
        var id = _identity[slot];
        var fresh = false;
        if (id.Target != pointer || id.Count != expected || id.Price != price || id.Split != split)
        {
            id = default;
            fresh = true;
        }

        var needResolve = id.Icons == null
            || (id.Resolved < limit && !id.Incomplete)
            || (id.Incomplete && now >= id.RetryAt);
        if (needResolve)
        {
            _identity[slot] = id = ResolveIdentity(payable, playerId, expected, price, limit, split, now, id);
            fresh = true;
        }

        var box = new NearbyAnchorBox();
        if (!ProjectIcons(ref box, id.Icons, camera, screenRect) && !fresh && !id.Partial
            && (!id.Incomplete || now >= id.RetryAt))
        {
            _identity[slot] = id = ResolveIdentity(payable, playerId, expected, price, limit, split, now, id);
            box = default;
            ProjectIcons(ref box, id.Icons, camera, screenRect);
        }
        if (!box.HasAny) return false;

        buffer[slot] = new NearbyAnchorResult
        {
            TopCenter = new Vector2(box.CenterX, box.TopY),
            BottomY = box.BottomY,
            Viewport = screenRect,
            ViewportTop = Screen.height - (screenRect.y + screenRect.height),
            ViewportBottom = Screen.height - screenRect.y,
            Name = id.Name,
            Price = price,
            Currency = id.Currency,
        };
        hasResult[slot] = true;
        return true;
    }

    /// <summary>分片解析一次身份：指示器引用、显示名与币种。</summary>
    /// <remarks>显示名与币种只随目标变化；分片续解析复用已算好的名字链，不重跑类型反射与族查找。</remarks>
    private static Identity ResolveIdentity(Payable payable, int playerId, int expected, int price,
        int limit, bool split, float now, Identity id)
    {
        if (id.Icons == null || id.Icons.Length != limit)
        {
            id.Icons = new Transform[limit];
            id.Resolved = 0;
        }
        var start = id.Resolved;
        var end = Math.Min(limit, start + ResolveBudgetPerFrame);
        var hole = false;
        var firstHole = -1;
        for (var i = start; i < end; i++)
        {
            try { id.Icons[i] = payable.GetIndicatorTransform(playerId, i); }
            catch (Exception) { id.Icons[i] = null; }
            if (!id.Icons[i]) { hole = true; if (firstHole < 0) firstHole = i; }
        }
        id.Resolved = hole ? firstHole : end;
        if (id.Name == null)
        {
            var raw = NameCleaner.Clean(payable.name);
            id.Name = MapNames.DisplayName(payable.GetIl2CppType().Name, raw);
            id.Currency = payable.Currency.ToString();
        }
        id.Target = payable.Pointer.ToInt64();
        id.Count = expected;
        id.Price = price;
        id.Split = split;
        id.Incomplete = hole;
        id.Partial = end < limit;
        id.RetryAt = hole ? now + IncompleteRetrySeconds : (id.Partial ? now : 0f);
        return id;
    }

    /// <summary>逐枚投影；返回 false 表示缓存引用已死，需要重解析。</summary>
    private static bool ProjectIcons(ref NearbyAnchorBox box, Transform[] icons, Camera camera, Rect screenRect)
    {
        var alive = true;
        for (var i = 0; i < icons.Length; i++)
        {
            try
            {
                var t = icons[i];
                if (!t)
                {
                    alive = false;
                    continue;
                }
                var go = t.gameObject;
                if (!go || !go.activeInHierarchy) continue;
                var vp = camera.WorldToViewportPoint(t.position);
                if (!StaminaProjection.TryProject(vp, screenRect, Screen.height, out var gui)) continue;
                box.Add(gui.x, gui.y);
            }
            catch (Exception)
            {
                continue;
            }
        }
        return alive;
    }

    /// <summary>清空帧缓存与身份缓存，保证同一 unscaledTime 下不重放上一局结果。</summary>
    internal static void Reset()
    {
        _cachedTime = float.NegativeInfinity;
        for (var i = 0; i < Slots; i++)
        {
            Cached[i] = default;
            CachedHasResult[i] = false;
            _identity[i] = default;
        }
    }

    private struct Identity
    {
        internal long Target;
        internal int Count;
        internal int Price;
        internal bool Split;
        internal Transform[] Icons;
        internal int Resolved;
        internal bool Partial;
        internal bool Incomplete;
        internal float RetryAt;
        internal string Name;
        internal string Currency;
    }
}

/// <summary>一个槽位的锚点包：几何、文案与投影计数。</summary>
internal struct NearbyAnchorResult
{
    /// <summary>整摞顶边中心（GUI 坐标）。</summary>
    public Vector2 TopCenter;

    /// <summary>整摞底边（GUI y）。</summary>
    public float BottomY;

    /// <summary>所属相机视口（屏幕坐标）。</summary>
    public Rect Viewport;

    /// <summary>视口顶边的 GUI y。</summary>
    public float ViewportTop;

    /// <summary>视口底边的 GUI y。</summary>
    public float ViewportBottom;

    /// <summary>显示名。</summary>
    public string Name;

    /// <summary>价格（指示器个数）。</summary>
    public int Price;

    /// <summary>币种枚举名。</summary>
    public string Currency;
}
