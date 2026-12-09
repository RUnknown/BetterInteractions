using System;

namespace KingdomMod.BetterInteractions.Data;

/// <summary>
/// 交互文案的语言状态：游戏语言码判中英，两种中文共用中文表，其余语言落英文。
/// </summary>
/// <remarks>
/// 只保存判定结果，不读游戏类型；游戏语言码由装配入口从 <c>Language.current.languageCode</c> 读入后传入。
/// </remarks>
internal static class InteractionLocale
{
    private static string _code = string.Empty;
    private static bool _english = true;

    /// <summary>当前是否使用英文词条。</summary>
    internal static bool English => _english;

    /// <summary>当前生效的游戏语言码。</summary>
    internal static string Code => _code;

    /// <summary>语言码判中文：<c>zh</c>、<c>zh-*</c>（含 zh-hans / zh-hant）与 chinese 前缀。</summary>
    internal static bool IsChineseCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;
        var normalized = code.Trim().ToLowerInvariant().Replace('_', '-');
        return normalized == "zh" || normalized.StartsWith("zh-", StringComparison.Ordinal)
            || normalized.StartsWith("chinese", StringComparison.Ordinal);
    }

    /// <summary>同步游戏语言码，返回是否发生中↔英切换。</summary>
    internal static bool Sync(string code)
    {
        var next = code ?? string.Empty;
        var english = !IsChineseCode(next);
        if (string.Equals(next, _code, StringComparison.Ordinal) && english == _english) return false;
        _code = next;
        _english = english;
        return true;
    }
}
