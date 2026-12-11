using System;
using System.Collections.Generic;
using HarmonyLib;
using KingdomMod.BetterInteractions.Data;

namespace KingdomMod.BetterInteractions;

/// <summary>
/// 长按续买：在原生支付键按下沿入口补齐一个本地按下脉冲。
/// </summary>
/// <remarks>
/// 唯一写入面是 <c>Player.UpdatePayState</c> 的第二参数 <c>payKeyDown</c>；第三参数保持原值。
/// 目标判据与附近标签同源：当前 <c>selectedPayable</c> 且有本地货币指示器。目标清空或指示器
/// 消失时保留 Pending，同一目标恢复后继续；换对象或松手才中断。不再叠加距离/动作态副本。
/// 撒币只在没有原生交互面时发生——目标是 <c>selectedPayable</c> 且带本地货币指示器即算交互面，
/// 买不起或暂不可支付时同样算，因此不会在目标脚下撒钱。本次按住只要成交过一笔就锁定为购买会话，
/// 后续不再撒币，不依赖按下瞬间对"会不会开交易"的预测。撒币节奏由插件内 LCG 生成，
/// 不消费游戏全局随机序列。松开后重新按下才进入新的交互会话。
/// </remarks>
public sealed class HoldBuy
{
    /// <summary>补丁转发实例；未装配时静默。</summary>
    internal static HoldBuy Instance;

    private readonly Dictionary<int, RepeatBuyState> _states = new Dictionary<int, RepeatBuyState>(2);
    private uint _rng = 0x9E3779B9u;
    private int _throws;

    private HoldBuy()
    {
    }

    /// <summary>建立补丁转发实例；重复调用只会复用现有实例。</summary>
    internal static void Initialize()
    {
        if (Instance == null) Instance = new HoldBuy();
    }

    /// <summary>换局/换岛/最终卸载清掉全部逐玩家簿记。</summary>
    internal static void ResetAll()
    {
        if (Instance == null) return;
        Instance._states.Clear();
    }

    /// <summary>前缀：按原生保留谓词决定是否补按下沿。</summary>
    internal void BeforeCall(Player player, bool payKey, ref bool payKeyDown)
    {
        try
        {
            if (player == null || !player.hasLocalAuthority) return;
            var key = player.playerId;
            var token = player.GetInstanceID();
            var state = _states.TryGetValue(key, out var s) ? s : default;
            if (state.PlayerToken != 0 && state.PlayerToken != token)
            {
                state = default;
            }
            state.PlayerToken = token;

            if (!payKey)
            {
                state = default;
                state.PlayerToken = token;
                _states[key] = state;
                return;
            }
            if (payKeyDown)
            {
                state.Armed = true;
                state.Pending = false;
                try
                {
                    if (WouldStartTransaction(player)) state.RepeatBuySession = true;
                }
                catch (Exception ex) { LogThrowThrottled(ex, "会话置位"); }
                state.CoinHeldUntil = UnityEngine.Time.unscaledTime + 0.22f;
                state.CoinNextAt = state.CoinHeldUntil;
                _states[key] = state;
                return;
            }

            var input = BuildInput(player, key, token, payKey, payKeyDown, state);
            var now = UnityEngine.Time.unscaledTime;
            if (RepeatBuyRules.CoinThrowCandidate(input, now, state.CoinHeldUntil, state.CoinNextAt))
            {
                input.NativeWouldBuy = WouldStartTransaction(player);
                var decision = RepeatBuyRules.ResolveCoinThrow(input, now, NextCoinDelay());
                state.CoinNextAt = decision.NextAt;
                if (decision.ShouldFire)
                {
                    payKeyDown = true;
                    state.Armed = RepeatBuyRules.NextArmed(state.Armed, payKey, payKeyDown);
                    _states[key] = state;
                    return;
                }
            }
            var verdict = RepeatBuyRules.Decide(input);
            if (verdict == RepeatBuyVerdict.Proceed)
            {
                state.RepeatBuySession = true;
                payKeyDown = true;
                state.Pending = false;
            }
            else if (RepeatBuyRules.ConsumesPending(verdict))
            {
                state.Pending = false;
            }
            state.Armed = RepeatBuyRules.NextArmed(state.Armed, payKey, payKeyDown);
            _states[key] = state;
        }
        catch (Exception ex)
        {
            LogThrowThrottled(ex, "判定");
        }
    }

    /// <summary>本帧按下沿是否会开交易。</summary>
    /// <remarks>
    /// 判据与交互面同源：原生选中且有本地货币指示器的目标才算；不再用固定半径另行找目标，
    /// 否则预测会与原生选择分叉——可付距离由目标自己携带，不是全局常量。
    /// </remarks>
    private static bool WouldStartTransaction(Player player)
    {
        var target = player.selectedPayable;
        if (!target || !InteractionTarget.HasVisibleIcons(player, target)) return false;
        var wallet = player.wallet;
        return target.CanPay(player) && wallet != null && wallet.HasCurrency(target.Currency);
    }

