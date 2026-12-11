#Requires -Version 7.0
<#
属性测试：把历史缺陷与隐式不变量写成可执行命题。

覆盖三组纯面（无 Unity 依赖）：
  ① RepeatBuyRules：判定链、Pending 守恒、Armed 迁移、目标锁存、撒币与限速；
  ② NearbyLabelLayout / NearbyAnchorBox：布局与包围盒；
  ③ InteractionLocale / InteractionText：语言判定与价格文案。

判定方式：
  - 有限状态空间穷举（判定输入 2^9×6 个支付状态、撒币位 2^4、时间网格），不是抽样；
  - 反能力自证：把 Decide 的一句守卫改错，同一套命题必须判红，否则命题链是自证的。

用法：
  pwsh -File tests/property.ps1          # 独立跑
  在 test.ps1 中 . 点源后调用 Invoke-PropertyChecks -Quiet（避免进程内再起 pwsh）
#>

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$script:ProbePluginDir = Split-Path -Parent (Split-Path -Parent $PSCommandPath)

function Read-ProbeSource([string]$rel) {
    Get-Content -LiteralPath (Join-Path $script:ProbePluginDir $rel) -Raw -Encoding UTF8
}

$script:RulesHarness = @'
namespace __NS__
{
    public static class PropertyChecks
    {
        public static readonly System.Collections.Generic.List<string> Failures =
            new System.Collections.Generic.List<string>();
        public static readonly System.Collections.Generic.List<string> Notes =
            new System.Collections.Generic.List<string>();
        public static long Evaluations;

        // 全量支付状态域：interop 实测 Player.PayState = None0 Holding1 Transaction2
        // Completed3 StateKeyDown4 StateKeyHoldDetected5 StateKeyHold6 Cancelling7；-1 为越界哨兵。
        private static readonly int[] States = new int[] { 0, 1, 2, 3, 4, 5, 6, 7, -1 };

        private static void Expect(bool ok, string prop, string detail)
        {
            Evaluations = Evaluations + 1;
            if (!ok) Failures.Add(prop + " :: " + detail);
        }

        private static RepeatBuyInput Base()
        {
            var i = new RepeatBuyInput();
            i.PayKey = true;
            i.PayState = 0;
            i.Armed = true;
            i.Pending = true;
            i.HasTarget = true;
            i.TargetVisible = true;
            i.SameTarget = true;
            i.CanPay = true;
            i.HasCurrency = true;
            i.CurrencyDroppingEnabled = true;
            i.HasDroppableCurrency = true;
            return i;
        }

        private static void ApplyDecideBits(ref RepeatBuyInput i, int mask)
        {
            i.PayKey = (mask & 1) != 0;
            i.PayKeyDown = (mask & 2) != 0;
            i.Armed = (mask & 4) != 0;
            i.Pending = (mask & 8) != 0;
            i.HasTarget = (mask & 16) != 0;
            i.TargetVisible = (mask & 32) != 0;
            i.SameTarget = (mask & 64) != 0;
            i.CanPay = (mask & 128) != 0;
            i.HasCurrency = (mask & 256) != 0;
        }

        private static void ApplyCoinBits(ref RepeatBuyInput i, int bits)
        {
            i.CurrencyDroppingEnabled = (bits & 1) != 0;
            i.HasDroppableCurrency = (bits & 2) != 0;
            i.RepeatBuySession = (bits & 4) != 0;
            i.NativeWouldBuy = (bits & 8) != 0;
        }

        public static void Run()
        {
            DecideChain();
            DecideIgnoresCoinFields();
            ConsumePending();
            ArmedTransition();
            PendingArm();
            BuySession();
            Latch();
            CoinThrow();
            Pace();
            Candidate();
            Resolve();
            Box();
            LocaleSync();
            TextTable();
        }

