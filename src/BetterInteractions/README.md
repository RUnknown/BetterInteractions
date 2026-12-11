# BetterInteractions（更好的交互）

Kingdom Two Crowns 的 BepInEx 6 插件（IL2CPP）：长按续买与附近交互标签。两项能力始终同时启用，没有开关。

- GUID：`com.runknown.BetterInteractions`
- 版本：`1.0.2`
- 依赖：BepInEx 6（IL2CPP）

## 安装

1. 安装 BepInEx 6 的 IL2CPP 版本。
2. 把 `BetterInteractions.dll` 放入 `BepInEx/plugins/BetterInteractions/`。
3. 启动游戏；不需要配置文件，也不生成自有数据文件。

卸载：删除 `BepInEx/plugins/BetterInteractions/` 后重启游戏。

## 兼容性

开发与实测环境：Kingdom Two Crowns（Steam build 27119675）/ Unity 6000.3.8f1 / IL2CPP / BepInEx 6.0.0-be.793。

游戏更新后 BepInEx 会重新生成 interop；若游戏类型或 `Player.UpdatePayState` 签名变化，本插件可能需要重新编译。补丁注入失败会写 BepInEx 日志，附近标签仍可用。

## 行为

- 长按续买：按住支付键完成一笔后不松手，在原生 `selectedPayable` 仍有本地货币指示器时补一个本地按下沿。普通不可支付、缺币种、目标或指示器消失都保留待续；同目标恢复后继续，不设时限。换到另一个有本地指示器的目标时 `TargetChanged` 中断；松手、换局或读档立即清空。
- 空地按住撒币：没有原生交互面且本次按住未成交过时，用同一个本地按下沿按 0.22s 首发、0.12–0.20s 间隔连续撒币；节奏是插件自定，随机数由插件内生成器产生，不读取原生 `timeBetweenCoins`，也不启用原生 `autoDropCoins`，不推进游戏全局随机序列。交互面 = 原生 `selectedPayable` 且带本地货币指示器：买不起或暂不可支付时仍算交互面，按住不会撒币；目标没有本地指示器才视为空地。本次按住只要成交过一笔即锁定为购买会话，后续不再撒币，不依赖按下瞬间的预测。撒币沿与原生支付同源，本帧按下会开交易时让路：一次按住全程不会触发购买；购买必须松开后重新在可交互点按下。
- 附近交互：在原生货币指示器上方显示名称与价格；名称用共享内置表，币种用本插件中英内置表，跟随游戏当前语言——简体中文与繁体中文用中文表，其他语言用英文表；在游戏中切换语言后标签在至多 0.25 秒内按新语言重画。不读取用户自定义 `Language.*.cfg`。

## 改动前先读

判定口径的可执行版本在 `tests/`：`test.ps1` 钉住目标来源、Pending 语义、撒币让路与布局；
`property.ps1` 把判定链、Pending 守恒、目标锁存、撒币互斥与限速、布局与包围盒、语言判定写成穷举属性命题，
并内置变异反能力；`host-lifecycle.ps1` 钉住采样、复位与卸载。改行为前先跑这几套。

## 零承诺

- 零配置：不生成 `com.runknown.BetterInteractions.cfg`，不读任何外部配置键。
- 零自有数据：不创建配置目录、诊断文件或性能数据文件；BepInEx 自身日志不在承诺范围。
- 纯客户端：不新增 RPC、不拦截 RPC，也不直接写游戏字段；成交仍由游戏原有流程与授权决定。
- 输入同源：不读取 `UnityEngine.Input`、不硬编码键位；输入只来自游戏传入的支付键参数。
- 随机同源：不消费 `UnityEngine.Random`；撒币间隔由插件内生成器产生，游戏随机序列不受影响。

## 边界（未验证项不写成结论）

- 键盘、手柄、触屏与重映射设备尚未逐项实机对照；只能说插件未自行读取输入设备。
- 本体与 DLC 的名称词条有静态覆盖；HoldBuy 对全部 DLC 特殊支付目标的行为未逐类实机验证。
- Nearby 的分屏绘制仅在开发期取样；HoldBuy 分屏双人同时操作未验证。
- 联机主机/客机安装矩阵、高延迟、主机拒绝与重复成交尚未取得权威证据；不得宣称"完全兼容联机"。
- 联机时补丁只作用于具备本地控制权的席位（`hasLocalAuthority`），单边安装不会替另一侧操作；游戏中临时操控他人单位时不生效。会话起点会在 BepInEx 日志写一行两席位的在场/本地控制权与 pid，用于联机取证，不创建自有文件。
- 无选中目标时不枚举指示器、不做投影、不建 GUIContent；仍有轻量 OnGUI 与状态检查，性能未做装/不装同场景 A/B。

## 构建

需要 .NET SDK（可编 `net6.0`）与已装入游戏的 BepInEx 6 IL2CPP。首次运行游戏，让 BepInEx 生成 `BepInEx/interop/`；缺少这些游戏类型时编译会失败。

仓库根的 `game` 链接指向游戏目录；没有链接时，把 `LocalGame.props.example` 复制到仓库根并改名为 `LocalGame.props`，填入 `GameBepInExRoot`。该文件含本机路径，不要提交。

在插件工程所在目录执行：

```bash
dotnet build BetterInteractions.csproj -c Debug -p:BepInExPluginsPath=<游戏目录>/BepInEx/plugins/
```

传了 `BepInExPluginsPath` 时，构建后会把 DLL 与 pdb 复制到该路径下的 `BetterInteractions/`；不传则只落 `bin/`。发布只分发 `BetterInteractions.dll`；`pdb` 可能含本机构建路径，不随发布件提供。发布构建用 `-c Release`：该配置会把 PDB 的源码路径归一化为 `/_/`。

## 测试

```bash
pwsh -File tests/test.ps1 -StaticOnly
pwsh -File tests/host-lifecycle.ps1
```

`test.ps1` 不带 `-StaticOnly` 时还会跑 IL 审计与产物断言，需要先构建；当前布局没有可用的 IL 审计脚本时，该步明确 SKIP。

## 许可证

MIT，见本目录 `LICENSE`。本插件与 Kingdom Two Crowns 的开发商及发行商无关联。

## 鸣谢 / Acknowledgments

本实现全部自行重写；参考过以下公开项目，其原始版权归各自作者：

- [kingdom-advisor](https://github.com/boyl/kingdom-advisor)（MIT）
- [FredApps 的 Kingdom 系列 mod](https://github.com/FredApps/KingdomMod)（MIT）
- [BepInEx / Harmony / Il2CppInterop 官方文档与源码](https://github.com/BepInEx)

第三方项目仅作参考，未复制其代码。
