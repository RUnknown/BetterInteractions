using BepInEx.Logging;
using UnityEngine;

namespace KingdomMod.ModShared.Core;

/// <summary>
/// 为 mod 面板提供自建的 ScreenSpaceOverlay Canvas 宿主。
/// </summary>
/// <remarks>
/// 游戏会在换岛与 UI 过渡时把 <c>Interface Overlay Canvas</c> 设为 inactive，
/// <c>GameObject.Find</c> 对 inactive 对象返回 null，借用该 Canvas 的两个面板因此一起消失且数分钟不自愈。
/// 自建 Canvas 脱离游戏 UI 的显隐状态；不安装 CanvasScaler 与 GraphicRaycaster，
/// <c>scaleFactor</c> 保持 1，一画布单位对应一屏幕像素，与现有按像素思考的布局口径一致。
/// Canvas 本身不随插件卸载销毁：它没有子节点时成本接近零，保留它可避免热重载后重建与挂载竞态。
/// </remarks>
internal sealed class UguiCanvasHost
{
    private const int PanelSortingOrder = 100;

    private readonly Canvas _canvas;

    private UguiCanvasHost(Canvas canvas)
    {
        _canvas = canvas;
    }

    /// <summary>宿主是否仍可用：对象激活、组件启用且渲染模式正确。</summary>
    internal bool Alive => _canvas != null && _canvas.gameObject.activeInHierarchy
                           && _canvas.enabled && _canvas.renderMode == RenderMode.ScreenSpaceOverlay;

    /// <summary>宿主 Canvas，供渲染器建树使用。</summary>
    internal Canvas Canvas => _canvas;

    /// <summary>取得该 mod 的面板 Canvas，不存在时创建，处于未激活状态时修复。</summary>
    /// <remarks>各插件各自编译一份本类、各持一个同名 Canvas，互不共享。</remarks>
    /// <remarks>查找必须包含 inactive 对象：按名字的 <c>GameObject.Find</c> 找不到禁用态，会重复建同名 Canvas。</remarks>
    internal static UguiCanvasHost Acquire(string rootName, ManualLogSource log)
    {
        var canvas = FindByName(rootName);
        if (canvas == null)
        {
            var go = new GameObject(rootName);
            canvas = go.AddComponent<Canvas>();
            canvas.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            UnityEngine.Object.DontDestroyOnLoad(go);
            log?.LogInfo($"[UI] 独立 Canvas 已创建：{rootName}（sortingOrder={PanelSortingOrder}）"); // i18n-exempt: 日志
        }
        else if (!canvas.gameObject.activeInHierarchy || !canvas.enabled ||
                 canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            canvas.gameObject.SetActive(true);
            canvas.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // DontDestroyOnLoad 在场景加载期有短暂未激活窗口，下一次 Acquire 会命中这里；
            // 这是自有对象的瞬态而非外部污染，按恢复记录，不按故障告警。
            log?.LogInfo($"[UI] 独立 Canvas 未激活，已恢复：{rootName}"); // i18n-exempt: 日志
        }
        canvas.sortingOrder = PanelSortingOrder;
        return new UguiCanvasHost(canvas);
    }

    private static Canvas FindByName(string rootName)
    {
        var all = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (var i = 0; i < all.Length; i++)
            if (all[i].gameObject.name == rootName) return all[i];
        return null;
    }
}