        private static void DecideChain()
        {
            for (int mask = 0; mask < 512; mask++)
            {
                var i = Base();
                ApplyDecideBits(ref i, mask);
                foreach (int st in States)
                {
                    i.PayState = st;
                    var v = RepeatBuyRules.Decide(i);
                    string tag = "mask=" + mask + " state=" + st;
                    if (!i.PayKey) Expect(v == RepeatBuyVerdict.NotHolding, "decide-not-holding", tag);
                    else if (i.PayKeyDown) Expect(v == RepeatBuyVerdict.AlreadyPressed, "decide-already-pressed", tag);
                    else if (i.PayState != 0) Expect(v == RepeatBuyVerdict.NotIdle, "decide-not-idle", tag);
                    else if (!i.Armed) Expect(v == RepeatBuyVerdict.NotArmed, "decide-not-armed", tag);
                    else if (!i.Pending) Expect(v == RepeatBuyVerdict.NotPending, "decide-not-pending", tag);
                    else if (!i.HasTarget) Expect(v == RepeatBuyVerdict.NoTarget, "decide-no-target", tag);
                    else if (!i.TargetVisible) Expect(v == RepeatBuyVerdict.TargetHidden, "decide-target-hidden", tag);
                    else if (!i.SameTarget) Expect(v == RepeatBuyVerdict.TargetChanged, "decide-target-changed", tag);
                    else if (!i.CanPay) Expect(v == RepeatBuyVerdict.CannotPay, "decide-cannot-pay", tag);
                    else if (!i.HasCurrency) Expect(v == RepeatBuyVerdict.NoCurrency, "decide-no-currency", tag);
                    else Expect(v == RepeatBuyVerdict.Proceed, "decide-proceed", tag);
                    Expect((int)v >= 0 && (int)v <= 10, "decide-value-in-domain", tag + " v=" + (int)v);
                    Expect(RepeatBuyRules.Decide(i) == v, "decide-deterministic", tag);
                }
            }
        }

        private static void DecideIgnoresCoinFields()
        {
            for (int mask = 0; mask < 512; mask++)
            {
                var probe = Base();
                ApplyDecideBits(ref probe, mask);
                ApplyCoinBits(ref probe, 0);
                var want = RepeatBuyRules.Decide(probe);
                for (int bits = 1; bits < 16; bits++)
                {
                    var i = Base();
                    ApplyDecideBits(ref i, mask);
                    ApplyCoinBits(ref i, bits);
                    Expect(RepeatBuyRules.Decide(i) == want, "decide-ignores-coin-fields",
                        "mask=" + mask + " bits=" + bits);
                }
            }
        }

        private static void ConsumePending()
        {
            for (int raw = -1; raw <= 11; raw++)
            {
                var v = (RepeatBuyVerdict)raw;
                bool consumed = RepeatBuyRules.ConsumesPending(v);
                if (v == RepeatBuyVerdict.Proceed) Expect(consumed, "pending-consumed-on-proceed", "v=" + raw);
                else if (v == RepeatBuyVerdict.TargetChanged) Expect(consumed, "pending-consumed-on-target-changed", "v=" + raw);
                else Expect(!consumed, "pending-kept-on-other", "v=" + raw);
            }
            Expect(!RepeatBuyRules.ConsumesPending(RepeatBuyVerdict.NoTarget), "pending-kept-on-no-target", "");
            Expect(!RepeatBuyRules.ConsumesPending(RepeatBuyVerdict.TargetHidden), "pending-kept-on-target-hidden", "");
            Expect(!RepeatBuyRules.ConsumesPending(RepeatBuyVerdict.CannotPay), "pending-kept-on-cannot-pay", "");
            Expect(!RepeatBuyRules.ConsumesPending(RepeatBuyVerdict.NoCurrency), "pending-kept-on-no-currency", "");
        }

        private static void ArmedTransition()
        {
            for (int m = 0; m < 8; m++)
            {
                bool armed = (m & 1) != 0;
                bool payKey = (m & 2) != 0;
                bool down = (m & 4) != 0;
                bool got = RepeatBuyRules.NextArmed(armed, payKey, down);
                string tag = "armed=" + armed + " key=" + payKey + " down=" + down;
                if (!payKey) Expect(!got, "armed-cleared-on-release", tag);
                else if (down) Expect(got, "armed-set-by-real-press", tag);
                else Expect(got == armed, "armed-persists-while-holding", tag);
            }
        }

