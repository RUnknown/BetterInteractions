using UnityEngine;

namespace KingdomMod.ModShared.Ktc;

/// <summary>
/// 相机在屏幕像素空间里的取景矩形（世界→GUI 投影与钳制的唯一来源）。
/// <para>
/// 分屏时交互标签与耐力条都被拉向分屏交界。根因是原实现用
/// <c>camera.pixelRect</c>，而 <c>WorldToViewportPoint</c> 给的是该相机取景区内的 0..1；
/// 两者口径一旦不一致（分屏/RT 合成时 <c>pixelRect</c> 可能是整屏），任何锚点都会被算到屏幕中线。
/// </para>
/// <para>
/// 参考实现 <c>kingdom-advisor</c> 用
/// <c>new Rect(rect.x*Screen.width, (1-rect.y-rect.height)*Screen.height, rect.width*Screen.width, rect.height*Screen.height)</c>
/// 构造每个玩家的视口——rect 才是渲染取景区。
/// 它直接产 IMGUI 坐标（已翻 Y）；<b>本类不翻 Y</b>，产出的是 y 向上的屏幕矩形，翻 Y 由
/// <see cref="StaminaProjection.TryProject"/> 统一做（<c>screenHeight - (rect.y + …)</c>）。
/// 两处都翻会把视口上下颠倒，故本类的 <c>r.y * Screen.height</c> 不是漏翻。
/// </para>
/// <para>
/// 解析顺序：① <c>camera.rect</c> 是子矩形 → 按屏幕尺寸换算；② 有第二相机（分屏）→ 按槽位映射
/// 槽位 0=上半屏、槽位 1=下半屏（本作分屏为上下两块）；③ 其余 → <c>pixelRect</c>。
/// 联机（无分屏）走 ③，与改动前一致。
/// </para>
/// </summary>
internal static class ScreenViewport
{
    /// <summary>
    /// 相机是否可用（存在 + 激活）。参考实现同样先判 <c>cam.isActiveAndEnabled</c> 再读 rect
    /// ——未激活的相机可能给出上一帧的矩形。
    /// </summary>
    internal static bool IsUsable(Camera camera) => camera && camera.isActiveAndEnabled;

    /// <summary>
    /// 槽位 → 相机的唯一出口（视口单一来源；标签与耐力条共用）。
    /// 只有"第二相机可用"才用 <c>_secondCameraComponent</c>，否则一律回落主相机——
    /// 本作单人也常驻未启用的第二相机；联机非分屏时第二相机为空而本机玩家恰好可能是 P2，
    /// 不回落就会静默不画（客机静默失效，与 playerOne / BeggarCamps 同族）。
    /// </summary>
    internal static Camera CameraFor(Game game, bool second)
    {
        if (second)
        {
            var c = game._secondCameraComponent;
            if (IsUsable(c)) return c;
        }
        return game._mainCameraComponent;
    }

    /// <summary>
    /// 是否处于同机双人分屏。
    /// <para>
    /// 判据不能是"第二相机非空"：单人模式下本作也常驻一个
    /// <c>_secondCameraComponent</c>（未启用），只判非空会把单人当分屏，于是两个浮层
    /// 都被映射到上半屏——真机症状就是"耐力条和交互提示跑到玩家上方"。
    /// 采用三重判据：第二相机可用 + 第二个玩家存在 + 它有本地控制权
    /// （联机房主的 P2 是远端，没有本地控制权，因此不会被误判成分屏）。
    /// </para>
    /// </summary>
    internal static bool IsLocalSplit(Kingdom kingdom, Game game)
    {
        if (!IsUsable(game._secondCameraComponent)) return false;
        var second = kingdom.playerTwo;
        return second && second.hasLocalAuthority;
    }

    /// <summary>
    /// 取相机在屏幕像素空间里的矩形。
    /// </summary>
    /// <param name="camera">投影所用相机。</param>
    /// <param name="slot">槽位（0 = P1，1 = P2）。仅在分屏回退时使用。</param>
    /// <param name="split">是否存在第二相机（分屏）。</param>
    internal static Rect Of(Camera camera, int slot, bool split)
    {
        var r = camera.rect;
        if (r.width > 0.001f && r.height > 0.001f && r.width <= 1.001f && r.height <= 1.001f
            && (r.width < 0.999f || r.height < 0.999f))
            return new Rect(r.x * Screen.width, r.y * Screen.height, r.width * Screen.width, r.height * Screen.height);

        if (split)
        {
            // 上下分屏（本作实况）：槽位 0 上半屏、槽位 1 下半屏。屏幕坐标 y 向上。
            var half = Screen.height * 0.5f;
            return slot == 0
                ? new Rect(0f, half, Screen.width, half)
                : new Rect(0f, 0f, Screen.width, half);
        }

        return camera.pixelRect;
    }
}
