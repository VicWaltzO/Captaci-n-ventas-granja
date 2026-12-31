$ErrorActionPreference = 'Stop'

$packageRoot = $PSScriptRoot
$appSource = Join-Path $packageRoot 'Aplicacion'
$exeName = 'VentasGranja.Desktop.exe'
$sourceExe = Join-Path $appSource $exeName

if (-not (Test-Path -LiteralPath $sourceExe -PathType Leaf)) {
    throw "No se encontró $exeName dentro de la carpeta Aplicacion."
}

$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\Ventas Granja'
$installExe = Join-Path $installRoot $exeName
$runningApp = Get-Process -Name 'VentasGranja.Desktop' -ErrorAction SilentlyContinue |
    Where-Object { try { $_.Path -eq $installExe } catch { $false } }

if ($runningApp) {
    throw 'Cierra Ventas Granja antes de instalar o actualizarla.'
}

New-Item -ItemType Directory -Path $installRoot -Force | Out-Null
Copy-Item -Path (Join-Path $appSource '*') -Destination $installRoot -Recurse -Force
Copy-Item -LiteralPath (Join-Path $packageRoot 'Desinstalar-VentasGranja.ps1') -Destination (Join-Path $installRoot 'Desinstalar-VentasGranja.ps1') -Force

$startMenuFolder = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$startMenuShortcut = Join-Path $startMenuFolder 'Ventas Granja.lnk'
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Ventas Granja.lnk'
$shell = New-Object -ComObject WScript.Shell

foreach ($shortcutPath in @($startMenuShortcut, $desktopShortcut)) {
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $installExe
    $shortcut.WorkingDirectory = $installRoot
    $shortcut.IconLocation = "$installExe,0"
    $shortcut.Description = 'Sistema local de ventas y pesaje de granja'
    $shortcut.Save()
}

$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VentasGranja'
New-Item -Path $uninstallKey -Force | Out-Null
$uninstaller = Join-Path $installRoot 'Desinstalar-VentasGranja.ps1'
$uninstallCommand = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "{0}"' -f $uninstaller
Set-ItemProperty -Path $uninstallKey -Name 'DisplayName' -Value 'Ventas Granja'
Set-ItemProperty -Path $uninstallKey -Name 'DisplayVersion' -Value '1.0.0'
Set-ItemProperty -Path $uninstallKey -Name 'Publisher' -Value 'Huevos SAC'
Set-ItemProperty -Path $uninstallKey -Name 'InstallLocation' -Value $installRoot
Set-ItemProperty -Path $uninstallKey -Name 'DisplayIcon' -Value $installExe
Set-ItemProperty -Path $uninstallKey -Name 'UninstallString' -Value $uninstallCommand
Set-ItemProperty -Path $uninstallKey -Name 'NoModify' -Value 1 -Type DWord
Set-ItemProperty -Path $uninstallKey -Name 'NoRepair' -Value 1 -Type DWord

Write-Host 'Ventas Granja se instaló para este usuario.' -ForegroundColor Green
Write-Host 'Se crearon accesos directos en el escritorio y en Inicio.'
Start-Process -FilePath $installExe -WorkingDirectory $installRoot
