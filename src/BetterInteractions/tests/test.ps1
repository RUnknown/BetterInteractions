#Requires -Version 7.0
<#
BetterInteractions 测试编排：零配置/零数据/输入同源/唯一补丁/目标安全/布局与状态机。
退出码：0 = 全绿；1 = 有失败；2 = 环境失败。
#>
param(
    [string]$AssemblyPath,
    [switch]$StaticOnly
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
$expectedSteps = 23
if ($StaticOnly) { $expectedSteps = 22 }

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '../../..')
$pluginDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $AssemblyPath) { $AssemblyPath = Join-Path $pluginDir 'bin/Debug/net6.0/BetterInteractions.dll' }
if (-not $StaticOnly -and !(Test-Path -LiteralPath $AssemblyPath)) {
    [Console]::Error.WriteLine("环境失败：找不到 $AssemblyPath"); exit 2
}

$passed = New-Object System.Collections.Generic.List[string]
$failed = New-Object System.Collections.Generic.List[string]
$skipped = 0
function Step-Pass([string]$name, [string]$detail) { $passed.Add($name); "PASS  $name — $detail" }
function Step-Fail([string]$name, [string]$detail) { $failed.Add($name); "FAIL  $name — $detail" }
function Read-Source([string]$rel) { Get-Content -LiteralPath (Join-Path $pluginDir $rel) -Raw -Encoding UTF8 }

