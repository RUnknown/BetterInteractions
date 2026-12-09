# 单机日志复核（2026-12-05）

本文件保留开发期单机实测的样本与结论；提交号、构建指纹、内部路径与其它插件状态已省略。日志里的 `0.1.0` 是当次构建的版本；当前版本见 README。

## 第二次实测（15:52 日志）

- 本次会话日志已出现 `加载完成` 与 `补丁注入完成：1 条`，说明新构建已加载。
- 事件统计：`续买待续` 40 次；`CannotPay` 14 次、`SelectedNotReady` 4 次、`NoTarget` 3 次、`TargetChanged` 1 次。
- `CannotPay` 样本：`same=True canPay=False currency=True`，目标暂时不可支付；Pending 按设计保留，未误消费。
- `SelectedNotReady` 样本：`selected` 与 `target` 为同一实例，`dist=0.618`，超过 0.5；Pending 保留。
- 三次 `NoTarget` 与一次 `TargetChanged` 是实际消费 Pending 的路径；其中一次 `target` 与 `selected` 同实例却 `same=False`，暴露目标解析回退可能取到另一实例。
- 结论：观察到的“几次不续”主要是目标瞬断/目标解析误判，不是补丁未注入；`CannotPay` 是目标暂不可支付，属于设计内暂停。

## 第一次日志（11:49 会话）

## 会话事实

- BepInEx 日志启动：`2026-12-05 11:49:38`，Unity `6000.3.8f1`，BepInEx `6.0.0-be.793`。
- BetterInteractions 加载：`Loading [更好的交互 0.1.0]`。
- 部署件写入时间 `14:49:26`，但它仍是加日志之前的旧构建。
- 日志中没有 `加载完成：assembly=`，也没有任何 `续买待续` / `续买未续` 行；这说明该局加载的是加日志之前的旧 DLL，而不是 14:49 后的构建。

## 结论

- 日志未出现异常或补丁失败信息；但不能据此判定长按续买正常。
- 该局没有 HoldBuy 判定证据，无法回答“哪一步没续”。需要重启游戏加载新 DLL 后复现，读取新增的 `续买待续` 与 `续买未续` 行。
- 新增日志只在 BepInEx 日志，不创建自有诊断文件；不改变补丁参数与判定顺序。

## 第三次实测（16:06 日志）

- 加载件已在位；`补丁注入完成` 与 `加载完成` 均出现。
- 事件统计：`续买待续` 35；`SelectedNotReady` 80（其中 target `-83274` 67 次，`-74846` 13 次）；`CannotPay` 7；`NoCurrency` 2；`NoTarget` 1；`TargetChanged` 0。
- `SelectedNotReady` 样本：`target=-83274 selected=-83274 same=True canPay=True currency=True dist=0.611~0.718 ready=False`。原生已选中同一目标，但 `NativeTargetReady` 先按 `distance > 0.5` 拒绝。
- 结论：上一版修掉了 `TargetChanged`（本次 0 次），但暴露出第二个真实缺陷——`0.5` 被当成所有目标的可付硬上限；原生的可付距离应由目标自己的 `playerPayDistance` 决定。目标被选中时继续用 0.5 会把 0.61 这种距离永久卡在 `SelectedNotReady`。
- `CannotPay`/`NoCurrency` 按设计保留 Pending；这次未出现 `TargetChanged`。

## 上一轮修复（15:54，已由 16:06 实测检验）

- `HoldBuy.ResolveTarget`：原生 `selectedPayable` 与锁存 `TargetId` 相同时直接返回该对象，不再让 `GetClosestPayable` 的邻近对象把它误判为 `TargetChanged`。
- `AfterCall`：交易态之外也保留同一选中目标的实物，原生短暂清空 `selectedPayable` 时仍可从 `_targets` 取回，避免一次瞬断被消费为 `NoTarget`。
- 16:06 实测已确认 `TargetChanged` 从 1 次降到 0 次；但 `SelectedNotReady` 升到 80 次。

