using System;
using KingdomMod.BetterInteractions.Data;
using KingdomMod.ModShared.Core;
using UnityEngine;

namespace KingdomMod.BetterInteractions.Hud;

/// <summary>
/// 附近交互标签：每个正常 Repaint 逐槽绘制名称与价格，缓存只在文本变化时重建。
/// </summary>
internal sealed class NearbyLabel
{
    private const float FadeSeconds = 0.15f;
    private const float RetrySeconds = 1f;

    private readonly NearbyAnchorResult[] _buffer = new NearbyAnchorResult[NearbyAnchor.Slots];
    private readonly NearbyAnchorResult[] _last = new NearbyAnchorResult[NearbyAnchor.Slots];
    private readonly bool[] _hasAnchor = new bool[NearbyAnchor.Slots];
    private readonly GUIContent[] _nameContent = new GUIContent[NearbyAnchor.Slots];
    private readonly GUIContent[] _priceContent = new GUIContent[NearbyAnchor.Slots];
    private readonly Vector2[] _nameSize = new Vector2[NearbyAnchor.Slots];
    private readonly Vector2[] _priceSize = new Vector2[NearbyAnchor.Slots];
    private readonly float[] _alpha = new float[NearbyAnchor.Slots];
    private readonly bool[] _ready = new bool[NearbyAnchor.Slots];
    private readonly string[] _keyName = new string[NearbyAnchor.Slots];
    private readonly string[] _keyCurrency = new string[NearbyAnchor.Slots];
    private readonly int[] _keyPrice = new int[NearbyAnchor.Slots];

    private int _generation = -1;
    private bool _stopped;
    private float _retryAt;
    private int _faults;
    private float _lastTime = -1f;

    /// <summary>会话代次变化时先清缓存，避免新局首帧画出上一局的标签。</summary>
    /// <remarks>绘制异常只暂停一个冷却窗口后重试，不永久停绘；日志累计计数节流。</remarks>
    internal void Draw(int generation)
    {
        if (generation != _generation) Reset(generation);
        if (_stopped)
        {
            if (Time.realtimeSinceStartup < _retryAt) return;
            _stopped = false;
        }
        try
        {
            NearbyAnchor.Collect(_buffer, _hasAnchor);
            var now = Time.realtimeSinceStartup;
            var delta = _lastTime < 0f ? 0f : now - _lastTime;
            _lastTime = now;
            var step = delta / FadeSeconds;
            for (var slot = 0; slot < NearbyAnchor.Slots; slot++)
            {
                var anchored = _hasAnchor[slot];
                if (anchored)
                {
                    _last[slot] = _buffer[slot];
                    UpdateText(slot, in _buffer[slot]);
                }
                var target = anchored && _nameContent[slot] != null ? 1f : 0f;
                _alpha[slot] = MoveTowards(_alpha[slot], target, step);
                if (_alpha[slot] <= 0.004f || _nameContent[slot] == null) continue;
                DrawOne(slot);
            }
        }
        catch (Exception ex)
        {
            _stopped = true;
            _retryAt = Time.realtimeSinceStartup + RetrySeconds;
            _faults++;
            if (_faults == 1 || _faults % 30 == 0)
                Plugin.Instance?.Log.LogError("[BetterInteractions] 附近标签绘制异常（累计 " + _faults + " 次）：" + ex.Message); // i18n-exempt: 日志
        }
    }

    /// <summary>清空逐槽缓存与锚点帧缓存。</summary>
    internal void Reset() => Reset(_generation);

    private void Reset(int generation)
    {
        _generation = generation;
        _stopped = false;
        _retryAt = 0f;
        _faults = 0;
        _lastTime = -1f;
        NearbyAnchor.Reset();
        Array.Clear(_hasAnchor, 0, _hasAnchor.Length);
        Array.Clear(_ready, 0, _ready.Length);
        Array.Clear(_alpha, 0, _alpha.Length);
        Array.Clear(_nameContent, 0, _nameContent.Length);
        Array.Clear(_priceContent, 0, _priceContent.Length);
        Array.Clear(_nameSize, 0, _nameSize.Length);
        Array.Clear(_priceSize, 0, _priceSize.Length);
        Array.Clear(_keyName, 0, _keyName.Length);
        Array.Clear(_keyCurrency, 0, _keyCurrency.Length);
        Array.Clear(_keyPrice, 0, _keyPrice.Length);
    }

    private void DrawOne(int slot)
    {
        var r = _last[slot];
        if (!NearbyLabelLayout.TryPlace(r.TopCenter, r.BottomY, _nameSize[slot], _priceSize[slot],
            r.Viewport, r.ViewportTop, r.ViewportBottom, out var rects)) return;
        var shadowAlpha = TextDraw.ShadowAlpha * _alpha[slot];
        TextDraw.DrawShadow(rects.Name, _nameContent[slot], CardStyles.Small, new Color(0f, 0f, 0f, shadowAlpha));
        TextDraw.DrawShadow(rects.Price, _priceContent[slot], CardStyles.Small, new Color(0f, 0f, 0f, shadowAlpha));
        TextDraw.DrawText(rects.Name, _nameContent[slot], CardStyles.Small, new Color(1f, 1f, 1f, _alpha[slot]));
        TextDraw.DrawText(rects.Price, _priceContent[slot], CardStyles.Small, new Color(1f, 1f, 1f, _alpha[slot]));
    }

    /// <summary>文本按值比较，未变化时不重建 GUIContent。</summary>
    private void UpdateText(int slot, in NearbyAnchorResult result)
    {
        if (_ready[slot] && result.Price == _keyPrice[slot]
            && string.Equals(result.Name, _keyName[slot], StringComparison.Ordinal)
            && string.Equals(result.Currency, _keyCurrency[slot], StringComparison.Ordinal)) return;
        _ready[slot] = true;
        _keyName[slot] = result.Name;
        _keyPrice[slot] = result.Price;
        _keyCurrency[slot] = result.Currency;

        var name = result.Name ?? string.Empty;
        _nameContent[slot] = new GUIContent(name);
        _priceContent[slot] = new GUIContent(InteractionText.Price(result.Price, result.Currency));
        _nameSize[slot] = CardStyles.Small.CalcSize(_nameContent[slot]);
        _priceSize[slot] = CardStyles.Small.CalcSize(_priceContent[slot]);
    }

    /// <summary>带符号的定速逼近。</summary>
    private static float MoveTowards(float current, float target, float step)
    {
        if (step <= 0f) return current;
        if (current < target) return current + step > target ? target : current + step;
        if (current > target) return current - step < target ? target : current - step;
        return target;
    }
}
