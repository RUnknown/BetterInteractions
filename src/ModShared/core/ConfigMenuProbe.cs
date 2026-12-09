using System;
using System.Reflection;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace KingdomMod.ModShared.Core;

/// <summary>
/// 探测 BepInEx 配置管理器（<c>com.sinai.BepInExConfigManager</c>）的主菜单是否正占据屏幕。
/// <para>
/// 为什么必须探测而不是调层级：那个插件的界面是 uGUI（UniverseLib 的 Canvas）。走 IMGUI 的面板
/// 在 Unity 的渲染顺序里恒在 Screen Space Overlay Canvas 之后，所以只要菜单开着，任何 IMGUI 绘制
/// 都会压在它上面——<c>GUI.depth</c> 只在 IMGUI 之间排序，对 uGUI 完全无效。
/// 已迁 uGUI 的面板层级上本可自然让位，但「确实被盖住」还没有实机观感证据，故仍按本探测隐藏
/// 节点树。使用方的共同做法都是「菜单打开时不显示」。
/// </para>
/// <para>
/// 为什么用反射：本模块不硬依赖该插件（未安装时整段静默失效，不抛不刷日志）。读的是它自
/// v1.3.0 起公开的静态属性 <c>ConfigManager.UI.UIManager.ShowMenu</c>。属性/类型改名时本类
/// 自动退化为「永不隐藏」，只留一条日志（不会因此让界面消失或崩溃）。
/// </para>
/// <para>
/// 单一实现：使用方原先各持一份逐行同构的副本，修一份忘另一份的分叉已经发生过多次。
/// 现在各工程把本文件编进自己的程序集；每个程序集各有自己的静态状态与日志前缀（<see cref="Init"/>）。
/// </para>
/// </summary>
internal static class ConfigMenuProbe
{
    /// <summary>配置管理器插件 GUID（sinai 版；ManlyMarco 版是 com.bepis.bepinex.configurationmanager，未在目标环境验证）。</summary>
    private const string ManagerGuid = "com.sinai.BepInExConfigManager";

    /// <summary>承载菜单状态的管理器类型（public，反射不需要 InternalsVisibleTo）。</summary>
    private const string UiManagerTypeName = "ConfigManager.UI.UIManager";

    /// <summary>菜单可见性属性名（public static bool）。</summary>
    private const string ShowMenuPropertyName = "ShowMenu";

    /// <summary>未接线时的重试间隔（秒）。</summary>
    private const float RetryInterval = 5f;

    /// <summary>管理器已登记但 Instance 仍为空的等待次数上限（12 × 5s ≈ 1 分钟）。</summary>
    private const int MaxInstanceWaitAttempts = 12;

    /// <summary>首选读法：绑定成委托，调用零装箱（IMGUI 热路径不做每帧分配）。</summary>
    private static Func<bool> _read;

    /// <summary>委托绑定失败时的退路（读一次装箱一次，只在不支持 CreateDelegate 的宿主上发生）。</summary>
    private static PropertyInfo _fallback;

    /// <summary>探测已判定为不可用（未安装 / 类型或属性缺失 / 读取抛异常 / 扫描超限）：本会话不再尝试。</summary>
    private static bool _unavailable;

    private static float _nextTry;
    private static bool _logged;
    private static int _instanceWaitAttempts;
    private static string _prefix = string.Empty;
    private static ManualLogSource _log;

    /// <summary>帧内去重的时间戳与结果；每个插件程序集各持一份。</summary>
    private static float _probeTime = float.NegativeInfinity;
    private static bool _menuOpen;

    /// <summary>注入日志出口与前缀（各插件在 Load 时调一次；不调则探测静默）。</summary>
    public static void Init(string prefix, ManualLogSource log)
    {
        _prefix = prefix ?? string.Empty;
        _log = log;
    }

