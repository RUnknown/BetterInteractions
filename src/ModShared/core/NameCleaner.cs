using System;

namespace KingdomMod.ModShared.Core;

/// <summary>
/// 游戏对象名清洗（去 Unity 运行时后缀）。真机实证：KTC 的实体名普遍带 `(Clone)`
/// （`Horse Regular(Clone)` / `Castle4(Clone)` / `ShopHammer(Clone)`），直接展示既占用卡片宽度
/// 又无信息量。
/// 纯静态算法——无游戏与 Unity 依赖，可直接做截取式测试。
/// 纪律：只剥离已知的运行时后缀（未知括号段视为名的一部分，不丢事实）；
/// 数据侧（通道）调用——卡片的认知面不因此增加（呈现准备封在 Data 层）。
/// </summary>
internal static class NameCleaner
{
    private static readonly string[] RuntimeSuffixes = { "(Clone)", "(Instance)" };

    /// <summary>清洗对象名：循环剥离末尾的已知运行时后缀（可能叠加）。</summary>
    internal static string Clean(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        var name = raw;
        while (true)
        {
            var trimmed = false;
            foreach (var suffix in RuntimeSuffixes)
            {
                if (!name.EndsWith(suffix, StringComparison.Ordinal)) continue;
                var stripped = name.Substring(0, name.Length - suffix.Length).TrimEnd();
                if (stripped.Length == 0) return raw; // 全是后缀（异常名）——原样返回，不制造空名
                name = stripped;
                trimmed = true;
                break;
            }
            if (!trimmed) return name;
        }
    }
}
