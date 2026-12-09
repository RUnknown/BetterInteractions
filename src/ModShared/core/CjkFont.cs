using System;
using BepInEx.Logging;
using UnityEngine;

namespace KingdomMod.ModShared.Core;

/// <summary>
/// 各插件面板共用的中文字体解析：Unity 内置默认字体 → 游戏资源字体 → 系统字体 → 皮肤字体。
/// </summary>
/// <remarks>
/// <para>
/// 单源的理由：各插件过去各写一份同样的退化链，游戏更新后一起踩同一个坑
/// （新版 Resources 里没有 <c>NotoSansSC-Regular</c>），修一处漏一处。这里按程序集各持一份
/// 静态状态，行为一致、改动只在一处。
/// </para>
/// <para>
/// 首位是 <c>Font.GetDefault()</c> 而不是游戏资源：那是 Unity 内置的动态字体，字形不在 cmap 里时
/// 由文本引擎走 OS 回退——IMGUI 在没有显式 font 时用的就是它，附近标签能显示中文而 uGUI 面板
/// 空白，差别只在「有没有把这个字体对象交给文本组件」。给 uGUI 同一个对象，两条链的字形与度量
/// 才一致。资源字体（<c>fonts/Kingdom</c>，游戏标题美术字）退为兜底：它有中文 cmap，但行高偏小、
/// 数字笔画细。
/// </para>
/// <para>
/// 每个候选都打一行探测日志——「有资产却用不上」必须留下痕迹，不能静默降级。
/// </para>
/// </remarks>
internal static class CjkFont
{
    private static Font _font;
    private static int _attempts;
    private static bool _verbose;
    private const int MaxAttempts = 3;

    /// <summary>中文正文字体候选。</summary>
    /// <remarks>
    /// 只有 <c>fonts/Kingdom</c> 族是 Resources 里的经典 Font：<c>fonts/notosanssc-medium</c>
    /// 在 ResourceManager 表里有名字却 Load 不到（它只以 TMP 资产存在），<c>fonts/notosans-medium</c>
    /// 能 Load 但对象不是 Font。两者留在表头是为了下一次游戏更新若把它们放回来能自动接管，
    /// 代价只是每次启动多两行「不存在 / 非经典 Font」的探测日志。
    /// </remarks>
    private static readonly string[] TextCandidates =
    {
        "fonts/notosanssc-medium",
        "fonts/notosans-medium",
        "fonts/Kingdom",
        "fonts/KingdomMenu",
    };

    /// <summary>字形体检用字：常用汉字 + 阿拉伯数字（数字是面板里最容易露馅的一类）。</summary>
    private static readonly char[] ProbeChars = { '边', '境', '币', '骑', '墙', '塔', '0', '1', '8' };

    /// <summary>解析字体（成功即缓存；失败有限重试）。<paramref name="tag"/> 只用于日志前缀。</summary>
    /// <remarks>
    /// 失败不永久缓存：解析依赖 <c>GUI</c> 与 <c>Resources</c> 的可用时机，首次调用若早于它们就绪，
    /// 缓存 null 会让整场游戏无字可画。重试上限 3 次，探测细节只在第一次打印，避免刷屏。
    /// </remarks>
    internal static Font Resolve(int size, ManualLogSource log, string tag)
    {
        if (_font != null) return _font;
        if (_attempts >= MaxAttempts) return null;

        _attempts++;
        _verbose = _attempts == 1;

        // 首位：Unity 内置动态字体。IMGUI 在没有显式 font 时用的就是它（靠 OS 回退显示中文），
        // uGUI 的 UI.Text 拿到同一个对象才能得到同样的字形与度量。
        try
        {
            var builtin = Font.GetDefault();
            if (builtin != null && Usable(builtin, "Font.GetDefault", size, log, tag, requireCmap: false))
            {
                log?.LogInfo($"[{tag}] 字体来源=Font.GetDefault（内置动态字体，中文靠 OS 回退）"); // i18n-exempt: 日志
                return _font = builtin;
            }
        }
        catch (Exception ex)
        {
            if (_verbose) log?.LogInfo($"[{tag}] Font.GetDefault 不可用：{ex.GetType().Name}"); // i18n-exempt: 日志
        }

        var font = TryResources(TextCandidates, size, log, tag);
        if (font != null) return font;

        // 系统字体：API 在 UnityEngine.TextRenderingModule 里存在，但本作运行期抛
        // NotSupportedException（IL2CPP 侧没实现 OS 字体枚举），换作别的游戏版本时仍可能生效。
        foreach (var sys in new[] { "Microsoft YaHei", "SimHei", "SimSun" })
        {
            try
            {
                var f = Font.CreateDynamicFontFromOSFont(sys, size);
                if (f == null) continue;
                if (!Usable(f, sys, size, log, tag, requireCmap: false)) continue;
                log?.LogInfo($"[{tag}] 字体来源=系统字体 {sys}"); // i18n-exempt: 日志
                return _font = f;
            }
            catch (Exception ex)
            {
                if (_verbose) log?.LogInfo($"[{tag}] 系统字体 {sys} 不可用：{ex.GetType().Name}"); // i18n-exempt: 日志
                break;
            }
        }

        // 最后的兜底：沿用游戏皮肤自己的字体。留 null 会让 GUIStyle 没有字体、整块面板空白，
        // 那种失败比「字体不理想」严重得多。
        var skinFont = GUI.skin != null ? GUI.skin.font : null;
        if (skinFont != null)
        {
            log?.LogWarning($"[{tag}] 未找到中文字体，回退皮肤默认字体 {skinFont.name}（观感可能不佳，但不会空白）"); // i18n-exempt: 日志
            return _font = skinFont;
        }

        log?.LogError($"[{tag}] 未找到任何可用字体：面板文字将无法显示"); // i18n-exempt: 日志
        return null;
    }