        private static void PendingArm()
        {
            foreach (int prev in States)
            {
                foreach (int cur in States)
                {
                    string tag = "prev=" + prev + " cur=" + cur;
                    bool got = RepeatBuyRules.ShouldArmPending(prev, cur, true);
                    if (prev == 3 && cur == 0) Expect(got, "pending-arm-on-completed-to-idle", tag);
                    else Expect(!got, "pending-arm-only-on-completed-to-idle", tag);
                    Expect(!RepeatBuyRules.ShouldArmPending(prev, cur, false), "pending-arm-needs-armed", tag);
                }
            }
        }

        private static void BuySession()
        {
            foreach (int st in States)
            {
                string tag = "state=" + st;
                Expect(RepeatBuyRules.ShouldLockBuySession(true, st) == (st == 3),
                    "buy-session-locks-on-completed", tag);
                Expect(!RepeatBuyRules.ShouldLockBuySession(false, st),
                    "buy-session-needs-armed", tag);
            }
            var locked = CoinBase();
            locked.RepeatBuySession = true;
            Expect(!RepeatBuyRules.DecideCoinThrow(locked), "buy-session-blocks-coin",
                "锁定后本次按住不得再撒币");
        }

        private static void Latch()
        {
            foreach (int st in States)
            {
                string tag = "state=" + st;
                bool holds = st == 2 || st == 3;
                Expect(RepeatBuyRules.HoldsTarget(st) == holds, "latch-holds-target-spec", tag);
                Expect(RepeatBuyRules.LatchTargetId(7, st, 0) == 7, "latch-never-clears-latched", tag);
                Expect(RepeatBuyRules.LatchTargetId(0, st, 0) == 0, "latch-zero-stays-zero", tag);
                if (holds) Expect(RepeatBuyRules.LatchTargetId(7, st, 9) == 9, "latch-takes-observation-in-transaction", tag);
                else Expect(RepeatBuyRules.LatchTargetId(7, st, 9) == 7, "latch-ignores-observation-outside-transaction", tag);
                int once = RepeatBuyRules.LatchTargetId(7, st, 9);
                Expect(RepeatBuyRules.LatchTargetId(once, st, 9) == once, "latch-idempotent", tag);
            }
        }

        private static RepeatBuyInput CoinBase()
        {
            var i = Base();
            i.HasTarget = false;
            i.PayKeyDown = false;
            return i;
        }

        private static void CoinThrow()
        {
            Expect(RepeatBuyRules.DecideCoinThrow(CoinBase()), "coin-witness", "基准本应可撒币");
            var m = CoinBase();
            m.PayKey = false;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-needs-hold", "");
            m = CoinBase();
            m.PayKeyDown = true;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-not-on-real-edge", "");
            m = CoinBase();
            m.PayState = 2;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-only-in-idle", "");
            m = CoinBase();
            m.Armed = false;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-needs-armed", "");
            m = CoinBase();
            m.HasTarget = true;
            m.TargetVisible = true;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-blocked-by-visible-target", "");
            m = CoinBase();
            m.HasTarget = true;
            m.TargetVisible = false;
            Expect(RepeatBuyRules.DecideCoinThrow(m), "coin-allows-hidden-target", "有目标但无本地指示器即无交互面");
            m = CoinBase();
            m.RepeatBuySession = true;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-blocked-by-buy-session", "");
            m = CoinBase();
            m.NativeWouldBuy = true;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-yields-to-native-buy", "");
            m = CoinBase();
            m.CurrencyDroppingEnabled = false;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-needs-feature-enabled", "");
            m = CoinBase();
            m.HasDroppableCurrency = false;
            Expect(!RepeatBuyRules.DecideCoinThrow(m), "coin-needs-droppable-currency", "");

            var withPending = CoinBase();
            withPending.Pending = true;
            Expect(RepeatBuyRules.DecideCoinThrow(withPending) == RepeatBuyRules.DecideCoinThrow(CoinBase()),
                "coin-ignores-pending", "Pending 不应阻断撒币");

            var buy = Base();
            Expect(RepeatBuyRules.Decide(buy) == RepeatBuyVerdict.Proceed, "coin-exclusive-baseline", "");
            Expect(!RepeatBuyRules.DecideCoinThrow(buy), "coin-exclusive-with-buy", "");

            for (int mask = 0; mask < 512; mask++)
            {
                for (int bits = 0; bits < 16; bits++)
                {
                    var i = Base();
                    ApplyDecideBits(ref i, mask);
                    ApplyCoinBits(ref i, bits);
                    if (!RepeatBuyRules.DecideCoinThrow(i)) continue;
                    Expect(RepeatBuyRules.Decide(i) != RepeatBuyVerdict.Proceed,
                        "coin-exclusive-exhaustive", "mask=" + mask + " bits=" + bits);
                }
            }
        }

