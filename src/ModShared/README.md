# ModShared

Kingdom Two Crowns BepInEx 6（IL2CPP）插件共用的源码层。独立 MIT 仓；使用方通过 `git subtree` 内嵌，不复制子集、不使用 submodule。

## 分层

| 目录 | 约束 |
|---|---|
| `core/` | 零游戏类型。可被任意 BepInEx IL2CPP 插件复用 |
| `ktc/` | Kingdom Two Crowns（KTC）专有；只允许 `Game` / `Kingdom` / `Camera` 白名单类型 |

`core/build/BepInExMod.props` 是构建契约深模块：调用方只提供 `GameBepInExRoot` 与 `BepInExPluginsPath`，TFM、C#10、BepInEx 引用、interop 通配与部署目标都藏在实现里。默认取仓库根下的 `game/BepInEx`；没有 `game` 链接的布局在仓库根放 `LocalGame.props` 覆盖 `GameBepInExRoot`（该文件不入库）。

## 使用

插件工程的 csproj Import `..\ModShared\core\build\BepInExMod.props`（路径相对工程所在目录；本仓通常内嵌在插件仓的 `src/ModShared/`）。共享源码由各插件工程自行编入程序集，运行期不共享静态状态。

## 构建前置

调用方需要 BepInEx 6 IL2CPP 与 .NET SDK；先运行一次游戏生成 `BepInEx/interop/`。没有 `game` 链接时，在仓库根放 `LocalGame.props`（该文件含本机路径，不要提交）：

```xml
<Project>
  <PropertyGroup>
    <GameBepInExRoot>/path/to/Kingdom Two Crowns/BepInEx</GameBepInExRoot>
  </PropertyGroup>
</Project>
```

`BepInExPluginsPath` 可选；只在传入时把 DLL 与 pdb 复制到插件目录。

## 构建

本仓不单独产出程序集，随使用方工程编译。`core/` 与 `ktc/` 的分层约束由使用方的静态门禁检查。

许可证见 `LICENSE`（MIT）。