## 距离修复（16:07，已被 16:29 的共享目标改造取代）

- `NativeTargetReady`：不再用 `0.5` 当所有目标的硬上限；目标已选中时，距离上限取 `playerPayDistance`，为 0 时才退回 `PayableRange=0.5`。
- `ResolveTarget`：同一选中目标 / 同一锁存实物不再因 `>0.5` 被丢掉，交给 `NativeTargetReady` 按目标自己的距离判定。
- 这次实测仍可能把距离当判据，未再采用。

## 第六次改造（17:12，按住即会话）

- 定案不设宽限上限：按住就是续买会话。
- `NoTarget` / `TargetHidden` / `CannotPay` / `NoCurrency` 全部保留 Pending；同一 `TargetId` 恢复后继续。
- `TargetChanged` 立即消费；松手由 `BeforeCall` 的 `!payKey` 分支立即清空。
- 删除 `TargetGraceSeconds`、`LastTargetSeen` 与全部计时字段；不会再出现“等 2 秒后断”的中间态。
- 部署件已更新；按当时的门禁口径通过，待实机复验。

## 第五次改造（宽限，已被第六次取代）

- 先采用 **200ms**：单帧约 13–17ms，理论上覆盖一两帧。
- 17:01 实测：7 次 `NoTarget` 全部 `grace=False`，200ms 没有覆盖实际空窗。`CannotPay` 日志被节流到每秒一条，行号相邻不代表时间相邻。
- 调整为 **2000ms**：仅 `NoTarget` / `TargetHidden`、仍按住、同一 `TargetId` 且最后一次看到有效目标在 2 秒内保留 Pending。
- 松手在 `BeforeCall` 的 `!payKey` 分支立即清空状态，宽限不会跨过结束长按；`TargetChanged` 仍立即消费。
- 代价是“按住但目标消失又回来”最多等 2 秒；仍需实机复验确认不会误续。

## 第四次实测（16:44 日志）

- `补丁注入完成`、`加载完成` 均在位。
- 事件统计：`续买待续` 55；`CannotPay` 5；`NoTarget` 5；`SelectedNotReady`、`TargetChanged`、`TargetHidden` 均为 0。
- 5 次 `NoTarget` 全部紧跟在 `CannotPay` 后一帧，形态固定：
  `why=CannotPay target=-82730 selected=-82730 visible=True canPay=False`
  → `why=NoTarget target=-82730 selected=0 visible=False hasTarget=False`
- 这是原生在结算/不可支付窗口里把 `selectedPayable` 清空，标签随之消失；按“标签/交互面消失即中断”的共享目标语义，`NoTarget` 消费 Pending 是设计行为，不是补丁未注入。
- 代价：标签短暂消失也会断链；如果要求跨过这种一帧空窗，需要另定“短暂消失宽限”规则，而不是恢复距离判定。

## 共享目标改造（16:29）

依据：拆分前 `HoldBuy` 只读 `selectedPayable` 与 `SelectedReady`；原生货币指示器本身就是交互面把关，不能再加距离守卫，否则会误杀宽建筑。

- 新增 `Data/InteractionTarget.cs`：标签与续买共用的 `HasVisibleIcons` 只读判据。
- `NearbyAnchor` 改用 `InteractionTarget.HasVisibleIcons`。
- `HoldBuy` 目标判据改为“`player.selectedPayable` + 本地货币指示器 + `CanPay`”；删除 `ResolveTarget`、`NativeTargetReady`、`_targets`、`PayableRange` 与全部距离字段。
- 新增 `TargetHidden` 结论：目标存在但标签不可见（无指示器）时返回该结论；当时 `ConsumesPending` 包含它，17:12 的“按住即会话”改为保留 Pending。
- 测试锁住“同源 + 无距离副本”，`rules` 锁当时的 `TargetHidden` 消费语义（当前语义以 `RepeatBuyRules.ConsumesPending` 为准）。
- 仍未实机复验。