        private static readonly float[] Times = new float[]
        {
            -1f, 0f, 0.99f, 1f, 1.22f, 1.2201f, 1.23f, 1.35f, 100f
        };

        private static void Pace()
        {
            foreach (float now in Times)
            {
                foreach (float held in Times)
                {
                    foreach (float next in Times)
                    {
                        bool got = RepeatBuyRules.CoinPaceElapsed(now, held, next);
                        string tag = "now=" + now + " held=" + held + " next=" + next;
                        bool want = now >= held && now >= next;
                        Expect(got == want, "pace-exact", tag);
                        if (!(now >= held)) Expect(!got, "pace-blocked-before-hold-window", tag);
                        if (!(now >= next)) Expect(!got, "pace-blocked-before-next-at", tag);
                    }
                }
            }
            Expect(RepeatBuyRules.CoinPaceElapsed(1f, 1f, 1f), "pace-reflexive", "");
            for (int a = 0; a < Times.Length; a++)
            {
                for (int b = 0; b < Times.Length; b++)
                {
                    if (Times[b] < Times[a]) continue;
                    if (!RepeatBuyRules.CoinPaceElapsed(Times[a], 1f, 0.5f)) continue;
                    Expect(RepeatBuyRules.CoinPaceElapsed(Times[b], 1f, 0.5f),
                        "pace-monotone-in-now", "a=" + Times[a] + " b=" + Times[b]);
                }
            }
        }

        private static readonly float[][] Clocks = new float[][]
        {
            new float[] { 1.0f, 1.22f, 1.4f },
            new float[] { 1.23f, 1.22f, 0f },
            new float[] { 1.23f, 1.22f, 1.4f },
            new float[] { 0f, 0f, 0f }
        };

        private static void Candidate()
        {
            foreach (var c in Clocks)
            {
                for (int mask = 0; mask < 512; mask++)
                {
                    for (int bits = 0; bits < 16; bits++)
                    {
                        var i = Base();
                        ApplyDecideBits(ref i, mask);
                        ApplyCoinBits(ref i, bits);
                        bool got = RepeatBuyRules.CoinThrowCandidate(i, c[0], c[1], c[2]);
                        bool want = RepeatBuyRules.CoinPaceElapsed(c[0], c[1], c[2])
                            && RepeatBuyRules.DecideCoinThrow(i);
                        Expect(got == want, "candidate-exact",
                            "mask=" + mask + " bits=" + bits + " now=" + c[0]);
                    }
                }
            }
        }

        private static readonly float[][] ResolveClocks = new float[][]
        {
            new float[] { 1.0f, 0.2f },
            new float[] { 1.23f, 0.2f },
            new float[] { 0f, 0.12f },
            new float[] { 100f, 0.2f },
            new float[] { 1.23f, 0f }
        };

        private static void Resolve()
        {
            foreach (var c in ResolveClocks)
            {
                for (int mask = 0; mask < 512; mask++)
                {
                    for (int bits = 0; bits < 16; bits++)
                    {
                        var i = Base();
                        ApplyDecideBits(ref i, mask);
                        ApplyCoinBits(ref i, bits);
                        var d = RepeatBuyRules.ResolveCoinThrow(i, c[0], c[1]);
                        Expect(d.ShouldFire == RepeatBuyRules.DecideCoinThrow(i),
                            "resolve-shouldfire-independent-of-clock",
                            "mask=" + mask + " bits=" + bits + " now=" + c[0]);
                        Expect(d.NextAt == c[0] + c[1], "resolve-next-at-exact",
                            "mask=" + mask + " next=" + d.NextAt + " want=" + (c[0] + c[1]));
                        Expect(d.NextAt >= c[0], "resolve-next-at-not-before-now",
                            "now=" + c[0] + " next=" + d.NextAt);
                    }
                }
            }
        }