    /// <summary>按名字顺序试游戏自带资源。</summary>
    /// <remarks>
    /// 必须用泛型 <c>Resources.Load&lt;Font&gt;</c>：本作 IL2CPP 下 <c>Resources.Load(name) as Font</c>
    /// 转换失败（拿回来的是 <c>UnityEngine.Object</c> 包装），用非泛型判断会把唯一的经典字体判成
    /// 「无可用源字体」，面板随即整块空白。失败时也不再补一次非泛型 Load 取类型——那会把候选表里
    /// 的 TMP 资产（含 SDF 图集）真加载进内存，只为打一行日志。
    /// </remarks>
    private static Font TryResources(string[] names, int size, ManualLogSource log, string tag)
    {
        foreach (var name in names)
        {
            try
            {
                var font = Resources.Load<Font>(name);
                if (font == null)
                {
                    if (_verbose) log?.LogInfo($"[{tag}] 字体探测 {name}：未命中（不存在或不是经典 Font）"); // i18n-exempt: 日志
                    continue;
                }

                if (!Usable(font, name, size, log, tag)) continue;
                log?.LogInfo($"[{tag}] 字体来源={name}"); // i18n-exempt: 日志
                return _font = font;
            }
            catch (Exception ex)
            {
                if (_verbose) log?.LogInfo($"[{tag}] 字体探测 {name} 失败：{ex.GetType().Name}"); // i18n-exempt: 日志
            }
        }
        return null;
    }

    /// <summary>字体体检：探针宽/行高必过；<paramref name="requireCmap"/> 时再查字形覆盖。</summary>
    /// <remarks>
    /// <para>
    /// 探针用 <c>new GUIStyle()</c> 而不是拷贝 <c>GUI.skin.label</c>：<c>GUI.skin</c> 在 OnGUI 之外
    /// 为 null，拷贝它会把「解析时机」变成失败源（首次调用早于 OnGUI 就整条链失败）。体检只需要
    /// 字体与字号，不依赖任何皮肤默认值。
    /// </para>
    /// <para>
    /// 动态字体（<c>Font.GetDefault</c> 与 OS 字体）的字形由文本引擎按需回退，cmap 里本来就没有汉字，
    /// 对它们查 <c>HasCharacter</c> 一律返回 false——那是误判，不是证据。探针宽能算出来就说明引擎
    /// 已经能取到字形。静态资源字体（Kingdom 族）相反：cmap 就是它的全部覆盖，必须查。
    /// </para>
    /// </remarks>
    private static bool Usable(Font f, string name, int size, ManualLogSource log, string tag, bool requireCmap = true)
    {
        try
        {
            var probe = new GUIStyle { font = f, fontSize = size, wordWrap = false };
            var w = probe.CalcSize(new GUIContent("统治")).x; // i18n-exempt: 内部测量探针，不展示
            var lh = probe.lineHeight;
            if (w < 6f || lh < 6f)
            {
                if (_verbose) log?.LogWarning($"[{tag}] 字体 {name} 指标异常（探针宽 {w:F1} / 行高 {lh:F1}），拒用"); // i18n-exempt: 日志
                return false;
            }
            if (!requireCmap) return true;
            foreach (var c in ProbeChars)
            {
                if (f.HasCharacter(c)) continue;
                if (_verbose) log?.LogWarning($"[{tag}] 字体 {name} 缺字形 '{c}'，拒用"); // i18n-exempt: 日志
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            if (_verbose) log?.LogWarning($"[{tag}] 字体 {name} 体检失败: {ex.Message}"); // i18n-exempt: 日志
            return false;
        }
    }
}
