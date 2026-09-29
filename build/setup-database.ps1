<#
.SYNOPSIS
    SourceTutorDb（ソースコード解説手順書ジェネレーターのデータベース）を作成します。

.DESCRIPTION
    db\01_schema.sql と db\02_seed_master.sql を sqlcmd で実行します。
    どちらも「すでにある場合は作らない」書き方なので、何度実行しても安全です。

    ファイルは BOM 無し UTF-8 で保存されているため、必ず -f 65001 を付けて実行します。
    これを省くと sqlcmd がシステム既定（cp932）として読み、日本語コメントが化けて構文エラーになります。

.PARAMETER Server
    接続先。既定は .\SQLEXPRESS。

.PARAMETER Database
    作成するデータベース名。既定は SourceTutorDb。テスト用に別名を作るときに使います。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File build\setup-database.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File build\setup-database.ps1 -Database SourceTutorDb_Test
#>
[CmdletBinding()]
param(
    [string]$Server = '.\SQLEXPRESS',
    [string]$Database = 'SourceTutorDb'
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$scripts = @(
    (Join-Path $repositoryRoot 'db\01_schema.sql'),
    (Join-Path $repositoryRoot 'db\02_seed_master.sql')
)

foreach ($script in $scripts) {
    if (-not (Test-Path $script)) {
        throw "スクリプトが見つかりません: $script"
    }
}

$sqlcmd = (Get-Command sqlcmd -ErrorAction SilentlyContinue)
if (-not $sqlcmd) {
    throw 'sqlcmd が見つかりません。SQL Server Command Line Utilities（または SSMS）を入れてください。'
}

Write-Host "接続先       : $Server"
Write-Host "データベース : $Database"
Write-Host ''

foreach ($script in $scripts) {
    Write-Host ("実行中: " + (Split-Path -Leaf $script))

    if ($Database -eq 'SourceTutorDb') {
        & sqlcmd -S $Server -E -f 65001 -b -i $script
    }
    else {
        # 別名のデータベースを作る場合は、スクリプト内の名前を置き換えてから流す
        $temporary = [System.IO.Path]::GetTempFileName() + '.sql'
        try {
            $text = [System.IO.File]::ReadAllText($script)
            $text = $text.Replace('SourceTutorDb', $Database)
            [System.IO.File]::WriteAllText($temporary, $text, (New-Object System.Text.UTF8Encoding $false))
            & sqlcmd -S $Server -E -f 65001 -b -i $temporary
        }
        finally {
            Remove-Item $temporary -ErrorAction SilentlyContinue
        }
    }

    if ($LASTEXITCODE -ne 0) {
        throw "スクリプトの実行に失敗しました: $script（終了コード $LASTEXITCODE）"
    }
}

Write-Host ''
Write-Host '作成された表:'
& sqlcmd -S $Server -d $Database -E -f 65001 -h -1 -W -Q "SET NOCOUNT ON; SELECT name FROM sys.tables ORDER BY name;"

Write-Host ''
Write-Host 'マスタの件数:'
& sqlcmd -S $Server -d $Database -E -f 65001 -h -1 -W -Q @"
SET NOCOUNT ON;
SELECT CONCAT('m_setting       = ', COUNT(*)) FROM dbo.m_setting;
SELECT CONCAT('m_item_template = ', COUNT(*)) FROM dbo.m_item_template;
SELECT CONCAT('m_glossary      = ', COUNT(*)) FROM dbo.m_glossary;
"@

Write-Host ''
Write-Host '完了しました。src\SourceTutor.App を起動してください。' -ForegroundColor Green
