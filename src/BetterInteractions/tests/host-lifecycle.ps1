#Requires -Version 7.0
<#
BetterInteractions 宿主任期源级门禁：1 Hz 采样、首次 0 守卫、换岛/Playing 复位、
Repaint-only、F5 让位、最终卸载撤销补丁与静态实例。
#>
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$pluginDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$path = Join-Path $pluginDir 'BetterInteractionsHost.cs'
$src = Get-Content -LiteralPath $path -Raw -Encoding UTF8
$violations = New-Object System.Collections.Generic.List[string]

function Need([string]$pattern, [string]$why) {
    if ($src -notmatch $pattern) { $violations.Add($why) }
}

Need 'SampleInterval = 1f' '采样间隔不是 1 Hz'
Need 'Time\.unscaledTime' '采样未用 unscaledTime（暂停/菜单会停摆）'
Need 'Playing \|\| game\.state == Game\.State\.NetworkClientPlaying' '未同时认联机客机态'
Need '_land == 0 && land != 0' '缺首次 0→真岛号守卫'
Need 'land != _land' '缺换岛复位'
Need 'playing && !_wasPlaying' '缺 Playing 上升沿复位'
Need '_generation\+\+' '复位未推进代次'
Need 'HoldBuy\.ResetAll\(\)' '复位未清长按簿记'
Need '_nearby\.Reset\(\)' '复位未清标签缓存'
Need '_generation\)' '绘制未传代次'
Need 'ConfigMenuProbe\.MenuOpen\(\)' '缺 F5 让位'
Need 'EventType\.Repaint' '正常路径未限定 Repaint'
Need 'UnpatchSelf\(\)' '最终卸载未撤销补丁'
Need 'HoldBuy\.Instance = null' '最终卸载未清长按静态实例'
Need 'Plugin\.Instance = null' '最终卸载未清插件静态实例'

# 红能力：删掉任一条关键接线后必须判红
$mutants = @(
    @{ Name = '删换岛'; Text = $src.Replace('else if (land != _land)', 'else if (false)') },
    @{ Name = '删静态归零'; Text = $src.Replace('Plugin.Instance = null;', '') },
    @{ Name = '删 Repaint 限定'; Text = $src.Replace('Event.current.type != EventType.Repaint', 'false') }
)
foreach ($m in $mutants) {
    $still = $m.Text -match 'else if \(land != _land\)' -and
        $m.Text -match 'Plugin\.Instance = null' -and
        $m.Text -match 'Event\.current\.type != EventType\.Repaint'
    if ($still) { $violations.Add("红能力失效：$($m.Name) 未改变断言输入") }
}

if ($violations.Count -gt 0) {
    foreach ($v in $violations) { "FAIL: $v" }
    exit 1
}
"PASS：1 Hz / 联机态 / 首次 0 / 换岛与 Playing 复位 / Repaint-only / F5 让位 / 卸载清静态实例"
exit 0