        private static void Box()
        {
            var b = new NearbyAnchorBox();
            b.Add(10f, 20f);
            b.Add(30f, 40f);
            b.Add(15f, 25f);
            b.Add(12f, 22f);
            Expect(b.Count == 4 && b.HasAny, "box-count", "count=" + b.Count);
            Expect(b.TopY == 20f && b.BottomY == 40f, "box-vertical-bounds", "top=" + b.TopY + " bottom=" + b.BottomY);
            Expect(System.Math.Abs(b.CenterX - 20f) < 0.0001f, "box-center", "cx=" + b.CenterX);

            var permuted = new NearbyAnchorBox();
            permuted.Add(12f, 22f);
            permuted.Add(30f, 40f);
            permuted.Add(10f, 20f);
            permuted.Add(15f, 25f);
            Expect(permuted.TopY == b.TopY && permuted.BottomY == b.BottomY
                && System.Math.Abs(permuted.CenterX - b.CenterX) < 0.0001f, "box-order-invariant", "");

            var single = new NearbyAnchorBox();
            single.Add(7f, 9f);
            Expect(single.HasAny && System.Math.Abs(single.CenterX - 7f) < 0.0001f
                && single.TopY == 9f && single.BottomY == 9f, "box-single-point", "");

            var empty = new NearbyAnchorBox();
            Expect(!empty.HasAny && empty.Count == 0, "box-empty", "");
            Expect(!float.IsNaN(b.CenterX) && !float.IsNaN(b.TopY) && !float.IsNaN(b.BottomY),
                "box-finite-inputs-finite-output", "");

            var nan = new NearbyAnchorBox();
            nan.Add(float.NaN, 5f);
            nan.Add(10f, 6f);
            Notes.Add("包围盒反例：Add(NaN,5) 后 HasAny=" + nan.HasAny + "、CenterX=" + nan.CenterX
                + "、TopY=" + nan.TopY + "；非有限投影坐标会穿透到 GUI 矩形，调用方须自证有限。");
        }

        private static void LocaleSync()
        {
            string[] chinese = new string[]
            {
                "zh", "zh-hans", "zh-Hant", "zh_CN", "zh-Hans-CN",
                "Chinese", "chinese simplified", "  ZH  ", "chineseX"
            };
            string[] other = new string[] { "en", "de", "ja", "fr", "", "   ", "zhx", "en-US" };
            foreach (string code in chinese)
                Expect(InteractionLocale.IsChineseCode(code), "locale-chinese-corpus", "code=" + code);
            foreach (string code in other)
                Expect(!InteractionLocale.IsChineseCode(code), "locale-other-corpus", "code=" + code);
            Expect(!InteractionLocale.IsChineseCode(null), "locale-null-not-chinese", "");

            bool first = InteractionLocale.Sync("en");
            bool again = InteractionLocale.Sync("en");
            bool chineseSwitch = InteractionLocale.Sync("zh-Hant");
            bool englishWhileChinese = InteractionLocale.English;
            bool caseOnly = InteractionLocale.Sync("zh-hant");
            bool back = InteractionLocale.Sync("en");
            Expect(first, "sync-first-change", "");
            Expect(!again, "sync-idempotent", "");
            Expect(chineseSwitch && !englishWhileChinese, "sync-switch-to-chinese", "");
            Expect(caseOnly, "sync-case-only-counts-as-change", "仅大小写变化也返回 true（会刷缓存，不改变语义）");
            Expect(back && InteractionLocale.English, "sync-back-to-english", "");
            Expect(InteractionLocale.Code == "en", "sync-keeps-code-verbatim", "code=" + InteractionLocale.Code);
            Expect(InteractionLocale.English == !InteractionLocale.IsChineseCode(InteractionLocale.Code),
                "sync-flag-consistent-with-code", "");
        }

