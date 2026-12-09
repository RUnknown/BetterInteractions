using System;
using BepInEx.Logging;
using UnityEngine;

namespace KingdomMod.ModShared.Core;

/// <summary>
/// 共享视觉样式：惰性构建的纯色填充与文字样式（禁止每帧 new GUIStyle；视觉基线的单点）。
/// </summary>
/// <remarks>
/// <para>
/// 字体解析不在这里：<see cref="CjkFont.Resolve"/> 是各插件的单源（首选 Unity 内置动态字体，
/// 备用游戏资源字体，退化顺序与理由见该类）。本类只负责把解析结果挂到样式上。
/// 文字色为羊皮纸米白；纯色填充供 <c>GUI.Box</c> 使用（本作无 <c>GUI.DrawTexture</c>，色块一律 <c>GUI.Box</c> + <c>GUI.color</c>）。色板与框体令牌见本类常量。
/// </para>
/// <para>
/// Zpix 像素字体实测否决（IMGUI 下读错字形、指标归零、FPS 崩），
/// 勿加回链路。
/// </para>
/// </remarks>
internal static class CardStyles
{
    private static ManualLogSource _log;
    private static string _tag = "ModShared";

    /// <summary>注入日志与标签；未配置时静默，使用保守 tag。</summary>
    internal static void Configure(ManualLogSource log, string tag)
    {
        _log = log;
        _tag = string.IsNullOrEmpty(tag) ? "ModShared" : tag;
    }
    private static GUIStyle _text;
    private static GUIStyle _small;
    private static GUIStyle _mapLabel;
    private static GUIStyle _tiny;
    private static GUIStyle _fill;

    /// <summary>文字样式（含中文字体解析）。</summary>
    internal static GUIStyle Text
    {
        get
        {
            Ensure();
            return _text;
        }
    }

    /// <summary>纯色填充样式（GUI.Box + GUI.color）。</summary>
    internal static GUIStyle Fill
    {
        get
        {
            Ensure();
            return _fill;
        }
    }

    /// <summary>地图点位标签样式（比 <see cref="Small"/> 低一档——密集簇要同排多容几枚才不互相挤开）。
    /// 专用带内的移动 POI 文字同用本档：它就是点位标签，量宽与实绘必须同款。</summary>
    internal static GUIStyle MapLabel
    {
        get
        {
            Ensure();
            return _mapLabel;
        }
    }

    /// <summary>小号文字样式（附近交互卡名称/价格、地图加载中占位字——非地图点位标签面）。</summary>
    internal static GUIStyle Small
    {
        get
        {
            Ensure();
            return _small;
        }
    }

    /// <summary>
    /// 微号文字样式（13px；专用带内敌群计数与 1P/2P 改用——
    /// 「图标正下方的小字数字」，比 16px 标签低一档，行盒也更矮，正好嵌进数字子行）。
    /// </summary>
    internal static GUIStyle Tiny
    {
        get
        {
            Ensure();
            return _tiny;
        }
    }

    /// <summary>小号字号（附近交互卡名称/价格、地图加载中占位字——16px；地图点位标签另用 MapLabelSize）。</summary>
    private const int SmallSize = 16;

    /// <summary>地图点位标签字号（14px——地图点位标签专用档：密集簇同排多容几枚的收益；
    /// 不与 Small 合并，那一档还服务附近交互卡与地图加载中占位字。</summary>
    private const int MapLabelSize = 14;

    /// <summary>微号字号（专用带内的敌群计数与 1P/2P——「图标正下方的小字」）。</summary>
    private const int TinySize = 13;

    /// <summary>
    /// 正文文字宽度（卡片「宽度贴文」用：<c>DefaultSize</c> = 文字宽 + 左右各 10px 预留，
    /// 左右两侧预留相同空间）。
    /// 纪律：调用方只在文本重建分支测量（与文本缓存同键），不进每帧路径——稳态零分配。
    /// </summary>
    internal static float Measure(string text) => Text.CalcSize(new GUIContent(text)).x;

    /// <summary>羊皮纸米白（正文；共享面板同令牌 colors.parchment）。</summary>
    internal static readonly Color TextColor = new Color(0.93f, 0.90f, 0.82f);

    /// <summary>卡片底：纯黑 <c>#000000</c>（colors.earth-black）。底更实，压得住游戏画面的噪点。</summary>
    internal static readonly Color Ground = new Color(0f, 0f, 0f);

    /// <summary>框线与描边：<c>#755031</c>（colors.deadwood-brown）。在纯黑底上分明。</summary>
    internal static readonly Color Border = new Color(0.459f, 0.314f, 0.192f);

    /// <summary>顶线与强调：亮黄 <c>#FFE847</c>（colors.crown-gold），用于饱食倒计线与顶饰。</summary>
    internal static readonly Color CrownGold = new Color(1f, 0.91f, 0.278f);

    // ---- 耐力条令牌（色值取自既有色板，仅新增一个告警色） ----

    /// <summary>
    /// 耐力条常态填充：深绿 <c>#008040</c>（colors.grass-green）。
    /// 比浅绿沉，与告警红、饱食深绿拉开层次。
    /// </summary>
    internal static readonly Color Stamina = new Color(0f, 0.502f, 0.251f);

    /// <summary>余烬红（低耐力告警填充；colors.ember-red）。</summary>
    internal static readonly Color StaminaLow = new Color(0.77f, 0.33f, 0.23f);

    /// <summary>旧麻绳（疲劳态填充——黯淡表示「跑不动」；colors.hemp-rope）。</summary>
    internal static readonly Color StaminaTired = new Color(0.66f, 0.61f, 0.52f);

    /// <summary>饱食态填充：草地深绿 <c>#006A35</c>（colors.grass-green-dark），比常态深一档。</summary>
    internal static readonly Color StaminaFed = new Color(0f, 0.416f, 0.208f);

