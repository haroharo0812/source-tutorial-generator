<#
  機能説明書用の撮影スクリプト (アプリのソースは変更しない)。
  powershell -ExecutionPolicy Bypass -File capture.ps1 -Mode main|bulk
  main: メイン画面の全タブ・入れ子タブ・① 読み込み・④ 生成・⑤ 手順・⑥ 書き出し(一時フォルダー)・⑦ 取得(反映はしない)
  bulk: --bulk で一括登録画面を開き、候補を探した状態を撮る
#>
param([string]$Mode = 'main')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -Namespace Cap -Name Native -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool PrintWindow(System.IntPtr h, System.IntPtr hdc, uint f);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr h, out RECT r);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool MoveWindow(System.IntPtr h, int x, int y, int w, int hh, bool r);
public struct RECT { public int Left, Top, Right, Bottom; }
'@
$Out = Split-Path -Parent $MyInvocation.MyCommand.Path
$Root = (Resolve-Path (Join-Path $Out '..\..\..')).Path
$Exe = Join-Path $Root 'src\SourceTutor.App\bin\Debug\net10.0-windows\SourceTutor.App.exe'
$AE = [System.Windows.Automation.AutomationElement]
$TS = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]

function Save([IntPtr]$h, [string]$name) {
    $r = New-Object Cap.Native+RECT
    [Cap.Native]::GetWindowRect($h, [ref]$r) | Out-Null
    $w = $r.Right - $r.Left; $hh = $r.Bottom - $r.Top
    $bmp = New-Object System.Drawing.Bitmap($w, $hh)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc(); [Cap.Native]::PrintWindow($h, $hdc, 2) | Out-Null; $g.ReleaseHdc($hdc); $g.Dispose()
    $bmp.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Write-Host "saved $name"
}
function Find($root, [string]$name, $type = $null) {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name)
    if ($type) { $c = New-Object System.Windows.Automation.AndCondition($c, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $type))) }
    return $root.FindFirst($TS::Descendants, $c)
}
function FindAll($root, $type) {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $type)
    return $root.FindAll($TS::Descendants, $c)
}
function Press($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function SelectItem($el) { $el.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() }
function SetText($el, [string]$v) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function WideEdits() {
    $list = @()
    foreach ($e in (FindAll $script:main $CT::Edit)) {
        if ($e.Current.IsOffscreen) { continue }
        if ($e.Current.BoundingRectangle.Width -lt 400) { continue }
        try { $vp = $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern); if ($vp.Current.IsReadOnly) { continue } } catch { continue }
        $list += $e
    }
    return @($list | Sort-Object { $_.Current.BoundingRectangle.Top })
}
function WaitEnabled($root, [string]$name, [int]$sec) {
    $end = [DateTime]::Now.AddSeconds($sec)
    Start-Sleep -Milliseconds 1500
    while ([DateTime]::Now -lt $end) {
        $b = Find $root $name $CT::Button
        if ($b -and $b.Current.IsEnabled) { return }
        Start-Sleep -Milliseconds 700
    }
    Write-Host "timeout waiting $name"
}
function MainTab([string]$prefix) {
    foreach ($t in (FindAll $script:main $CT::TabItem)) { if ($t.Current.Name.StartsWith($prefix)) { SelectItem $t; Start-Sleep -Milliseconds 1500; return } }
    throw "tab not found $prefix"
}
function InnerTab([string]$prefix) {
    foreach ($t in (FindAll $script:main $CT::TabItem)) { if ($t.Current.Name.StartsWith($prefix) -and -not $t.Current.IsOffscreen) { SelectItem $t; Start-Sleep -Milliseconds 1000; return } }
    Write-Host "inner tab not found $prefix"
}
function Start-App([string]$args0) {
    $sp = @{ FilePath = $Exe; PassThru = $true }
    if ($args0) { $sp.ArgumentList = $args0 }
    $p = Start-Process @sp
    for ($i = 0; $i -lt 240; $i++) { Start-Sleep -Milliseconds 500; $p.Refresh(); if ($p.MainWindowHandle -ne [IntPtr]::Zero) { break } }; Write-Host "hwnd $($p.MainWindowHandle) title $($p.MainWindowTitle)"
    return $p
}

