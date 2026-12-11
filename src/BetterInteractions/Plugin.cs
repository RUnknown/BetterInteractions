using System;
using System.Globalization;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingdomMod.BetterInteractions.Data;
using KingdomMod.ModShared.Core;
using KingdomMod.ModShared.Ktc;

namespace KingdomMod.BetterInteractions;

/// <summary>
/// 更好的交互插件入口：长按续买与附近交互标签始终同时启用。
/// </summary>
/// <remarks>
/// 本插件零配置、零自有数据文件；不读任何外部配置键。
/// </remarks>
[BepInPlugin(Plugin.PluginGuid, Plugin.PluginName, Plugin.PluginVersion)]
public sealed class Plugin : BasePlugin
{
    /// <summary>插件 GUID，也是 Harmony 实例的唯一标识。</summary>
    public const string PluginGuid = "com.runknown.BetterInteractions";

    /// <summary>程序集名、目录名与配置目录名。</summary>
    public const string ModId = "BetterInteractions";

    /// <summary>显示名（不参与标识）。</summary>
    public const string PluginName = "更好的交互";

    /// <summary>当前版本；与工程文件 <c>Version</c> 保持一致。</summary>
    public const string PluginVersion = "1.0.2";

    /// <summary>本插件持有的 Harmony 实例；宿主最终卸载时按 GUID 撤销。</summary>
    internal static Harmony Harmony;

    /// <summary>当前插件实例，供宿主写日志。</summary>
    internal static Plugin Instance;

    /// <summary>装配共享日志、补丁与宿主。</summary>
    public override void Load()
    {
        Instance = this;
        ConfigMenuProbe.Init("[BetterInteractions]", Log);
        CardStyles.Configure(Log, ModId);
        InteractionLocale.Sync(ReadGameLanguage());
        MapNames.Configure(
            key => SharedName(key, InteractionLocale.English, key),
            (key, fallback) => SharedName(key, InteractionLocale.English, fallback),
            (key, arg) => string.Format(CultureInfo.InvariantCulture, SharedName(key, InteractionLocale.English, key), arg));
        Harmony = new Harmony(PluginGuid);
        HoldBuy.Initialize();
        try
        {
            Harmony.PatchAll(typeof(HoldBuyPatch));
        }
        catch (System.Exception ex)
        {
            Log.LogError("[BetterInteractions] 补丁注入失败：" + ex); // i18n-exempt: 日志
        }
        AddComponent<BetterInteractionsHost>();
    }

    /// <summary>读取游戏当前语言码；不可用时返回空串（按英文兜底）。</summary>
    /// <remarks>对应 <c>Language.current.languageCode</c>，随游戏菜单语言切换而变化。</remarks>
    internal static string ReadGameLanguage()
    {
        try
        {
            var texts = global::Language.current;
            return texts ? texts.languageCode : string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static string SharedName(string key, bool english, string fallback)
    {
        if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;
        return MapNameTexts.TryGet(key, english, out var text) ? text : (fallback ?? key);
    }
}