    /// <summary>饱食倒计时线：凹槽底部那条「还剩多少」的尺子，3px 王冠金（colors.crown-gold）。</summary>
    /// <remarks>
    /// 1px 羊皮纸太细看不清，亮青绿方案太亮、不像游戏画风，两者都已否决。金色是这套 UI 既有的强调色，
    /// 且倒计线是横线、备用线是竖线，形态与位置都不同，同色不构成混淆。
    /// </remarks>
    internal static readonly Color StaminaFedLine = CrownGold;

    /// <summary>
    /// 疲劳倒计时线：凹槽顶部那条「疲劳还有多久」的尺子，2px 羊皮纸米白（colors.parchment）。
    /// </summary>
    /// <remarks>
    /// 与 <see cref="StaminaFedLine"/> 分工：饱食线在底部用王冠金（增益，强调），疲劳线在顶部用羊皮纸
    /// （状态，告知）——一上一下、一金一白、3px 对 2px，同屏不混淆。
    /// 必须有它：耐力回满后疲劳仍未结束，而疲劳剩余原先只写在玩家卡文字里，盯着角色看的玩家看不到，
    /// 会误以为满耐力即脱离疲劳（真机反馈的缺陷）。
    /// </remarks>
    internal static readonly Color StaminaTiredLine = TextColor;

    /// <summary>耐力条凹槽：键帽壳 <c>#23150F</c>（colors.keycap-shell），底偏冷，衬得住填充色。</summary>
    internal static readonly Color Track = new Color(0.137f, 0.082f, 0.059f);

    private static void Ensure()
    {
        if (_text != null) return;
        _fill = new GUIStyle();
        _fill.normal.background = Texture2D.whiteTexture;
        _text = NewTextStyle(18);
        _small = NewTextStyle(SmallSize);
        _mapLabel = NewTextStyle(MapLabelSize);
        _tiny = NewTextStyle(TinySize);
    }

    private static GUIStyle NewTextStyle(int size)
    {
        // 修半截字的最终根因（像素测量确证）：
        // new GUIStyle(GUI.skin.label) 是拷贝构造——整份继承游戏自定义皮肤 label 的
        // clipping = TextClipping.Clip。此前两轮误判：①以为是自己加的 Clip（撤销显式
        // 设置无效——继承源在皮肤资产里，不在仓库）；②以为字体纹理重建（预热无效——
        // 切深严格随 rect高/字号 比单调：图例 16/16 最狠、摘要与标签 16/17、标题 18/20
        // 轻微、其他卡 18/22 与面板 12/16 完整——纹理假说被该梯度证伪）。
        // 受害行全部 rect 高 < 字体行盒（NotoSansSC 16px≈23 / 18px≈26），底部溢出被
        // 继承的 Clip 切掉。显式设 Overflow 斩断继承；防文字贴框靠几何（卡片内行位与
        // 默认卡片栈间距），超宽地图标签由 Arrange 的 request.Width > width 整条丢弃。
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = size,
            wordWrap = false,
            richText = false,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Overflow
        };
        style.normal.textColor = TextColor;
        var font = ResolveFont(size);
        if (font != null) style.font = font;
        // 诊断必须在赋值之后打印：早前打在 font 赋值前，
        // 日志恒为 font=null，看起来像"中文字体没生效"，实际下一行就设上了——取证反被取证误导。
        _log?.LogInfo($"[{_tag}] 样式诊断（{size}px）：clipping={style.clipping} lineHeight={style.lineHeight} alignment={style.alignment} font={style.font?.name ?? "null"}"); // i18n-exempt: 日志
        return style;
    }

    /// <summary>
    /// 中文字体解析：游戏自带 Resources 的 Noto 字体 → 系统黑体 → 游戏美术字体（Kingdom 族）。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 三段顺序是游戏更新后重排的：新版 Resources 里已经没有 <c>fonts/NotoSansSC-Regular</c>
    /// （只剩 TMP 用的 SDF 资产，经典 Font 只有 Kingdom 族），按旧的「资源字体全试一遍再试系统
    /// 字体」写法会直接落到 <c>fonts/Kingdom</c>——那是标题与菜单的手绘美术字体，同一字号下行高
    /// 比正文小（18px 实测 19，而 Noto 是 26），数字笔画细、几档字号的观感差距被放大。系统黑体
    /// 与 Noto Sans SC 同族，度量接近，因此排在美术字体之前。
    /// </para>
    /// <para>
    /// Regular 提到 Medium 之前。同字号下同族两款字体的
    /// 墨迹高度实测相当（16px em：「箭塔农舍」Regular 14px vs 雅黑 15px），差异在字重——
    /// Medium（500）比参考实现用的 Microsoft YaHei Regular（400）粗一档，观感偏大偏重；
    /// 产品口径是「对齐参考实现的观感但字号不动」，故只降字重。真机判据：日志
    /// 「[tag] 字体来源=...」会如实给出实际来源，不伪装。
    /// </para>
    /// </remarks>
    private static Font ResolveFont(int size)
        => CjkFont.Resolve(size, _log, _tag);

    /// <summary>带保存/恢复的纯色 Box（本作 IL2CPP 无 <c>GUI.DrawTexture</c>，色块一律 <c>GUI.Box</c> + <c>GUI.color</c>）。
    /// 两个使用方曾各有一份逐字符相同的实现——单一真值源放这里。</summary>
    internal static void Box(Rect rect, Color color, GUIStyle fill)
    {
        var old = GUI.color;
        try
        {
            GUI.color = color;
            GUI.Box(rect, GUIContent.none, fill);
        }
        finally
        {
            GUI.color = old;
        }
    }
}
