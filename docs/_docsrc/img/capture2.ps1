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

Add-Type -Namespace Cap2 -Name N -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetWindowPos(System.IntPtr h, System.IntPtr after, int x, int y, int cx, int cy, uint f);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr h);
'@
function ScreenShot([string]$name, [int]$x, [int]$y, [int]$w, [int]$hh) {
    $bmp = New-Object System.Drawing.Bitmap($w, $hh)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($x, $y, 0, 0, (New-Object System.Drawing.Size($w, $hh)))
    $g.Dispose(); $bmp.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Write-Host "saved $name"
}
$p = Start-App ''
try {
    $h = $p.MainWindowHandle
    [Cap.Native]::MoveWindow($h, 20, 20, 1500, 950, $true) | Out-Null
    [Cap2.N]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 3) | Out-Null
    [Cap2.N]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 3
    $script:main = $AE::FromHandle($h)
    MainTab '②'
    Start-Sleep -Seconds 2
    foreach ($e in (FindAll $script:main $CT::Edit)) {
        $b = $e.Current.BoundingRectangle
        if (-not $e.Current.IsOffscreen -and $b.Width -gt 150 -and $b.Width -lt 300 -and $b.Top -lt 200) { SetText $e 'Fakes'; Write-Host 'keyword set'; break }
    }
    Start-Sleep -Seconds 2
    $tree = FindAll $script:main $CT::TreeItem
    Write-Host "tree $($tree.Count)"
    if ($tree.Count -ge 3) { try { SelectItem $tree.Item(2) } catch {} }
    Start-Sleep -Seconds 1
    Save $h '04_browse_element'
    foreach ($m in @()) {
        $mi = Find $script:main $m $CT::MenuItem
        if (-not $mi) { Write-Host "menu not found $m"; continue }
        $mi.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
        Start-Sleep -Milliseconds 1200
        ScreenShot ("25_menu_" + $m.Substring(0, $m.IndexOf('('))) 20 20 760 300
        $mi.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
        Start-Sleep -Milliseconds 600
    }
}
finally { if (-not $p.HasExited) { $p.Kill() } }
