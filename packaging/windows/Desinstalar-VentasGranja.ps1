$ErrorActionPreference = 'Stop'

$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\Ventas Granja'
$installExe = Join-Path $installRoot 'VentasGranja.Desktop.exe'
$runningApp = Get-Process -Name 'VentasGranja.Desktop' -ErrorAction SilentlyContinue |
    Where-Object { try { $_.Path -eq $installExe } catch { $false } }

if ($runningApp) {
    throw 'Cierra Ventas Granja antes de desinstalarla.'
}

$startMenuShortcut = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Ventas Granja.lnk'
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Ventas Granja.lnk'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VentasGranja'

Remove-Item -LiteralPath $startMenuShortcut -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $desktopShortcut -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $uninstallKey -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $installRoot -Recurse -Force

Write-Host 'Ventas Granja se desinstaló. La base de datos local se conservó.'