        private static void TextTable()
        {
            InteractionLocale.Sync("zh-hans");
            Expect(InteractionText.Currency("Coins") == "金币", "text-zh-coins", "");
            Expect(InteractionText.Currency("Gems") == "宝石", "text-zh-gems", "");
            Expect(InteractionText.Currency("Crown") == "王冠", "text-zh-crown", "");
            Expect(InteractionText.Currency("Skulls") == "骷髅", "text-zh-skulls", "");
            Expect(InteractionText.Currency("Shades") == "灵魂", "text-zh-shades", "");
            Expect(InteractionText.Currency("Merchandise") == "货物", "text-zh-goods", "");
            Expect(InteractionText.Currency("Candle") == "蜡烛", "text-zh-candle", "");
            Expect(InteractionText.Currency("Egg") == "蛋", "text-zh-egg", "");
            Expect(InteractionText.Currency("Mystery") == "Mystery", "text-unknown-passthrough", "");
            Expect(InteractionText.Currency(null) == "", "text-null-currency-total", "");
            Expect(InteractionText.Price(0, "Coins") == "", "price-zero-empty", "");
            Expect(InteractionText.Price(-5, "Coins") == "", "price-negative-empty", "");
            Expect(InteractionText.Price(5, "Coins") == "5 金币", "price-format-zh", "");
            Expect(InteractionText.Price(5, null).Trim() == "5", "price-null-currency-total", "");

            InteractionLocale.Sync("en");
            Expect(InteractionText.Currency("Merchandise") == "Goods", "text-en-merchandise", "");
            Expect(InteractionText.Currency("Coins") == "Coins", "text-en-passthrough", "");
            Expect(InteractionText.Price(5, "Coins") == "5 Coins", "price-format-en", "");
            Notes.Add("文案反例：Price(5, null) 实为 [" + InteractionText.Price(5, null)
                + "]（末尾留空格）；上游币种来自枚举 ToString，永不为空，故只记录不设门禁。");
        }
    }
}
'@

$script:LayoutHarness = @'
namespace __NS__
{
    public struct Vector2
    {
        public float x;
        public float y;
        public Vector2(float a, float b) { x = a; y = b; }
    }

    public struct Rect
    {
        public float x;
        public float y;
        public float width;
        public float height;
        public Rect(float a, float b, float c, float d) { x = a; y = b; width = c; height = d; }
    }

    public static class LayoutChecks
    {
        public static readonly System.Collections.Generic.List<string> Failures =
            new System.Collections.Generic.List<string>();
        public static readonly System.Collections.Generic.List<string> Notes =
            new System.Collections.Generic.List<string>();
        public static long Evaluations;

        private static void Expect(bool ok, string prop, string detail)
        {
            Evaluations = Evaluations + 1;
            if (!ok) Failures.Add(prop + " :: " + detail);
        }

        public static void Run()
        {
            float[] xs = new float[] { 0f, 1f, 6f, 500f, 1000f, 1001f, 5000f };
            float[] ys = new float[] { 0f, 1f, 2f, 3f, 300f, 799f, 800f, 2000f };
            float[] bottoms = new float[] { 0f, 280f, 790f, 2000f };
            float[][] viewports = new float[][]
            {
                new float[] { 0f, 0f, 1000f, 800f },
                new float[] { 0f, 0f, 120f, 800f },
                new float[] { 0f, 0f, 1000f, 35f },
                new float[] { 0f, 300f, 1000f, 500f }
            };
            float[][] sizes = new float[][]
            {
                new float[] { 100f, 20f },
                new float[] { 0f, 0f },
                new float[] { 1f, 40f },
                new float[] { 600f, 20f },
                new float[] { 60f, 20f }
            };

            foreach (float x in xs)
            {
                foreach (float y in ys)
                {
                    foreach (float bottom in bottoms)
                    {
                        foreach (var v in viewports)
                        {
                            foreach (var ns in sizes)
                            {
                                foreach (var ps in sizes)
                                {
                                    CheckCase(x, y, bottom, v, ns, ps);
                                }
                            }
                        }
                    }
                }
            }

            // 反例见证：锚点在视口外时本函数不兜底。视口矩形 (0,0,1000,400) 在 1080 高的屏幕里
            // 占 GUI 纵向 680..1080；锚点 y=1500、底边 1520（满足包围盒 bottom ≥ topCenter）时
            // 上方分支仍落在视口以下。调用侧投影容差为 0，所以这个输入在实际链路里不可达。
            NearbyLabelLayout.Rects witness;
            bool accepted = NearbyLabelLayout.TryPlace(
                new Vector2(500f, 1500f), 1520f, new Vector2(100f, 20f), new Vector2(60f, 20f),
                new Rect(0f, 0f, 1000f, 400f), 680f, 1080f, out witness);
            if (accepted)
                Notes.Add("布局反例：锚点 y=1500、视口 GUI 纵向 680..1080 时 TryPlace 仍判可画，名称矩形 y="
                    + witness.Name.y + "（在视口外）；故其隐式前置条件是“锚点已落在视口内”，"
                    + "由调用侧投影（容差 0）保证，本函数不做纵向兜底。");
            else
                Notes.Add("布局反例已消失：锚点在视口外时 TryPlace 已返回 false。");
        }

