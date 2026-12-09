namespace KingdomMod.BetterInteractions.Data;

/// <summary>
/// 本插件自有的价格侧文案：只含币种显示名，不含“免费”词条。
/// </summary>
internal static class InteractionText
{
    private static bool _english = true;

    /// <summary>按系统语言选内置中英表；无配置项。</summary>
    internal static void Configure(bool english)
    {
        _english = english;
    }

    /// <summary>币种枚举名 → 内置显示名；未覆盖的原样返回。</summary>
    internal static string Currency(string currency)
    {
        if (_english)
        {
            switch (currency ?? string.Empty)
            {
                case "Coins": return "Coins";
                case "Gems": return "Gems";
                case "Crown": return "Crown";
                case "Skulls": return "Skulls";
                case "Shades": return "Shades";
                case "Merchandise": return "Goods";
                case "Candle": return "Candle";
                case "Egg": return "Egg";
                default: return currency ?? string.Empty;
            }
        }
        switch (currency ?? string.Empty)
        {
            case "Coins": return "金币";
            case "Gems": return "宝石";
            case "Crown": return "王冠";
            case "Skulls": return "骷髅";
            case "Shades": return "灵魂";
            case "Merchandise": return "货物";
            case "Candle": return "蜡烛";
            case "Egg": return "蛋";
            default: return currency ?? string.Empty;
        }
    }

    /// <summary>正数价格文案；零价留空，只显示名称。</summary>
    internal static string Price(int price, string currency)
        => price > 0 ? price + " " + Currency(currency) : string.Empty;
}
