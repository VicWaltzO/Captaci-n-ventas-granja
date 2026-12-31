$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$artifactsRoot = Join-Path $repoRoot 'artifacts'
$packageRoot = Join-Path $artifactsRoot 'VentasGranja-Windows-x64'
$appOutput = Join-Path $packageRoot 'Aplicacion'
$zipPath = Join-Path $artifactsRoot 'VentasGranja-Instalador-Windows-x64.zip'
$expectedParent = [IO.Path]::GetFullPath($artifactsRoot).TrimEnd('\') + '\'
$resolvedPackage = [IO.Path]::GetFullPath($packageRoot)

if (-not $resolvedPackage.StartsWith($expectedParent, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'La carpeta de salida está fuera de artifacts.'
}

if (Test-Path -LiteralPath $packageRoot) {
    Remove-Item -LiteralPath $packageRoot -Recurse -Force
}
if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
New-Item -ItemType Directory -Path $appOutput -Force | Out-Null

$projectPath = Join-Path $repoRoot 'src\VentasGranja.Desktop\VentasGranja.Desktop.csproj'
& dotnet publish $projectPath -c Release -r win-x64 --self-contained true -o $appOutput
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish terminó con código $LASTEXITCODE."
}

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Instalar-VentasGranja.ps1') -Destination $packageRoot
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Desinstalar-VentasGranja.ps1') -Destination $packageRoot
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Instalar.bat') -Destination $packageRoot
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LEEME.txt') -Destination $packageRoot

Compress-Archive -Path (Join-Path $packageRoot '*') -DestinationPath $zipPath -CompressionLevel Optimal
Write-Host "Instalador listo: $zipPath" -ForegroundColor Green
