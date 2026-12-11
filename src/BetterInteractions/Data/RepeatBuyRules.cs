namespace KingdomMod.BetterInteractions.Data;

/// <summary>
/// 长按续买的纯判定逻辑：这一帧是否该补一个按下沿。
/// </summary>
/// <remarks>
/// 本判定不含配置上限与诊断计数；Pending 只在 Proceed 与 TargetChanged 时消费。
/// NoTarget / TargetHidden / CannotPay / NoCurrency 都保留，直到同目标恢复或玩家松手。
/// </remarks>
internal static class RepeatBuyRules
{
    /// <summary><c>Player.PayState.None</c>。</summary>
    internal const int PayStateNone = 0;

    /// <summary><c>Player.PayState.Transaction</c>。</summary>
    internal const int PayStateTransaction = 2;

    /// <summary><c>Player.PayState.Completed</c>。</summary>
    internal const int PayStateCompleted = 3;

    // 目标消失不设时间上限：只要玩家仍按住，就保留 Pending；松手由 BeforeCall 清空。

    /// <summary>按短路顺序判定本帧结论。</summary>
    internal static RepeatBuyVerdict Decide(RepeatBuyInput input)
    {
        if (!input.PayKey) return RepeatBuyVerdict.NotHolding;
        if (input.PayKeyDown) return RepeatBuyVerdict.AlreadyPressed;
        if (input.PayState != PayStateNone) return RepeatBuyVerdict.NotIdle;
        if (!input.Armed) return RepeatBuyVerdict.NotArmed;
        if (!input.Pending) return RepeatBuyVerdict.NotPending;
        if (!input.HasTarget) return RepeatBuyVerdict.NoTarget;
        if (!input.TargetVisible) return RepeatBuyVerdict.TargetHidden;
        if (!input.SameTarget) return RepeatBuyVerdict.TargetChanged;
        if (!input.CanPay) return RepeatBuyVerdict.CannotPay;
        if (!input.HasCurrency) return RepeatBuyVerdict.NoCurrency;
        return RepeatBuyVerdict.Proceed;
    }

    /// <summary>无原生交互面且本帧按下沿不会开交易时，是否伪造沿持续撒币。</summary>
    /// <remarks>交互面 = 原生选中目标 + 本地货币指示器；买不起或暂不可支付仍算交互面。</remarks>
    internal static bool DecideCoinThrow(RepeatBuyInput input)
        => input.PayKey
        && !input.PayKeyDown
        && input.Armed
        && input.PayState == PayStateNone
        && (!input.HasTarget || !input.TargetVisible)
        && !input.RepeatBuySession
        && !input.NativeWouldBuy
        && input.CurrencyDroppingEnabled
        && input.HasDroppableCurrency;

    /// <summary>撒币首发与冷却时间门是否已过。</summary>
    internal static bool CoinPaceElapsed(float now, float coinHeldUntil, float coinNextAt)
        => now >= coinHeldUntil
        && now >= coinNextAt;

    /// <summary>是否为撒币候选帧：时间门已过且廉价守卫全过。</summary>
    internal static bool CoinThrowCandidate(RepeatBuyInput input, float now, float coinHeldUntil,
        float coinNextAt)
        => CoinPaceElapsed(now, coinHeldUntil, coinNextAt)
        && DecideCoinThrow(input);

    /// <summary>一次性得出本帧是否撒币及下一次冷却；调用方只能用同一份结果。</summary>
    internal static CoinThrowDecision ResolveCoinThrow(RepeatBuyInput input, float now, float nextDelay)
        => new CoinThrowDecision
        {
            ShouldFire = DecideCoinThrow(input),
            NextAt = now + nextDelay,
        };

    /// <summary>本次按住期间的 Armed 迁移。</summary>
    internal static bool NextArmed(bool armed, bool payKey, bool payKeyDown)
        => payKey && (armed || payKeyDown);

    /// <summary>上一帧 Completed、本帧 None 时才置位 Pending。</summary>
    internal static bool ShouldArmPending(int prevState, int curState, bool armed)
        => armed && prevState == PayStateCompleted && curState == PayStateNone;

    /// <summary>观察到一笔成交即把本次按住锁定为购买会话，此后不再撒币。</summary>
    internal static bool ShouldLockBuySession(bool armed, int payState)
        => armed && payState == PayStateCompleted;

    /// <summary>交易态（投币中 / 投满待结算）才可以锁存目标身份。</summary>
    internal static bool HoldsTarget(int payState)
        => payState == PayStateTransaction || payState == PayStateCompleted;

