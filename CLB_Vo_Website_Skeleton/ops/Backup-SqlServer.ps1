param(
    [string]$BackupDirectory = $env:CLBVO_BACKUP_DIR,
    [string]$SqlPackagePath = "SqlPackage.exe",
    [switch]$Weekly
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($env:SQL_CONNECTION_STRING)) {
    throw "Set SQL_CONNECTION_STRING in the scheduler/process environment before running backups."
}

$sqlPackage = Get-Command $SqlPackagePath -ErrorAction SilentlyContinue
if (-not $sqlPackage) {
    throw "SqlPackage was not found. Install SqlPackage or pass -SqlPackagePath."
}

if ([string]::IsNullOrWhiteSpace($BackupDirectory)) {
    $BackupDirectory = Join-Path $PSScriptRoot "..\backups"
}
$BackupDirectory = [System.IO.Path]::GetFullPath($BackupDirectory)
New-Item -ItemType Directory -Force -Path $BackupDirectory | Out-Null

$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"

function Export-Bacpac([string]$FilePath) {
    Write-Host "Exporting SQL Server database to $FilePath"
    & $sqlPackage.Source /Action:Export "/SourceConnectionString:$env:SQL_CONNECTION_STRING" "/TargetFile:$FilePath" /p:VerifyExtraction=True
    if ($LASTEXITCODE -ne 0) {
        throw "SqlPackage export failed with exit code $LASTEXITCODE."
    }
}

Export-Bacpac (Join-Path $BackupDirectory "daily_$timestamp.bacpac")
if ($Weekly) {
    Export-Bacpac (Join-Path $BackupDirectory "weekly_$timestamp.bacpac")
}

Get-ChildItem -Path $BackupDirectory -Filter "daily_*.bacpac" -File |
    Sort-Object LastWriteTime -Descending |
    Select-Object -Skip 7 |
    Remove-Item -Force

Get-ChildItem -Path $BackupDirectory -Filter "weekly_*.bacpac" -File |
    Sort-Object LastWriteTime -Descending |
    Select-Object -Skip 4 |
    Remove-Item -Force

Write-Host "Backup completed. Retention: 7 daily and 4 weekly BACPAC files."