    /// <summary>撒币间隔（0.12–0.20s）由插件内 LCG 生成，不推进游戏全局随机序列。</summary>
    private float NextCoinDelay()
    {
        _rng = _rng * 1664525u + 1013904223u;
        return 0.12f + (_rng >> 8) * (1f / 16777216f) * 0.08f;
    }

    /// <summary>后缀：观察 Completed→None，锁存交易态目标并置位 Pending。</summary>
    internal void AfterCall(Player player)
    {
        try
        {
            if (player == null || !player.hasLocalAuthority) return;
            var key = player.playerId;
            var token = player.GetInstanceID();
            var state = _states.TryGetValue(key, out var s) ? s : default;
            if (state.PlayerToken != 0 && state.PlayerToken != token)
            {
                state = default;
            }
            state.PlayerToken = token;

            var current = (int)player._payState;
            var completing = player._completingPayable;
            state.TargetId = RepeatBuyRules.LatchTargetId(state.TargetId, current, InstanceIdOf(completing));
            if (RepeatBuyRules.ShouldLockBuySession(state.Armed, current))
            {
                state.RepeatBuySession = true;
            }
            if (state.HasObserved && RepeatBuyRules.ShouldArmPending(state.PrevState, current, state.Armed))
            {
                state.Pending = true;
                if (state.TargetId == 0) state.TargetId = InstanceIdOf(player.selectedPayable);
            }
            state.PrevState = current;
            state.HasObserved = true;
            _states[key] = state;
        }
        catch (Exception ex)
        {
            LogThrowThrottled(ex, "状态观测");
        }
    }

    /// <summary>组装判定输入；交互面事实先于 Pending 采集，守卫不成立时不消费 Pending。</summary>
    /// <remarks>
    /// <c>HasTarget</c> 与 <c>TargetVisible</c> 是原生交互面事实，必须先于 <c>Pending</c> 早退赋值：
    /// 否则"选中了目标但还没完成过一笔"会被撒币判定当成空地。
    /// </remarks>
    private RepeatBuyInput BuildInput(Player player, int key, int token, bool payKey, bool payKeyDown,
        RepeatBuyState state)
    {
        var target = player.selectedPayable;
        var input = new RepeatBuyInput
        {
            PayKey = payKey,
            PayKeyDown = payKeyDown,
            Armed = state.Armed,
            Pending = state.Pending,
            PayState = (int)player._payState,
            RepeatBuySession = state.RepeatBuySession,
        };
        var wallet = player.wallet;
        if (input.PayState != RepeatBuyRules.PayStateNone || !input.Armed) return input;
        input.CurrencyDroppingEnabled = player.currencyDroppingEnabled;
        input.HasDroppableCurrency = wallet != null && wallet.HasDroppableCurrency;
        if (!target) return input;

        input.HasTarget = true;
        input.TargetVisible = InteractionTarget.HasVisibleIcons(player, target);
        if (!input.Pending) return input;

        input.SameTarget = state.TargetId != 0 && InstanceIdOf(target) == state.TargetId;
        input.CanPay = target.CanPay(player);
        input.HasCurrency = wallet != null && wallet.HasCurrency(target.Currency);
        return input;
    }

    /// <summary>目标身份；0 表示空对象。</summary>
    internal static int InstanceIdOf(Payable payable) => payable ? payable.GetInstanceID() : 0;

    /// <summary>异常一律放行原逻辑；首次带完整异常，之后每 100 次一条。</summary>
    private void LogThrowThrottled(Exception ex, string stage)
    {
        _throws++;
        if (_throws != 1 && _throws % 100 != 0) return;
        Plugin.Instance?.Log.LogWarning($"[BetterInteractions] 长按续买{stage}异常（累计 {_throws} 次）：{ex}"); // i18n-exempt: 日志
    }
}

/// <summary>唯一 Harmony 补丁：目标 <c>Player.UpdatePayState(bool,bool,bool)</c>，只改第二参数。</summary>
[HarmonyPatch(typeof(Player), "UpdatePayState", new[] { typeof(bool), typeof(bool), typeof(bool) })]
internal static class HoldBuyPatch
{
    [HarmonyPrefix]
    private static void Prefix(Player __instance, bool payKey, ref bool payKeyDown)
        => HoldBuy.Instance?.BeforeCall(__instance, payKey, ref payKeyDown);

    [HarmonyPostfix]
    private static void Postfix(Player __instance)
        => HoldBuy.Instance?.AfterCall(__instance);
}