if ($Mode -eq 'bulk') {
    $p = Start-App '--bulk'
    try {
        $h = $p.MainWindowHandle
        [Cap.Native]::MoveWindow($h, 20, 20, 1300, 820, $true) | Out-Null
        Start-Sleep -Seconds 2
        $script:main = $AE::FromHandle($h)
        Save $h '18_bulk_initial'
        $edits = WideEdits
        SetText $edits[0] $Root
        foreach ($s in (FindAll $script:main $CT::Spinner)) { try { $s.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).SetValue(2) } catch {} }
        Press (Find $script:main '候補を探す' $CT::Button)
        WaitEnabled $script:main '候補を探す' 120
        Start-Sleep -Seconds 1
        Save $h '19_bulk_candidates'
    } finally { if (-not $p.HasExited) { $p.Kill() } }
    return
}

$p = Start-App ''
try {
    $h = $p.MainWindowHandle
    [Cap.Native]::MoveWindow($h, 20, 20, 1500, 950, $true) | Out-Null
    Start-Sleep -Seconds 3
    $script:main = $AE::FromHandle($h)

    MainTab '①'
    Save $h '01_register'
    $edits = WideEdits
    SetText $edits[0] (Join-Path $Root 'src')
    Press (Find $script:main '読み込んで解析' $CT::Button)
    WaitEnabled $script:main '読み込んで解析' 120
    Start-Sleep -Seconds 1
    Save $h '02_register_scanned'

    MainTab '②'
    Start-Sleep -Seconds 2
    Save $h '03_browse'
    $tree = FindAll $script:main $CT::TreeItem
    if ($tree.Count -gt 2) { try { SelectItem $tree.Item(2); Start-Sleep -Milliseconds 800; Save $h '04_browse_element' } catch { Write-Host "tree select failed" } }

    MainTab '③'
    Start-Sleep -Seconds 2
    Save $h '05_analysis_overview'
    InnerTab '依存関係'; Save $h '06_analysis_dependency'
    InnerTab 'NuGet'; Save $h '07_analysis_nuget'
    InnerTab '自動生成ファイル'; Save $h '08_analysis_generated'

    MainTab '④'
    Save $h '09_generate'
    Press (Find $script:main '手順書を生成する' $CT::Button)
    WaitEnabled $script:main '手順書を生成する' 180
    Start-Sleep -Seconds 1
    Save $h '10_generate_done'

    MainTab '⑤'
    Start-Sleep -Seconds 2
    foreach ($it in (FindAll $script:main $CT::TreeItem)) { if ($it.Current.Name -match '\.cs' -and $it.Current.Name -notmatch 'csproj') { try { SelectItem $it } catch {}; break } }
    Start-Sleep -Seconds 1
    Save $h '11_reader'

    MainTab '⑥'
    Save $h '12_export'
    $tmp = Join-Path $env:TEMP 'SourceTutorDocShots'
    $edits = WideEdits
    SetText $edits[0] $tmp
    Press (Find $script:main '書き出す' $CT::Button)
    Start-Sleep -Seconds 3
    Save $h '13_export_done'

    MainTab '⑦'
    Start-Sleep -Seconds 2
    Save $h '14_def_sources'
    InnerTab 'キーワード'; Save $h '15_def_keywords'
    InnerTab 'バージョン別'; Save $h '16_def_features'
    InnerTab '更新履歴'; Save $h '17_def_history'
    InnerTab '取得元'
    Press (Find $script:main '公式から取得して差分を確認' $CT::Button)
    WaitEnabled $script:main '公式から取得して差分を確認' 240
    Start-Sleep -Seconds 2
    Save $h '21_def_fetched'
    InnerTab '差分'; Save $h '22_def_diff'
    InnerTab '解析器が知らない語'; Save $h '23_def_unknown'
    InnerTab 'ログ'; Save $h '24_def_log'
}
finally {
    if (-not $p.HasExited) { $p.Kill() }
}
