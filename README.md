# BetterInteractions

**Kingdom Two Crowns 插件：长按续买、空地连续撒币、附近交互标签。**

Version 1.0.0 · BepInEx 6 (IL2CPP) · MIT · [Changelog](CHANGELOG.md)

[中文](#中文) · [English](#english)

## 中文

### 简介

BetterInteractions 是《Kingdom Two Crowns》的 BepInEx 6（IL2CPP）插件。它让支付键在按住时持续有效，并在原生货币指示器上方显示当前交互目标的名称与价格。零配置、零自有数据，不新增网络请求。

### 功能

- **长按续买**：按住支付键完成一笔后不松手，只要原生 `selectedPayable` 仍有本地货币指示器，就补一个本地按下沿。普通不可支付、缺币种、目标或指示器消失时保留待续；同一目标恢复后继续，不设时限。换目标、松手、换局或读档立即清空。
- **空地按住撒币**：没有目标且本次按住未进入续买会话时，用同一个本地按下沿按 0.22 秒首发、0.12–0.20 秒随机间隔连续撒币。节奏由插件决定，不读取原生 `timeBetweenCoins`，也不启用原生 `autoDropCoins`。本帧按下会开交易时让路：一次按住不会顺手购买。
- **附近交互标签**：在原生货币指示器上方显示名称与价格。名称使用内置中英词条表，币种使用插件内置表，按系统语言选择中文或英文。
- **零配置**：不生成 `com.runknown.BetterInteractions.cfg`，没有开关，所有能力常开。
- **零自有数据**：不创建配置目录、诊断文件或性能数据文件；只写 BepInEx 自身日志。
- **纯客户端**：不新增 RPC、不拦截 RPC，不直接写游戏字段；成交仍由游戏原有流程与授权决定。

### 兼容性

- 开发与实测环境：Kingdom Two Crowns（Steam build 27119675）/ Unity 6000.3.8f1 / IL2CPP / BepInEx 6.0.0-be.793。
- 单机、分屏、联机（主机/客机）、本体与 DLC 是设计目标；联机权威证据、设备矩阵、DLC 特殊支付目标与性能 A/B 尚未完成，详见“已知边界”。
- 游戏更新后 BepInEx 会重新生成 interop；若游戏类型或 `Player.UpdatePayState` 签名变化，可能需要重新编译。

### 安装

1. 安装 BepInEx 6 的 IL2CPP 版本。
2. 把发布包解压到游戏根目录，确认存在 `BepInEx/plugins/BetterInteractions/BetterInteractions.dll`。
3. 启动游戏。

### 卸载

删除 `BepInEx/plugins/BetterInteractions/`，重启游戏。

### 配置与数据

本插件没有配置项、不生成 cfg，也不写自有数据文件。输入只来自游戏传入的支付键参数，不读取 `UnityEngine.Input`，不硬编码键位。

### 已知边界

- **联机**：主机/客机安装矩阵、高延迟、主机拒绝与重复成交尚未取得权威证据；不要把它当作“完全兼容联机”。
- **设备**：键盘、手柄、触屏与重映射设备尚未逐项实机对照；只能说插件未自行读取输入设备。
- **DLC**：本体与 DLC 的名称词条有静态覆盖；特殊支付目标未逐类实机验证。
- **分屏**：附近标签只有开发期样本；长按续买的双人同时操作未验证。
- **性能**：未做装/不装同场景 A/B。
- 本插件与 Kingdom Two Crowns 的开发商及发行商无关联。

### 从源码构建

需要 .NET SDK（可编 `net6.0`）、已装入游戏的 BepInEx 6 IL2CPP，并先运行游戏生成 `BepInEx/interop/`。

    cp LocalGame.props.example LocalGame.props
    # 编辑 LocalGame.props，填入 GameBepInExRoot
    dotnet build src/BetterInteractions/BetterInteractions.csproj -c Release

发布构建使用 `-c Release`，PDB 的源码路径会归一化为 `/_/`。发布只分发 DLL，不附带 PDB。

### 测试

    pwsh -File src/BetterInteractions/tests/test.ps1 -StaticOnly
    pwsh -File src/BetterInteractions/tests/host-lifecycle.ps1

完整测试需要先构建 DLL；没有配套 IL 审计脚本时，T1 会明确 SKIP。

### 维护者发布

发布通过 GitHub Actions 手动执行：Actions → Release → Run workflow，输入版本标签（如 `v1.0.0`）。工作流会在自托管 Windows runner 上构建、测试、打包并创建 GitHub Release；runner 需要已安装 .NET SDK、PowerShell 7、游戏与 BepInEx，并配置仓库 secret `GAME_BEPINEX_ROOT`。GitHub 托管 runner 没有游戏 interop 文件，无法完成编译。

### 许可证

MIT，见 `LICENSE`。你可以自由使用、修改和再分发，但需保留版权与许可声明。

### 致谢

本实现全部自行重写；参考过以下公开项目，其原始版权归各自作者：

- kingdom-advisor（MIT）
- FredApps 的 Kingdom 系列 mod（MIT）
- BepInEx / Harmony / Il2CppInterop 官方文档与源码

第三方项目仅作参考，未复制其代码。

## English

### Overview

BetterInteractions is a BepInEx 6 (IL2CPP) plugin for Kingdom Two Crowns. It keeps the pay key effective while held and shows the name and price of the current interaction target above the native currency indicators. It is zero-configuration and writes no data of its own.

### Features

- **Hold-to-repeat purchases**: after completing a purchase, keep the pay key held. While the native `selectedPayable` still has local currency indicators, the plugin adds a local press edge. Unpayable targets, missing currency, or a missing target/indicator keep the session pending; it resumes on the same target without a time limit. Releasing the key, changing targets, or starting a new session clears it.
- **Coin throwing on empty ground**: with no target and no repeat-buy session, the same local press edge throws coins at 0.22 s for the first coin, then at random 0.12–0.20 s intervals. The cadence is plugin-defined; it does not read native `timeBetweenCoins` or enable native `autoDropCoins`. If the press would start a transaction, the plugin yields, so one hold does not buy by accident.
- **Nearby interaction labels**: show the name and price above the native currency indicators, using built-in Chinese/English name and currency tables selected by system language.
- **Zero configuration**: no `com.runknown.BetterInteractions.cfg`, no toggle; both features are always on.
- **No data of its own**: no config directory, diagnostics, or performance files; only BepInEx's own log.
- **Client-side**: no new or intercepted RPCs, no direct game-field writes. Transactions still follow the game's own flow and authority.

### Compatibility

- Developed and tested with Kingdom Two Crowns (Steam build 27119675) / Unity 6000.3.8f1 / IL2CPP / BepInEx 6.0.0-be.793.
- Single-player, split-screen, multiplayer (host/client), base game, and DLC are design targets. Multiplayer authority evidence, device matrix, DLC special payment targets, and performance A/B are not complete; see "Known limitations".
- BepInEx regenerates interop after a game update. If game types or the `Player.UpdatePayState` signature change, a rebuild may be required.

### Installation

1. Install BepInEx 6 for IL2CPP.
2. Extract the release archive into the game root; verify `BepInEx/plugins/BetterInteractions/BetterInteractions.dll` exists.
3. Launch the game.

### Uninstall

Delete `BepInEx/plugins/BetterInteractions/` and restart.

### Configuration and data

No configuration, no cfg file, no data files. Input comes only from the game-supplied pay-key arguments; the plugin does not read `UnityEngine.Input` or hard-code keys.

### Known limitations

- **Multiplayer**: host/client install matrix, high latency, host rejection, and duplicate transactions have no authoritative evidence yet; do not describe it as "fully multiplayer compatible".
- **Devices**: keyboard, gamepad, touch, and remapped devices have not been individually verified in-game; the plugin only avoids reading input devices itself.
- **DLC**: names have static coverage; special payment targets have not been verified per type.
- **Split-screen**: nearby labels have only development-time samples; simultaneous two-player repeat-buy is unverified.
- **Performance**: no install/uninstall A/B in the same scene.
- Not affiliated with the developers or publishers of Kingdom Two Crowns.

### Build from source

Requires .NET SDK (able to target `net6.0`), BepInEx 6 IL2CPP installed in the game, and one game launch to generate `BepInEx/interop/`.

    cp LocalGame.props.example LocalGame.props
    # fill GameBepInExRoot
    dotnet build src/BetterInteractions/BetterInteractions.csproj -c Release

Release builds normalize PDB source paths to `/_/`. Publish the DLL only; do not ship the PDB.

### Tests

    pwsh -File src/BetterInteractions/tests/test.ps1 -StaticOnly
    pwsh -File src/BetterInteractions/tests/host-lifecycle.ps1

The full test needs a built DLL; T1 reports SKIP when no IL audit script is available.

### Maintainer release

Run GitHub Actions manually: Actions → Release → Run workflow, enter a version tag such as `v1.0.0`. The job builds, tests, packages, and creates a GitHub Release on a self-hosted Windows runner with .NET SDK, PowerShell 7, the game, and BepInEx installed, using the repository secret `GAME_BEPINEX_ROOT`. GitHub-hosted runners lack the game interop files and cannot compile the plugin.

### License

MIT; see `LICENSE`. You may use, modify, and redistribute it with the copyright and license notice preserved.

### Credits

The implementation was written from scratch. Public projects consulted:

- kingdom-advisor (MIT)
- FredApps' Kingdom mods (MIT)
- BepInEx / Harmony / Il2CppInterop documentation and source

Third-party projects were used as references only; no code was copied.
