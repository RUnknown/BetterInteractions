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
/// 撒币沿与原生支付同源，会开交易时让路；松开后重新按下才进入新的交互会话。
/// </remarks>
public sealed class HoldBuy
{
    /// <summary>补丁转发实例；未装配时静默。</summary>
    internal static HoldBuy Instance;

    private const float PayableRange = 0.5f;

    private readonly Dictionary<int, RepeatBuyState> _states = new Dictionary<int, RepeatBuyState>(2);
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
            if (player == null) return;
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
                var decision = RepeatBuyRules.ResolveCoinThrow(input, now,
                    UnityEngine.Random.Range(0.12f, 0.20f));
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

    /// <summary>原生支付路径同一半径下，本帧按下沿是否会开交易。</summary>
    private static bool WouldStartTransaction(Player player)
    {
        var managers = Managers._Inst;
        if (!managers || !managers.payables) return false;
        var target = managers.payables.GetClosestPayable(player.transform.position.x, PayableRange, player);
        if (!target) return false;
        var wallet = player.wallet;
        return target.CanPay(player) && wallet != null && wallet.HasCurrency(target.Currency);
    }

    /// <summary>后缀：观察 Completed→None，锁存交易态目标并置位 Pending。</summary>
    internal void AfterCall(Player player)
    {
        try
        {
            if (player == null) return;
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

    /// <summary>组装判定输入；守卫不成立时不消费 Pending。</summary>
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
        if (!target)
        {
            input.HasTarget = false;
            return input;
        }
        if (!input.Pending) return input;

        input.HasTarget = true;
        input.TargetVisible = InteractionTarget.HasVisibleIcons(player, target);
        input.SameTarget = state.TargetId != 0 && InstanceIdOf(target) == state.TargetId;
        input.CanPay = target.CanPay(player);
        input.HasCurrency = wallet != null && wallet.HasCurrency(target.Currency);
        return input;
    }

    /// <summary>目标身份；0 表示空对象。</summary>
    internal static int InstanceIdOf(Payable payable) => payable ? payable.GetInstanceID() : 0;

    /// <summary>异常一律放行原逻辑；日志节流，首次与每 100 次一条。</summary>
    private void LogThrowThrottled(Exception ex, string stage)
    {
        _throws++;
        if (_throws != 1 && _throws % 100 != 0) return;
        Plugin.Instance?.Log.LogWarning($"[BetterInteractions] 长按续买{stage}异常（累计 {_throws} 次）：{ex.Message}"); // i18n-exempt: 日志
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
