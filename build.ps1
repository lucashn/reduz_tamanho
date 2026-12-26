Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$srcDir = Join-Path $root "src"
$assetsDir = Join-Path $root "assets"
$distDir = Join-Path $root "dist"
$iconPath = Join-Path $assetsDir "app.ico"
$manifestPath = Join-Path $srcDir "app.manifest"
$outputExe = Join-Path $distDir "ReduzTamanho.exe"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "Compilador C# nao encontrado em: $csc"
}

if (-not (Test-Path $iconPath)) {
    & (Join-Path $assetsDir "generate_icon.ps1") -OutputPath $iconPath
}

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

$csFiles = Get-ChildItem -Path $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
if (-not $csFiles -or $csFiles.Count -eq 0) {
    throw "Nenhum arquivo .cs encontrado em: $srcDir"
}

$compilerArgs = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/codepage:65001",
    "/warn:4",
    "/out:$outputExe",
    "/win32manifest:$manifestPath",
    "/win32icon:$iconPath",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.IO.Compression.dll",
    "/reference:System.IO.Compression.FileSystem.dll",
    "/reference:System.Net.Http.dll"
) + $csFiles

Write-Host "Compilando ReduzTamanho.exe..."
& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilacao (codigo $LASTEXITCODE)."
}

$exeInfo = Get-Item $outputExe
Write-Host ("Compilado com sucesso: {0} ({1:N0} bytes)" -f $exeInfo.FullName, $exeInfo.Length)