        private static void CheckCase(float x, float y, float bottom, float[] v, float[] ns, float[] ps)
        {
            float screen = 1080f;
            float vpTop = screen - (v[1] + v[3]);
            float vpBottom = screen - v[1];
            var topCenter = new Vector2(x, y);
            var nameSize = new Vector2(ns[0], ns[1]);
            var priceSize = new Vector2(ps[0], ps[1]);
            var viewport = new Rect(v[0], v[1], v[2], v[3]);
            string tag = "x=" + x + " y=" + y + " bottom=" + bottom + " vp=" + v[2] + "x" + v[3]
                + " name=" + ns[0] + " price=" + ps[0];

            NearbyLabelLayout.Rects r;
            bool ok = NearbyLabelLayout.TryPlace(topCenter, bottom, nameSize, priceSize,
                viewport, vpTop, vpBottom, out r);
            if (!ok)
            {
                Expect(r.Name.width == 0f && r.Name.height == 0f
                    && r.Price.width == 0f && r.Price.height == 0f, "layout-failure-leaves-default", tag);
                return;
            }

            float minX = viewport.x + 6f;
            float maxX = viewport.x + viewport.width - 6f;
            Expect(r.Name.x >= minX - 0.001f, "layout-name-left-margin", tag);
            Expect(r.Name.x + r.Name.width <= maxX + 0.001f, "layout-name-right-margin", tag);
            Expect(r.Price.x >= minX - 0.001f, "layout-price-left-margin", tag);
            Expect(r.Price.x + r.Price.width <= maxX + 0.001f, "layout-price-right-margin", tag);
            Expect(r.Name.x + r.Name.width <= topCenter.x + 0.001f, "layout-anchor-left-clear", tag);
            Expect(r.Price.x >= topCenter.x - 0.001f, "layout-anchor-right-clear", tag);
            Expect(r.Name.x + r.Name.width <= r.Price.x + 0.001f, "layout-no-overlap", tag);

            float lineHeight = nameSize.y > priceSize.y ? nameSize.y : priceSize.y;
            Expect(r.Name.y + lineHeight <= topCenter.y + 0.001f || r.Name.y >= bottom - 0.001f,
                "layout-vertical-side", tag);

            // 条件定理的前置：包围盒语义 bottom ≥ topCenter，且锚点已落在视口纵向内。
            // 满足前置时，上下两个分支都会被钳回视口；不满足时本函数不作保证（见见证）。
            bool validAnchor = bottom >= y && y >= vpTop && y <= vpBottom;
            if (validAnchor)
                Expect(r.Name.y >= vpTop - 0.001f && r.Name.y + lineHeight <= vpBottom + 0.001f,
                    "layout-inside-viewport-when-anchor-valid", tag);

            NearbyLabelLayout.Rects again;
            bool okAgain = NearbyLabelLayout.TryPlace(topCenter, bottom, nameSize, priceSize,
                viewport, vpTop, vpBottom, out again);
            Expect(okAgain && again.Name.x == r.Name.x && again.Name.y == r.Name.y
                && again.Price.x == r.Price.x && again.Price.y == r.Price.y, "layout-deterministic", tag);
        }
    }
}
'@

