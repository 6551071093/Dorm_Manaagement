param(
    [string]$ServerInstance = ".",
    [ValidateSet("Latest", "Sample")]
    [string]$DataMode = "Latest",
    [string]$SqlUser = "",
    [string]$SqlPassword = ""
)

$ErrorActionPreference = "Stop"

# Kiem tra sqlcmd
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    Write-Host "[LOI] Khong tim thay lenh 'sqlcmd'." -ForegroundColor Red
    Write-Host "Hay cai SQL Server Command Line Utilities (sqlcmd), hoac mo SSMS va chay lan luot:"
    Write-Host "  1. 01_CreateDatabase_Tables.sql"
    Write-Host "  2. 02_CreateIndexes_Triggers.sql"
    Write-Host "  3. 03_StoredProcedures_Views.sql"
    Write-Host "  4. 05_LimitRoomCapacity.sql (tren DB QuanLyKTXDB)"
    Write-Host "  5. ../snapshots/LatestData.sql (tren DB QuanLyKTXDB)"
    Write-Host "  6. 08_CompleteAcademicCatalog2026.sql (tren DB QuanLyKTXDB)"
    exit 1
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$snapshotPath = Join-Path (Split-Path -Parent $scriptDir) "snapshots\LatestData.sql"

$authArgs = @("-S", $ServerInstance, "-C", "-f", "65001", "-b")
if ([string]::IsNullOrWhiteSpace($SqlUser)) {
    $authArgs += "-E"
} else {
    $authArgs += @("-U", $SqlUser, "-P", $SqlPassword)
}

function Invoke-SqlFile([string]$FilePath, [string]$DatabaseName = "") {
    if (-not (Test-Path $FilePath)) {
        throw "Khong tim thay file SQL: $FilePath"
    }
    $cmdArgs = @($authArgs)
    if (-not [string]::IsNullOrWhiteSpace($DatabaseName)) {
        $cmdArgs += @("-d", $DatabaseName)
    }
    $cmdArgs += @("-i", $FilePath)

    Write-Host "-> Dang chay: $(Split-Path -Leaf $FilePath)..." -ForegroundColor Cyan
    & sqlcmd @cmdArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Loi khi chay file: $FilePath (ExitCode: $LASTEXITCODE)"
    }
}

Write-Host "=== KHOI TAO DATABASE QuanLyKTXDB ===" -ForegroundColor Green
Write-Host "Server : $ServerInstance"
Write-Host "Data   : $DataMode"
Write-Host ""

Invoke-SqlFile (Join-Path $scriptDir "01_CreateDatabase_Tables.sql")
Invoke-SqlFile (Join-Path $scriptDir "02_CreateIndexes_Triggers.sql")
Invoke-SqlFile (Join-Path $scriptDir "03_StoredProcedures_Views.sql")
Invoke-SqlFile (Join-Path $scriptDir '05_LimitRoomCapacity.sql') "QuanLyKTXDB"

if ($DataMode -eq "Sample") {
    $samplePath = Join-Path $scriptDir "04_InsertSampleData.sql"
    if (-not (Test-Path $samplePath)) {
        throw "Goi ban giao nay khong kem 04_InsertSampleData.sql. Hay chay voi -DataMode Latest (mac dinh) de nap snapshots\LatestData.sql."
    }
    Invoke-SqlFile $samplePath
} else {
    Invoke-SqlFile $snapshotPath "QuanLyKTXDB"
}

$catalog2026Path = Join-Path $scriptDir "08_CompleteAcademicCatalog2026.sql"
if (Test-Path $catalog2026Path) {
    Invoke-SqlFile $catalog2026Path "QuanLyKTXDB"
}

Write-Host ""
Write-Host "[HOAN TAT] Da nap xong database QuanLyKTXDB tren $ServerInstance!" -ForegroundColor Green
Write-Host "Tai khoan demo: admin / Admin@123 | nhanvien01 / NhanVien@123 | sv2026001 / SinhVien@123"