$sourceFiles = @(Get-ChildItem -LiteralPath $pluginDir -Recurse -Filter *.cs |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|tests)\\' })
$projText = Get-Content -LiteralPath (Join-Path $pluginDir 'BetterInteractions.csproj') -Raw -Encoding UTF8
$compileInputs = @($sourceFiles.FullName)
foreach ($m in [regex]::Matches($projText, 'Compile Include="([^"]+)"')) {
    $p = [IO.Path]::GetFullPath((Join-Path $pluginDir $m.Groups[1].Value.Replace('\', '/')))
    if ($compileInputs -notcontains $p) { $compileInputs += $p }
}
$compileText = (@($compileInputs | ForEach-Object { Get-Content -LiteralPath $_ -Raw -Encoding UTF8 }) -join "`n")

# 1 T1：字段写空集 + 恰好一条补丁 + 目标签名
if (-not $StaticOnly) {
    $audit = Get-ChildItem -Path (Join-Path $repoRoot 'mods/*/tests/audit.ps1') -File `
        -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $audit) {
        $skipped++
        "SKIP  T1 — 当前布局没有可用的 IL 审计脚本"
    }
    else {
        & pwsh -NoProfile -File $audit.FullName -AssemblyPath $AssemblyPath *>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { Step-Pass 'T1' '字段写空集、补丁 1/1、目标 Player.UpdatePayState(bool,bool,bool)' }
        else { Step-Fail 'T1' "IL 审计 exit $LASTEXITCODE" }
    }
}

# 2 身份：版本以 csproj 的 <Version> 为真值，源码常量必须与之相同
$plug = Read-Source 'Plugin.cs'
$projVersion = if ($projText -match '<Version>([^<]+)</Version>') { $Matches[1] } else { '' }
$versionPattern = if ($projVersion) { 'const string PluginVersion = "' + [regex]::Escape($projVersion) + '"' } else { $null }
$versionOk = $null -ne $versionPattern -and $plug -match $versionPattern
$versionRed = $null -ne $versionPattern -and
    ($plug -replace $versionPattern, 'const string PluginVersion = "0.0.0"') -notmatch $versionPattern
$identityOk = $versionOk -and $versionRed -and
    $plug -match 'const string PluginGuid = "com\.runknown\.BetterInteractions"' -and
    $plug -match 'const string ModId = "BetterInteractions"' -and
    $plug -match 'namespace KingdomMod\.BetterInteractions;' -and
    $plug -match '\[BepInPlugin\(Plugin\.PluginGuid, Plugin\.PluginName, Plugin\.PluginVersion\)\]'
if ($identityOk) { Step-Pass 'identity' 'GUID / ModId / 版本（csproj ↔ 源码）/ 命名空间 / 特性常量均自洽' }
else { Step-Fail 'identity' "身份常量或 BepInPlugin 接线漂移（csproj Version=$projVersion，versionOk=$versionOk，red=$versionRed）" }

# 3 零配置：按真实编译输入查 ConfigFile.Bind / ConfigEntry，上限 0
$configHits = @([regex]::Matches($compileText, '\bConfigFile\.Bind\b|\bConfigEntry\b'))
if ($configHits.Count -eq 0) { Step-Pass 'zero-config' '编译输入中 ConfigFile.Bind / ConfigEntry 命中 0' }
else { Step-Fail 'zero-config' "命中 $($configHits.Count) 处" }

# 4 零数据
$dataPattern = '\bFile\.(WriteAllText|WriteAllLines|AppendAllText|Create)\b|\bStreamWriter\b|\bUnityWebRequest\b|\bWebClient\b|\bHttpClient\b'
$dataHits = @([regex]::Matches($compileText, $dataPattern))
if ($dataHits.Count -eq 0) { Step-Pass 'zero-data' '编译输入中无自有文件/网络写入构造' }
else { Step-Fail 'zero-data' "命中 $($dataHits.Count) 处" }

# 5 输入：不自行读设备
$inputPattern = '\bUnityEngine\.Input\b|\bKeyCode\b|\bGetKey\(|\bGetButton\(|\bGetAxis\('
$inputHits = @([regex]::Matches($compileText, $inputPattern))
if ($inputHits.Count -eq 0) { Step-Pass 'input' '无 UnityEngine.Input / KeyCode / GetKey / GetButton' }
else { Step-Fail 'input' "命中 $($inputHits.Count) 处" }

# 5b 随机源：撒币节奏走插件内 LCG，不消费游戏全局随机序列
$hold = Read-Source 'HoldBuy.cs'
$randomHits = @([regex]::Matches($compileText, '\bUnityEngine\.Random\b'))
$randomOk = $randomHits.Count -eq 0 -and $hold -match '_rng \* 1664525u'
if ($randomOk) { Step-Pass 'random-source' '无 UnityEngine.Random；撒币间隔由插件内 LCG 生成' }
else { Step-Fail 'random-source' "UnityEngine.Random 命中 $($randomHits.Count) 处；插件内 LCG 接线=$($hold -match '_rng \* 1664525u')" }

# 6 补丁参数：只改第二参数，第三参数不进 Prefix
$patchOk = $hold -match '\[HarmonyPatch\(typeof\(Player\), "UpdatePayState", new\[\] \{ typeof\(bool\), typeof\(bool\), typeof\(bool\) \}\)\]' -and
    $hold -match 'private static void Prefix\(Player __instance, bool payKey, ref bool payKeyDown\)' -and
    $hold -notmatch 'usingTouch'
if ($patchOk) { Step-Pass 'patch-params' 'PatchAll 目标锁定；Prefix 仅接收 payKey 与 ref payKeyDown' }
else { Step-Fail 'patch-params' '补丁目标或参数形态漂移' }

# 7 R1 目标安全：只认原生 selectedPayable + 本地货币指示器 + CanPay，不另算距离
$r1Ok = $hold -match 'var target = player\.selectedPayable;' -and
    $hold -match 'InteractionTarget\.HasVisibleIcons\(player, target\)' -and
    $hold -match 'target\.CanPay\(player\)' -and
    $hold -match 'InstanceIdOf\(target\) == state\.TargetId' -and
    $hold -notmatch 'PlayerPayPoint|playerPayDistance|CanSelect|ActionState\.Run' -and
    $hold -notmatch 'GetClosestPayable|PayableRange'
if ($r1Ok) { Step-Pass 'R1' '续买目标 = selectedPayable + 原生指示器 + CanPay；无距离/邻近查询副本' }
else { Step-Fail 'R1' '续买目标判据仍混入距离/动作态副本，或仍用固定半径查目标' }

# 7b 目标来源与标签同源
$interaction = Read-Source 'Data/InteractionTarget.cs'
$anchor = Read-Source 'Data/NearbyAnchor.cs'
$resolveOk = $anchor -match 'var payable = player\.selectedPayable;' -and
    $interaction -match '_coinIndicatorsP1' -and $interaction -match '_coinIndicatorsP2' -and
    $anchor -match 'InteractionTarget\.HasVisibleIcons\(player, payable\)' -and
    $anchor -match 'if \(id\.Name == null\)' -and
    $anchor -match 'MapNames\.DisplayName\(payable\.GetIl2CppType\(\)\.Name, raw\)' -and
    $anchor -notmatch 'var raw = NameCleaner\.Clean\(payable\.name\);\s*\r?\n\s*id\.Target'
if ($resolveOk) { Step-Pass 'resolve' '标签与续买同源 selectedPayable；名字链按目标缓存，不在续分片帧重算' }
else { Step-Fail 'resolve' '标签/续买判据未同源，或名字链缓存守卫被移走' }

# 8 RepeatBuyRules 行为
try {
    $rules = Read-Source 'Data/RepeatBuyRules.cs'
    $rules = $rules -replace 'namespace KingdomMod\.BetterInteractions\.Data;', 'namespace RepeatProbe {'
    $rules = $rules.Replace('internal ', 'public ') + "`n}"
    Add-Type -TypeDefinition $rules -Language CSharp
    function New-Input { param([hashtable]$Set)
        $i = New-Object RepeatProbe.RepeatBuyInput
        foreach ($k in $Set.Keys) { $i.$k = $Set[$k] }
        return $i
    }
    $base = @{ PayKey=$true; PayState=0; Armed=$true; Pending=$true; HasTarget=$true;
        TargetVisible=$true; SameTarget=$true; CanPay=$true; HasCurrency=$true;
        CurrencyDroppingEnabled=$true; HasDroppableCurrency=$true }
    $cases = @(
        @{ Set=@{PayKey=$false}; Want='NotHolding' },
        @{ Set=@{PayKeyDown=$true}; Want='AlreadyPressed' },
        @{ Set=@{PayState=2}; Want='NotIdle' },
        @{ Set=@{Armed=$false}; Want='NotArmed' },
        @{ Set=@{Pending=$false}; Want='NotPending' },
        @{ Set=@{HasTarget=$false}; Want='NoTarget' },
        @{ Set=@{TargetVisible=$false}; Want='TargetHidden' },
        @{ Set=@{SameTarget=$false}; Want='TargetChanged' },
        @{ Set=@{CanPay=$false}; Want='CannotPay' },
        @{ Set=@{HasCurrency=$false}; Want='NoCurrency' },
        @{ Set=@{}; Want='Proceed' }
    )
    $bad = @()
    foreach ($c in $cases) {
        $set = @{}; foreach ($k in $base.Keys) { $set[$k] = $base[$k] }
        foreach ($k in $c.Set.Keys) { $set[$k] = $c.Set[$k] }
        $got = [RepeatProbe.RepeatBuyRules]::Decide((New-Input $set)).ToString()
        if ($got -ne $c.Want) { $bad += "$got≠$($c.Want)" }
    }
    $keep = [RepeatProbe.RepeatBuyRules]::ConsumesPending([RepeatProbe.RepeatBuyVerdict]::CannotPay) -eq $false -and
        [RepeatProbe.RepeatBuyRules]::ConsumesPending([RepeatProbe.RepeatBuyVerdict]::NoCurrency) -eq $false -and
        [RepeatProbe.RepeatBuyRules]::ConsumesPending([RepeatProbe.RepeatBuyVerdict]::NoTarget) -eq $false -and
        [RepeatProbe.RepeatBuyRules]::ConsumesPending([RepeatProbe.RepeatBuyVerdict]::TargetHidden) -eq $false -and
        [RepeatProbe.RepeatBuyRules]::ConsumesPending([RepeatProbe.RepeatBuyVerdict]::TargetChanged) -eq $true -and
        [RepeatProbe.RepeatBuyRules]::ConsumesPending([RepeatProbe.RepeatBuyVerdict]::Proceed) -eq $true
    if ($bad.Count -eq 0 -and $keep) { Step-Pass 'rules' '10 条守卫 + 按住不设时限 + Pending 保留/消费语义全部通过' }
    else { Step-Fail 'rules' "判定偏差 $($bad -join ',')；Pending=$keep" }
    $dropCases = @(
        @{ Set=@{Pending=$false; HasTarget=$false}; Want=$true },
        @{ Set=@{Pending=$true; HasTarget=$false}; Want=$true },
        @{ Set=@{PayKey=$false; HasTarget=$false}; Want=$false },
        @{ Set=@{PayKeyDown=$true; HasTarget=$false}; Want=$false },
        @{ Set=@{PayState=7; HasTarget=$false}; Want=$false },
        @{ Set=@{HasTarget=$true; TargetVisible=$true}; Want=$false },
        @{ Set=@{HasTarget=$true; TargetVisible=$false}; Want=$true },
        @{ Set=@{Armed=$false; HasTarget=$false}; Want=$false },
        @{ Set=@{CurrencyDroppingEnabled=$false; HasTarget=$false}; Want=$false },
        @{ Set=@{HasDroppableCurrency=$false; HasTarget=$false}; Want=$false },
        @{ Set=@{RepeatBuySession=$true; HasTarget=$false}; Want=$false },
        @{ Set=@{NativeWouldBuy=$true; HasTarget=$false}; Want=$false }
    )
    $dropBad = @()
    foreach ($c in $dropCases) {
        $set = @{ PayKey=$true; PayKeyDown=$false; PayState=0; Armed=$true; Pending=$false;
            HasTarget=$false; TargetVisible=$false; CurrencyDroppingEnabled=$true; HasDroppableCurrency=$true;
            RepeatBuySession=$false }
        foreach ($k in $c.Set.Keys) { $set[$k] = $c.Set[$k] }
        $got = [RepeatProbe.RepeatBuyRules]::DecideCoinThrow((New-Input $set))
        if ($got -ne $c.Want) { $dropBad += "got=$got want=$($c.Want)" }
    }
    if ($bad.Count -eq 0 -and $keep -and $dropBad.Count -eq 0) {
        Step-Pass 'coin-throw' '无交互面持续撒币；有交互面（含买不起）让路；有目标无指示器仍算空地'
    }
    else { Step-Fail 'coin-throw' "判定偏差：$($dropBad -join ',')" }
}
catch { Step-Fail 'rules' "编译/执行失败：$_" }

# 9 NearbyLabelLayout 行为
try {
    $layout = Read-Source 'Hud/NearbyLabelLayout.cs'
    $layout = $layout -replace 'using UnityEngine;', ''
    $layout = $layout -replace 'namespace KingdomMod\.BetterInteractions\.Hud;', 'namespace LayoutProbe {'
    $layout = $layout.Replace('internal ', 'public ')
    $stubs = @'
namespace LayoutProbe {
    public struct Vector2 { public float x; public float y; public Vector2(float a, float b) { x=a; y=b; } }
    public struct Rect { public float x; public float y; public float width; public float height;
        public Rect(float a, float b, float c, float d) { x=a; y=b; width=c; height=d; } }
}
'@
    Add-Type -TypeDefinition ($layout + "`n}" + $stubs) -Language CSharp
    $r = [LayoutProbe.NearbyLabelLayout+Rects]::new()
    $okNormal = [LayoutProbe.NearbyLabelLayout]::TryPlace(
        [LayoutProbe.Vector2]::new(500.0, 300.0), 280.0, [LayoutProbe.Vector2]::new(100.0, 20.0),
        [LayoutProbe.Vector2]::new(60.0, 20.0), [LayoutProbe.Rect]::new(0.0, 0.0, 1000.0, 800.0),
        0.0, 800.0, [ref]$r)
    $badNarrow = [LayoutProbe.NearbyLabelLayout]::TryPlace(
        [LayoutProbe.Vector2]::new(60.0, 300.0), 280.0, [LayoutProbe.Vector2]::new(100.0, 20.0),
        [LayoutProbe.Vector2]::new(60.0, 20.0), [LayoutProbe.Rect]::new(0.0, 0.0, 120.0, 800.0),
        0.0, 800.0, [ref]$r)
    $badLeft = [LayoutProbe.NearbyLabelLayout]::TryPlace(
        [LayoutProbe.Vector2]::new(10.0, 300.0), 280.0, [LayoutProbe.Vector2]::new(100.0, 20.0),
        [LayoutProbe.Vector2]::new(60.0, 20.0), [LayoutProbe.Rect]::new(0.0, 0.0, 1000.0, 800.0),
        0.0, 800.0, [ref]$r)
    $below = [LayoutProbe.NearbyLabelLayout]::TryPlace(
        [LayoutProbe.Vector2]::new(500.0, 10.0), 0.0, [LayoutProbe.Vector2]::new(100.0, 20.0),
        [LayoutProbe.Vector2]::new(60.0, 20.0), [LayoutProbe.Rect]::new(0.0, 0.0, 1000.0, 100.0),
        0.0, 100.0, [ref]$r)
    $badBelow = [LayoutProbe.NearbyLabelLayout]::TryPlace(
        [LayoutProbe.Vector2]::new(500.0, 10.0), 0.0, [LayoutProbe.Vector2]::new(100.0, 20.0),
        [LayoutProbe.Vector2]::new(60.0, 20.0), [LayoutProbe.Rect]::new(0.0, 0.0, 1000.0, 35.0),
        0.0, 35.0, [ref]$r)
    if ($okNormal -and -not $badNarrow -and -not $badLeft -and $below -and -not $badBelow) {
        Step-Pass 'layout' '正常/下方翻落可画；窄视口、左缘、矮视口返回不画'
    } else { Step-Fail 'layout' "normal=$okNormal narrow=$badNarrow left=$badLeft below=$below short=$badBelow" }
}
catch { Step-Fail 'layout' "编译/执行失败：$_" }

# 10 TextDraw 顺序与阴影
$label = Read-Source 'Hud/NearbyLabel.cs'
$iSn = $label.IndexOf('TextDraw.DrawShadow(rects.Name')
$iSp = $label.IndexOf('TextDraw.DrawShadow(rects.Price')
$iMn = $label.IndexOf('TextDraw.DrawText(rects.Name')
$iMp = $label.IndexOf('TextDraw.DrawText(rects.Price')
$drawOk = $iSn -ge 0 -and $iSn -lt $iSp -and $iSp -lt $iMn -and $iMn -lt $iMp -and
    $label -match 'TextDraw\.ShadowAlpha \* _alpha\[slot\]' -and $label -notmatch '\bGUI\.color\b'
if ($drawOk) { Step-Pass 'TextDraw' '影→影→文→文，阴影透明度经原语传入，无裸 GUI.color' }
else { Step-Fail 'TextDraw' "绘制序/阴影/裸色断言失败：$iSn,$iSp,$iMn,$iMp" }

# 11 宿主生命周期
$hostSrc = Read-Source 'BetterInteractionsHost.cs'
$hostOk = $hostSrc -match 'SampleInterval = 1f' -and $hostSrc -match 'game\.currentLand \+ 1' -and
    $hostSrc -match '_land == 0' -and $hostSrc -match 'EventType\.Repaint' -and
    $hostSrc -match 'ConfigMenuProbe\.MenuOpen\(\)' -and $hostSrc -match 'UnpatchSelf' -and
    $hostSrc -match 'HoldBuy\.Instance = null' -and $hostSrc -match 'Plugin\.Instance = null' -and
    $hostSrc -match 'DontDestroyOnLoad'
if ($hostOk) { Step-Pass 'host' '1 Hz / 岛号 / 首次 0 / Repaint / F5 / 卸载均在位' }
else { Step-Fail 'host' '宿主生命周期断言缺项' }

# 11b 联机权威：补丁只作用于有本地控制权的席位，会话起点可自证两席位身份
$coopHits = @([regex]::Matches($hold, '!player\.hasLocalAuthority')).Count
$logOk = $hostSrc -match 'p1=' -and $hostSrc -match 'p2=' -and
    $hostSrc -match 'hasLocalAuthority' -and $hostSrc -match 'pid='
$coopOk = $coopHits -ge 2 -and $logOk
if ($coopOk) { Step-Pass 'coop-authority' "Prefix/Postfix 各一处本地权威守卫；会话行输出 p1/p2 的 present/local 与 pid" }
else { Step-Fail 'coop-authority' "守卫命中 $coopHits 次；会话身份行缺项=$(-not $logOk)" }

# 11 名称表与 Free 删除
$names = Get-Content -LiteralPath (Join-Path $pluginDir '../ModShared/ktc/MapNameTexts.cs') -Raw -Encoding UTF8
$en = [regex]::Matches($names, '\{ "name\.', 'IgnoreCase').Count
$interaction = Read-Source 'Data/InteractionText.cs'
if ($en -eq 478 -and $names -notmatch 'card\.nearby\.free' -and $interaction -notmatch 'free' -and
    $plug -match 'MapNames\.Configure' -and $plug -match 'InteractionLocale\.Sync\(' -and
    $plug -notmatch 'Application\.systemLanguage') {
    Step-Pass 'names' '中英各 239 键；名称/币种随游戏语言；Free 文案与键均已删除'
} else { Step-Fail 'names' "name 条目 $en（期望 478），语言接线或 Free 残留检查失败" }

# 13 币种文案：中英各 8 键，零价留空
$currencyOk = $interaction -match 'case "Coins": return "金币"' -and
    $interaction -match 'case "Merchandise": return "货物"' -and
    $interaction -match 'case "Egg": return "蛋"' -and
    $interaction -match 'price > 0 \? price \+ " " \+ Currency\(currency\) : string\.Empty'
if ($currencyOk) { Step-Pass 'texts' '币种中英各 8 键；零价返回空串' }
else { Step-Fail 'texts' '币种覆盖或零价语义缺项' }

# 12 Reset 完整清缓存
$label = Read-Source 'Hud/NearbyLabel.cs'
$anchor = Read-Source 'Data/NearbyAnchor.cs'
$resetOk = $label -match '_generation !== _generation|generation != _generation' -and
    $label -match 'Array\.Clear\(_nameContent' -and
    $anchor -match '_cachedTime = float\.NegativeInfinity' -and
    $anchor -match 'CachedHasResult\[i\] = false' -and
    $anchor -match 'buffer\.Length < Slots'
if ($resetOk) { Step-Pass 'reset' '代次自检 + 帧缓存清零 + 缓冲区长度守卫' }
else { Step-Fail 'reset' 'Reset 未清完整帧缓存，或缺缓冲区长度守卫' }

# 绘制故障冷却重试：瞬时异常不永久停绘，冷却态随代次归零，日志按累计节流
try {
    $faultOk = $label -match 'private const float RetrySeconds' -and
        $label -match 'if \(_stopped\)' -and
        $label -match 'Time\.realtimeSinceStartup < _retryAt\) return;' -and
        $label -match '_stopped = false;' -and
        $label -match '_retryAt = Time\.realtimeSinceStartup \+ RetrySeconds;' -and
        $label -match '_faults\+\+' -and
        $label -match '_faults == 1 \|\| _faults % 30 == 0' -and
        $label -match '_retryAt = 0f;' -and $label -match '_faults = 0;' -and
        $label -notmatch '附近标签停止绘制'
    $mutant = $label.Replace('Time.realtimeSinceStartup < _retryAt) return;', 'false) return;')
    $red = $mutant -notmatch 'Time\.realtimeSinceStartup < _retryAt\) return;'
    if ($faultOk -and $red) { Step-Pass 'fault-retry' '异常 1s 冷却重试、日志节流、代次归零；红能力摘冷却即判红' }
    else { Step-Fail 'fault-retry' "冷却/节流/复位断言缺项（faultOk=$faultOk red=$red）" }
}
catch { Step-Fail 'fault-retry' "检查失败：$_" }

# 限速红灯用例
try {
    $paceBad = @()
    $paceCases = @(
        @{ Set=@{Now=1.0; HeldUntil=1.22}; Want=$false },
        @{ Set=@{Now=1.23; HeldUntil=1.22; NextAt=0.0}; Want=$true },
        @{ Set=@{Now=1.23; HeldUntil=1.22; NextAt=1.35}; Want=$false },
        @{ Set=@{Now=1.36; HeldUntil=1.22; NextAt=1.35}; Want=$true }
    )
    foreach ($c in $paceCases) {
        $set = @{ PayKey=$true; PayKeyDown=$false; PayState=0; Armed=$true; Pending=$false;
            HasTarget=$false; CurrencyDroppingEnabled=$true; HasDroppableCurrency=$true }
        $got = [RepeatProbe.RepeatBuyRules]::CoinThrowCandidate((New-Input $set),
            [float]$c.Set.Now, [float]$c.Set.HeldUntil, [float]$c.Set.NextAt)
        if ($got -ne $c.Want) { $paceBad += "got=$got want=$($c.Want) now=$($c.Set.Now)" }
    }
    if ($paceBad.Count -eq 0) { Step-Pass 'coin-pace' '限速红灯用例通过' }
    else { Step-Fail 'coin-pace' "限速判定偏差：$($paceBad -join ',')" }
}
catch { Step-Fail 'coin-pace' "编译/执行失败：$_" }

# 撒币购买让路：原生会开交易时不得伪造按下沿
try {
    $buyBad = @()
    foreach ($wouldBuy in @($false, $true)) {
        $set = @{ PayKey=$true; PayKeyDown=$false; PayState=0; Armed=$true; Pending=$false;
            HasTarget=$false; CurrencyDroppingEnabled=$true; HasDroppableCurrency=$true;
            NativeWouldBuy=$wouldBuy }
        $decision = [RepeatProbe.RepeatBuyRules]::ResolveCoinThrow((New-Input $set), 1.23, 0.20)
        if ($decision.ShouldFire -eq $wouldBuy) { $buyBad += "wouldBuy=$wouldBuy got=$($decision.ShouldFire)" }
        if ([math]::Abs($decision.NextAt - 1.43) -gt 0.0001) { $buyBad += "nextAt=$($decision.NextAt)" }
    }
    $iSession = $hold.IndexOf('if (WouldStartTransaction(player)) state.RepeatBuySession')
    $iPace = $hold.IndexOf('CoinThrowCandidate(input')
    $iGuard = $hold.IndexOf('input.NativeWouldBuy = WouldStartTransaction(player)')
    $iPress = if ($iGuard -ge 0) { $hold.IndexOf('payKeyDown = true;', $iGuard) } else { -1 }
    $iShould = $hold.IndexOf('ResolveCoinThrow(input')
    $iNext = if ($iGuard -ge 0) { $hold.IndexOf('state.CoinNextAt = decision.NextAt;', $iGuard) } else { -1 }
    $iPayState = $hold.IndexOf('if (input.PayState != RepeatBuyRules.PayStateNone')
    $iCurrency = $hold.IndexOf('input.CurrencyDroppingEnabled =')
    $iTarget = if ($iPayState -ge 0) { $hold.IndexOf('if (!target)', $iPayState) } else { -1 }
    $iHasTarget = $hold.IndexOf('input.HasTarget = true;')
    $iVisible = $hold.IndexOf('input.TargetVisible = InteractionTarget.HasVisibleIcons(player, target);')
    $iPendingReturn = $hold.IndexOf('if (!input.Pending) return input;')
    $iAfter = $hold.IndexOf('internal void AfterCall')
    $iLock = $hold.IndexOf('ShouldLockBuySession(state.Armed, current)')
    $lockOk = $iAfter -ge 0 -and $iLock -gt $iAfter
    $sessionOk = $iSession -ge 0 -and $iSession -lt $iPace -and
        $hold -notmatch 'if \(player\.selectedPayable\) state\.RepeatBuySession' -and $lockOk
    $propOk = $iCurrency -gt $iPayState -and $iCurrency -lt $iTarget
    # 交互面事实必须先于 Pending 早退：否则"有目标但还没成交"会被撒币判定当成空地
    $orderOk = $iHasTarget -gt $iTarget -and $iHasTarget -lt $iPendingReturn -and
        $iVisible -gt $iHasTarget -and $iVisible -lt $iPendingReturn
    $sourceOk = $sessionOk -and $propOk -and $orderOk -and $iGuard -gt $iPace -and $iPress -gt $iGuard -and
        $iShould -gt $iGuard -and $iShould -lt $iNext -and
        $hold -notmatch 'GetClosestPayable\(' -and $hold -notmatch 'PayableRange' -and
        $hold -match 'target\.CanPay\(player\)' -and $hold -match 'HasCurrency\(target\.Currency\)'
    if ($buyBad.Count -eq 0 -and $sourceOk) {
        Step-Pass 'coin-buy-guard' '交互面先于 Pending 采集；成交即锁会话；让路同源；判定与冷却同源'
    }
    else { Step-Fail 'coin-buy-guard' "判定偏差：$($buyBad -join ',')；source=$sourceOk order=$orderOk lock=$lockOk" }
}
catch { Step-Fail 'coin-buy-guard' "编译/执行失败：$_" }



# 14 语言跟随：游戏语言码判中英，切换事件刷缓存
try {
    $locale = Read-Source 'Data/InteractionLocale.cs'
    $probe = $locale -replace 'namespace KingdomMod\.BetterInteractions\.Data;', 'namespace LocaleProbe {'
    $probe = $probe.Replace('internal ', 'public ') + "`n}"
    Add-Type -TypeDefinition $probe -Language CSharp
    $zhCodes = @('zh-hans', 'zh-hant', 'zh-Hans', 'zh_CN', 'Chinese Simplified')
    $enCodes = @('en', 'de', 'ja', 'fr', '', $null)
    $zhBad = @($zhCodes | Where-Object { -not [LocaleProbe.InteractionLocale]::IsChineseCode($_) })
    $enBad = @($enCodes | Where-Object { [LocaleProbe.InteractionLocale]::IsChineseCode($_) })
    $syncOk = [LocaleProbe.InteractionLocale]::Sync('zh-hans') -and
        -not [LocaleProbe.InteractionLocale]::English -and
        -not [LocaleProbe.InteractionLocale]::Sync('zh-hans') -and
        [LocaleProbe.InteractionLocale]::Sync('de') -and
        [LocaleProbe.InteractionLocale]::English
    $gameReadOk = $plug -match 'Language\.current\.languageCode' -and $plug -notmatch 'Application\.systemLanguage'
    $match = [regex]::Match($hostSrc, '(?s)private void SyncLanguage\(\)\s*\{(?<body>.*?)\r?\n    \}')
    $body = if ($match.Success) { $match.Groups['body'].Value } else { '' }
    $branch = '(?s)if\s*\(!InteractionLocale\.Sync\(Plugin\.ReadGameLanguage\(\)\)\)\s*return;\s*_nearby\.Reset\(\);'
    $branchOk = $body -match $branch
    $pollOk = $hostSrc -match 'LanguagePollInterval = 0\.25f' -and
        $hostSrc -match 'now >= _nextLanguagePoll' -and $hostSrc -match '_nextLanguagePoll = now \+ LanguagePollInterval'
    # 红能力：删掉缓存刷新、或把它挪出切换分支，都必须判红
    $ifLine = 'if (!InteractionLocale.Sync(Plugin.ReadGameLanguage())) return;'
    $resetLine = '_nearby.Reset();'
    $delete = $body.Replace($resetLine, '')
    $moved = $body.Replace("$ifLine`n        $resetLine", "$resetLine`n        $ifLine")
    $red = $delete -notmatch '_nearby\.Reset\(\)' -and $moved -notmatch $branch
    $ok = $zhBad.Count -eq 0 -and $enBad.Count -eq 0 -and $syncOk -and $gameReadOk -and
        $branchOk -and $pollOk -and $red
    if ($ok) {
        Step-Pass 'i18n-runtime' '游戏语言码判中英；两种中文共用中文表，其余英文；轮询切换刷缓存'
    } else {
        Step-Fail 'i18n-runtime' "zhBad=$($zhBad -join ',') enBad=$($enBad -join ',') sync=$syncOk read=$gameReadOk branch=$branchOk poll=$pollOk red=$red"
    }
}
catch { Step-Fail 'i18n-runtime' "检查失败：$_" }

# 21 属性：穷举判定链、Pending 守恒、目标锁存、撒币互斥与限速、布局/包围盒、语言判定
try {
    . (Join-Path $PSScriptRoot 'property.ps1')
    $prop = Invoke-PropertyChecks
    if ($prop.Ok) {
        Step-Pass 'property' "穷举 $($prop.Checks) 次判定：判定链/守恒/锁存/撒币/限速/布局/包围盒/语言全部成立；变异反能力已判红；$($prop.Notes.Count) 条反例见证按预期复现"
    }
    else { Step-Fail 'property' (($prop.Failures | Select-Object -First 5) -join '；') }
}
catch { Step-Fail 'property' "执行失败：$_" }

if ($failed.Count -gt 0) {
    "失败 $($failed.Count)/$expectedSteps：$($failed -join '、')"
    exit 1
}
"编排完成（$expectedSteps 项）；通过 $($passed.Count) 项、跳过 $skipped 项：$($passed -join ', ')"
exit 0
