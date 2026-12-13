param(
    [switch]$DebugBuild
)

$ErrorActionPreference = "Stop"

$srcDir  = Split-Path -Parent $PSCommandPath
$rootDir = Split-Path -Parent $srcDir
$csFile  = Join-Path $srcDir "YasakSikiciGui.cs"
$icoFile = Join-Path $srcDir "app.ico"
$manFile = Join-Path $srcDir "app.manifest"
$outExe  = Join-Path $rootDir "YasakSikici.exe"

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "csc.exe (.NET Framework 4.x) bulunamadı."
}

$running = Get-Process -Name "YasakSikici" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "[!] Çalışan YasakSikici.exe kapatılıyor..." -ForegroundColor Yellow
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 300
}

foreach ($srcFile in @($csFile, $icoFile, $manFile)) {
    if (Test-Path -LiteralPath $srcFile) {
        $attr = [System.IO.File]::GetAttributes($srcFile)
        if ($attr -band [System.IO.FileAttributes]::Hidden) {
            [System.IO.File]::SetAttributes($srcFile, ($attr -band (-bnot [System.IO.FileAttributes]::Hidden)))
        }
    }
}

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/utf8output",
    "/warn:4",
    "/warnaserror+",
    "/out:$outExe",
    "/win32icon:$icoFile",
    "/win32manifest:$manFile",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.ServiceProcess.dll"
)

if ($DebugBuild) {
    $argsList += "/debug+"
} else {
    $argsList += "/optimize+"
}

$argsList += $csFile

Write-Host "[i] Derleniyor: $outExe" -ForegroundColor Cyan
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Derleme başarısız (exit=$LASTEXITCODE)."
}

$vi = (Get-Item $outExe).VersionInfo
Write-Host "[OK] Derleme başarılı: $outExe ($([math]::Round((Get-Item $outExe).Length / 1KB, 1)) KB | v$($vi.FileVersion))" -ForegroundColor Green
