using UnityEngine;

namespace KingdomMod.BetterInteractions.Data;

/// <summary>
/// 原生货币指示器可见性的只读判据：附近标签与长按续买共用。
/// </summary>
/// <remarks>
/// 目标由各调用方从 <c>player.selectedPayable</c> 读取；这里只判该目标是否生成本地玩家的货币指示器。
/// 原生只为当前可交互对象生成那摞指示器，因此这里不再叠加距离、动作态或 CanSelect 副本。
/// </remarks>
internal static class InteractionTarget
{
    /// <summary>目标是否有本地玩家的货币指示器；无指示器即标签不会出现。</summary>
    internal static bool HasVisibleIcons(Player player, Payable target)
    {
        if (!player || !target) return false;
        var icons = player.playerId == 0 ? target._coinIndicatorsP1 : target._coinIndicatorsP2;
        return icons != null && icons.Count > 0;
    }
}
