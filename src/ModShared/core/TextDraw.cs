using UnityEngine;

namespace KingdomMod.ModShared.Core;

/// <summary>
/// 文字绘制原语（固定 18/16/13 三档的投影/正文收敛点）。
/// 投影色块（地图卡、HUD 内联与附近标签）单源化为
/// <see cref="ShadowColor"/>——非文字路径（耐力条/遮罩/框体）与 CardStyles 样式构建不归本模块。
/// <para>
/// ① 每一处 <c>GUI.color</c> 写都包 try/finally（
/// 手绘还原漏一步就污染同事件的后续绘制，异常路径同理）；
/// ② 影子→正文的两段式是修半截字的终态：重叠网格必须分别走
///   <see cref="DrawShadow"/> 全量 + <see cref="DrawText"/> 全量两遍——逐项 S M S M
///   会让后画影子削掉先画正文的笔画；
/// ③ 只收 <see cref="GUIContent"/> 入口（缓存边界本身就是内容对象）；string 重载与便捷
///   <c>Draw</c> 重载不再提供——不引命令缓冲。
/// </para>
/// <b>纯静态、无配置与游戏依赖</b>：可整文件编译验证（GUI/GUIContent/GUIStyle 用录制替身），
/// 投影次序与异常恢复由行为测试直接断言。
/// </summary>
internal static class TextDraw
{
    /// <summary>影层层偏移（右下各 1px；投影优先，原地图卡与附近标签同款内联值）。</summary>
    internal const float ShadowOffset = 1f;

    /// <summary>黑色投影 alpha（原附近标签与地图卡内联 0.85 同源归一）。</summary>
    internal const float ShadowAlpha = 0.85f;

    /// <summary>投影色（黑·α0.85 唯一来源；淡出场景经 tint 重载传入缩放值）。</summary>
    internal static readonly Color ShadowColor = new Color(0f, 0f, 0f, ShadowAlpha);

    /// <summary>影子层矩形（纯几何，零分配）。</summary>
    internal static Rect ShadowRect(Rect rect) =>
        new Rect(rect.x + ShadowOffset, rect.y + ShadowOffset, rect.width, rect.height);

    // ---- 影子（两段式第一段） ----

    internal static void DrawShadow(Rect rect, GUIContent content, GUIStyle style) =>
        DrawShadow(rect, content, style, ShadowColor);

    /// <summary>自定义影色（Nearby：alpha 随槽位淡出系数缩放）。</summary>
    internal static void DrawShadow(Rect rect, GUIContent content, GUIStyle style, Color shadowColor)
    {
        var old = GUI.color;
        try
        {
            GUI.color = shadowColor;
            GUI.Label(ShadowRect(rect), content, style);
        }
        finally
        {
            GUI.color = old;
        }
    }

    // ---- 正文（两段式第二段；主色由样式自身承载） ----

    internal static void DrawText(Rect rect, GUIContent content, GUIStyle style) => GUI.Label(rect, content, style);

    /// <summary>带 tint 的正文（Nearby 主文字 alpha 淡出；色写同样 try/finally）。</summary>
    internal static void DrawText(Rect rect, GUIContent content, GUIStyle style, Color tint)
    {
        var old = GUI.color;
        try
        {
            GUI.color = tint;
            GUI.Label(rect, content, style);
        }
        finally
        {
            GUI.color = old;
        }
    }
}
