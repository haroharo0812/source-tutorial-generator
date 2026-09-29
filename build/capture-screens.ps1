<#
.SYNOPSIS
    アプリを起動し、6 つのタブを順に切り替えて画面を PNG で保存します（動作確認用）。

.DESCRIPTION
    UI オートメーションでタブを選択し、PrintWindow でウィンドウだけを取り込みます。
    CopyFromScreen だと手前に別のウィンドウが写り込むため、PrintWindow を使っています。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File build\capture-screens.ps1
#>
[CmdletBinding()]
param(
    [string]$OutputDirectory = '',
    [int]$WaitMilliseconds = 1200
)

$ErrorActionPreference = 'Stop'

# param の既定値では $PSScriptRoot が入らない環境があるため、本文で決める
$repositoryRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$repositoryRoot = Split-Path -Parent $repositoryRoot
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repositoryRoot 'build\screenshots'
}
$exe = Join-Path $repositoryRoot 'src\SourceTutor.App\bin\Debug\net10.0-windows\SourceTutor.App.exe'

# 古い実行ファイルを撮ってしまわないよう、毎回ビルドしてから起動する
& dotnet build (Join-Path $repositoryRoot 'src\SourceTutor.App\SourceTutor.App.csproj') --nologo -v q | Out-Null

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

Add-Type -Namespace Win -Name Native -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PrintWindow(System.IntPtr hwnd, System.IntPtr hdcBlt, uint nFlags);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool GetWindowRect(System.IntPtr hWnd, out RECT lpRect);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool SetForegroundWindow(System.IntPtr hWnd);
public struct RECT { public int Left, Top, Right, Bottom; }
'@

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

$process = Start-Process -FilePath $exe -PassThru
try {
    $deadline = [DateTime]::Now.AddSeconds(40)
    while ($process.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::Now -lt $deadline) {
        Start-Sleep -Milliseconds 300
        $process.Refresh()
    }

    if ($process.MainWindowHandle -eq [IntPtr]::Zero) {
        throw 'メインウィンドウが表示されませんでした。データベース接続を確認してください。'
    }

    Start-Sleep -Milliseconds 2500
    [Win.Native]::SetForegroundWindow($process.MainWindowHandle) | Out-Null

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $tabCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)
    $tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition)

    Write-Host "タブ数: $($tabs.Count)"

    function Script:Save-Window([IntPtr]$handle, [string]$path) {
        $rect = New-Object Win.Native+RECT
        [Win.Native]::GetWindowRect($handle, [ref]$rect) | Out-Null
        $width = $rect.Right - $rect.Left
        $height = $rect.Bottom - $rect.Top
        $bitmap = New-Object System.Drawing.Bitmap($width, $height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $hdc = $graphics.GetHdc()
        [Win.Native]::PrintWindow($handle, $hdc, 2) | Out-Null
        $graphics.ReleaseHdc($hdc)
        $graphics.Dispose()
        $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        $bitmap.Dispose()
        Write-Host "  保存: $path"
    }

    for ($i = 0; $i -lt $tabs.Count; $i++) {
        $tab = $tabs.Item($i)
        $name = $tab.Current.Name
        $pattern = $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
        $pattern.Select()
        Start-Sleep -Milliseconds $WaitMilliseconds

        $safe = ($name -replace '[\\/:*?"<>|]', '_')
        Save-Window $process.MainWindowHandle (Join-Path $OutputDirectory ("{0:D2}_{1}.png" -f ($i + 1), $safe))
    }
}
finally {
    if (-not $process.HasExited) {
        $process.CloseMainWindow() | Out-Null
        Start-Sleep -Milliseconds 800
        if (-not $process.HasExited) {
            $process.Kill()
        }
    }
}

# 一括登録の画面は --bulk で単独起動して撮る
$bulk = Start-Process -FilePath $exe -ArgumentList '--bulk' -PassThru
try {
    $deadline = [DateTime]::Now.AddSeconds(30)
    while ($bulk.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::Now -lt $deadline) {
        Start-Sleep -Milliseconds 300
        $bulk.Refresh()
    }

    if ($bulk.MainWindowHandle -ne [IntPtr]::Zero) {
        Start-Sleep -Seconds 2
        Save-Window $bulk.MainWindowHandle (Join-Path $OutputDirectory '08_一括登録.png')
    }
}
finally {
    if (-not $bulk.HasExited) {
        $bulk.CloseMainWindow() | Out-Null
        Start-Sleep -Milliseconds 800
        if (-not $bulk.HasExited) { $bulk.Kill() }
    }
}

Write-Host ''
Write-Host "スクリーンショット: $OutputDirectory" -ForegroundColor Green
Get-ChildItem $OutputDirectory -Filter *.png | ForEach-Object { Write-Host ("  {0} ({1:N0} KB)" -f $_.Name, ($_.Length / 1024)) }