    /// <summary>只在交易态采信新观察到的目标身份。</summary>
    internal static int LatchTargetId(int latched, int payState, int observed)
        => HoldsTarget(payState) && observed != 0 ? observed : latched;

    /// <summary>哪些结论消费 Pending；目标消失/标签消失/不可支付/无币都保留，换目标才停。</summary>
    internal static bool ConsumesPending(RepeatBuyVerdict verdict)
        => verdict == RepeatBuyVerdict.Proceed
        || verdict == RepeatBuyVerdict.TargetChanged;
}

/// <summary>撒币判定结果与下一次冷却；两者必须来自同一次决策。</summary>
internal struct CoinThrowDecision
{
    /// <summary>本帧是否伪造按下沿。</summary>
    public bool ShouldFire;

    /// <summary>下一次允许撒币的绝对时间。</summary>
    public float NextAt;
}

/// <summary>一帧观察值；缺字段一律按“不满足”填。</summary>
internal struct RepeatBuyInput
{
    /// <summary>仍按住支付键。</summary>
    public bool PayKey;

    /// <summary>本帧原本已有真实按下沿。</summary>
    public bool PayKeyDown;

    /// <summary><c>Player._payState</c> 的整数值。</summary>
    public int PayState;

    /// <summary>本次按住期间出现过真实按下。</summary>
    public bool Armed;

    /// <summary>上一笔成交后等待续买。</summary>
    public bool Pending;

    /// <summary>当前存在原生选中目标（不判是否买得起）。</summary>
    public bool HasTarget;

    /// <summary>目标有本地货币指示器，即交互标签会显示。</summary>
    public bool TargetVisible;

    /// <summary>当前目标与锁存目标相同。</summary>
    public bool SameTarget;

    /// <summary>目标可支付。</summary>
    public bool CanPay;

    /// <summary>钱包里至少有一枚所需币种。</summary>
    public bool HasCurrency;

    /// <summary>是否启用撒币功能。</summary>
    public bool CurrencyDroppingEnabled;

    /// <summary>钱包里是否有可撒币的货币。</summary>
    public bool HasDroppableCurrency;

    /// <summary>本次按住是否已经进入过交互续买会话。</summary>
    public bool RepeatBuySession;

    /// <summary>原生支付路径同源目标在本帧按下沿会开交易。</summary>
    public bool NativeWouldBuy;
}

/// <summary>判定结论。</summary>
internal enum RepeatBuyVerdict
{
    /// <summary>没按住。</summary>
    NotHolding = 0,

    /// <summary>本帧已有真实按下沿。</summary>
    AlreadyPressed = 1,

    /// <summary>支付状态机不在空闲态。</summary>
    NotIdle = 2,

    /// <summary>本次按住尚未由玩家真实按下开始。</summary>
    NotArmed = 3,

    /// <summary>没有待续标记。</summary>
    NotPending = 4,

    /// <summary>附近没有目标。</summary>
    NoTarget = 5,

    /// <summary>目标已更换。</summary>
    TargetChanged = 6,

    /// <summary>目标暂不可支付。</summary>
    CannotPay = 7,

    /// <summary>钱包没有该币种。</summary>
    NoCurrency = 8,

    /// <summary>目标存在但交互标签不可见（无本地货币指示器）。</summary>
    TargetHidden = 9,

    /// <summary>可以补按下沿。</summary>
    Proceed = 10,
}

/// <summary>逐玩家续链状态；纯托管簿记，不写游戏。</summary>
internal struct RepeatBuyState
{
    /// <summary>上一帧观察到的支付状态。</summary>
    public int PrevState;

    /// <summary>本次按住期间出现过真实按下。</summary>
    public bool Armed;

    /// <summary>上一笔成交后等待续买。</summary>
    public bool Pending;

    /// <summary>锁存目标的 InstanceID。</summary>
    public int TargetId;

    /// <summary>当前玩家对象令牌（换局换代时清簿记）。</summary>
    public int PlayerToken;

    /// <summary>是否已经有过观察帧。</summary>
    public bool HasObserved;

    /// <summary>空地按住首次允许伪造按下沿的绝对时间。</summary>
    public float CoinHeldUntil;

    /// <summary>下一次允许伪造按下沿的绝对时间。</summary>
    public float CoinNextAt;

    /// <summary>本次按住是否已经进入过交互续买会话。</summary>
    public bool RepeatBuySession;
}