function New-RulesProbe([string]$ns, [string]$sourceSuffix) {
    $locale = Read-ProbeSource 'Data/InteractionLocale.cs'
    $locale = $locale -replace 'namespace KingdomMod\.BetterInteractions\.Data;', "namespace $ns {"
    $text = Read-ProbeSource 'Data/InteractionText.cs'
    $text = $text -replace 'namespace KingdomMod\.BetterInteractions\.Data;', "namespace $ns {"
    $box = Read-ProbeSource 'Data/NearbyAnchorBox.cs'
    $box = $box -replace 'namespace KingdomMod\.BetterInteractions\.Data;', "namespace $ns {"
    $rules = $sourceSuffix
    $rules = $rules -replace 'namespace KingdomMod\.BetterInteractions\.Data;', "namespace $ns {"
    $harness = $script:RulesHarness.Replace('__NS__', $ns)
    $body = @($locale, $text, $box, $rules) | ForEach-Object { $_.Replace('internal ', 'public ') + "`n}" }
    Add-Type -TypeDefinition (($body -join "`n") + "`n" + $harness) -Language CSharp
}

function New-LayoutProbe([string]$ns) {
    $layout = Read-ProbeSource 'Hud/NearbyLabelLayout.cs'
    $layout = $layout -replace 'using UnityEngine;', ''
    $layout = $layout -replace 'namespace KingdomMod\.BetterInteractions\.Hud;', "namespace $ns {"
    $harness = $script:LayoutHarness.Replace('__NS__', $ns)
    Add-Type -TypeDefinition (($layout.Replace('internal ', 'public ') + "`n}") + "`n" + $harness) -Language CSharp
}

<#
运行全部命题。返回 Ok / Failures / Checks / Notes / RedOk；打印由调用方决定。
test.ps1 点源本文件后直接调用，不再另起 pwsh 进程。
#>
function Invoke-PropertyChecks {
    $failures = New-Object System.Collections.Generic.List[string]
    $notes = New-Object System.Collections.Generic.List[string]
    $checks = 0L
    $redOk = $false

    try {
        $original = Read-ProbeSource 'Data/RepeatBuyRules.cs'
        $mutated = $original.Replace(
            'if (!input.Armed) return RepeatBuyVerdict.NotArmed;',
            'if (!input.Armed) return RepeatBuyVerdict.NotPending;')
        if ($mutated -eq $original) { throw '反能力变异未生效：锚点未命中 Decide 的 NotArmed 守卫' }

        New-RulesProbe 'MutantProbe' $mutated
        [MutantProbe.PropertyChecks]::Run()
        $redOk = [MutantProbe.PropertyChecks]::Failures.Count -gt 0
        if (-not $redOk) {
            $failures.Add('red-capability :: 变异后的判定仍未触发任何命题失败，说明命题链是自证的')
        }

        New-RulesProbe 'PropertyProbe' $original
        [PropertyProbe.PropertyChecks]::Run()
        $checks += [PropertyProbe.PropertyChecks]::Evaluations
        foreach ($f in [PropertyProbe.PropertyChecks]::Failures) { $failures.Add($f) }
        foreach ($n in [PropertyProbe.PropertyChecks]::Notes) { $notes.Add($n) }

        New-LayoutProbe 'BiLayoutProbe'
        [BiLayoutProbe.LayoutChecks]::Run()
        $checks += [BiLayoutProbe.LayoutChecks]::Evaluations
        foreach ($f in [BiLayoutProbe.LayoutChecks]::Failures) { $failures.Add($f) }
        foreach ($n in [BiLayoutProbe.LayoutChecks]::Notes) { $notes.Add($n) }
    }
    catch {
        $failures.Add('compile :: ' + $_.Exception.Message)
    }

    return [pscustomobject]@{
        Ok       = ($failures.Count -eq 0)
        Failures = $failures
        Checks   = $checks
        Notes    = $notes
        RedOk    = $redOk
    }
}

if ($MyInvocation.InvocationName -ne '.') {
    $r = Invoke-PropertyChecks
    foreach ($n in $r.Notes) { Write-Host "NOTE  $n" }
    if ($r.Ok) {
        Write-Host "PASS  属性：穷举 $($r.Checks) 次判定，全部命题成立；反能力变异已判红"
        exit 0
    }
    $groups = $r.Failures | Group-Object { ($_ -split ' :: ')[0] } | Sort-Object Count -Descending
    foreach ($g in $groups) {
        Write-Host ("FAIL  {0} × {1}  例：{2}" -f $g.Name, $g.Count, ($g.Group | Select-Object -First 1))
    }
    Write-Host ("失败合计 {0} 条 / 穷举 {1} 次" -f $r.Failures.Count, $r.Checks)
    exit 1
}