    /// <summary>
    /// 配置菜单是否打开。探测未接线或任何异常一律返回 false（= 不让位），
    /// 绝不让探测本身连累渲染或拖慢帧率。
    /// </summary>
    public static bool IsMenuOpen()
    {
        if (_unavailable) return false;
        if (_read == null && _fallback == null && !TryBind()) return false;
        try
        {
            return _read != null
                ? _read()
                : _fallback.GetValue(null) is bool open && open;
        }
        catch (Exception ex)
        {
            _unavailable = true;
            _read = null;
            _fallback = null;
            LogWarning("配置菜单探测失效（读取异常），本会话不再隐藏界面: " + ex.Message); // i18n-exempt: 日志
            return false;
        }
    }

    /// <summary>同一帧只探测一次（OnGUI 一帧内被调用多次，反射不该跟着翻倍）。</summary>
    public static bool MenuOpen()
    {
        var now = Time.unscaledTime;
        if (_probeTime == now) return _menuOpen;
        _probeTime = now;
        _menuOpen = ConfigMenuProbe.IsMenuOpen();
        return _menuOpen;
    }

    /// <summary>本帧缓存的菜单状态，供诊断行读取，避免再探一次。</summary>
    public static bool MenuOpenCached => _menuOpen;

    private static bool TryBind()
    {
        if (Time.unscaledTime < _nextTry) return false;
        _nextTry = Time.unscaledTime + RetryInterval;
        try
        {
            // BepInEx 在游戏首帧前完成全部插件加载：chainloader 可查时「表里没有这个 GUID」
            // 是终局结论。首次探测发生在 OnGUI（全部 Load 完成后），不需要全量扫程序集兜底。
            var chain = IL2CPPChainloader.Instance;
            if (chain?.Plugins == null)
            {
                _unavailable = true;
                LogWarning("chainloader 不可用，配置菜单探测关闭（界面不会再让位）"); // i18n-exempt: 日志
                return false;
            }
            if (!chain.Plugins.TryGetValue(ManagerGuid, out var info))
            {
                _unavailable = true;
                LogWarning("未安装配置管理器（chainloader 无该 GUID），本会话不再探测让位"); // i18n-exempt: 日志
                return false;
            }
            // Instance 为空说明管理器尚未完成 Load（或 Load 失败）。留有限次等待，
            // 不因一次加载顺序边缘就永久失去让位；上限后按失败处置。
            if (info?.Instance == null)
            {
                if (++_instanceWaitAttempts > MaxInstanceWaitAttempts)
                {
                    _unavailable = true;
                    LogWarning("配置管理器实例一直未就绪，本会话不再探测让位"); // i18n-exempt: 日志
                }
                return false;
            }
            var type = info.Instance.GetType().Assembly.GetType(UiManagerTypeName, false);
            if (type == null)
            {
                _unavailable = true;
                LogWarning("配置管理器已加载但找不到 UIManager 类型（插件版本已变？界面不会再让位）"); // i18n-exempt: 日志
                return false;
            }
            return Bind(type);
        }
        catch (Exception ex)
        {
            _unavailable = true;
            LogWarning("配置菜单探测失效（绑定异常），本会话不再隐藏界面: " + ex.Message); // i18n-exempt: 日志
            return false;
        }
    }

    private static bool Bind(Type type)
    {
        var prop = type.GetProperty(ShowMenuPropertyName, BindingFlags.Public | BindingFlags.Static);
        if (prop == null || prop.PropertyType != typeof(bool) || prop.GetMethod == null)
        {
            _unavailable = true;
            LogWarning("配置菜单探测未接线：UIManager 上找不到 ShowMenu（插件版本已变？界面不会再让位）"); // i18n-exempt: 日志
            return false;
        }

        try
        {
            _read = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), prop.GetMethod);
        }
        catch
        {
            _fallback = prop;
        }

        if (!_logged)
        {
            _logged = true;
            LogInfo("配置菜单探测已接线：菜单打开时隐藏界面（让位逻辑保留，与渲染后端无关）"); // i18n-exempt: 日志
        }
        return true;
    }

    private static void LogWarning(string message) => _log?.LogWarning(_prefix + " " + message);
    private static void LogInfo(string message) => _log?.LogInfo(_prefix + " " + message);
}
