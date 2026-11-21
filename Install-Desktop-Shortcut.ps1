# Tamas Lounge - Desktop Shortcut Creator
$WshShell = New-Object -ComObject WScript.Shell
$DesktopPath = [Environment]::GetFolderPath('Desktop')
$ShortcutPath = Join-Path $DesktopPath "Tamas Lounge.lnk"
$TargetDir = $PSScriptRoot
$TargetExe = Join-Path $TargetDir "RestaurantManager.exe"
$IconFile = Join-Path $TargetDir "app.ico"

if (-not (Test-Path $TargetExe)) {
    # If run from project root, point to publish directory
    $PublishExe = Join-Path $TargetDir "publish\RestaurantManager.exe"
    if (Test-Path $PublishExe) {
        $TargetDir = Join-Path $TargetDir "publish"
        $TargetExe = $PublishExe
        $IconFile = Join-Path $TargetDir "app.ico"
    }
}

$Shortcut = $WshShell.CreateShortcut($ShortcutPath)
$Shortcut.TargetPath = $TargetExe
$Shortcut.WorkingDirectory = $TargetDir
$Shortcut.IconLocation = "$IconFile, 0"
$Shortcut.Description = "Tamas Lounge - Point of Sale Platform"
$Shortcut.Save()

Write-Host "==========================================================" -ForegroundColor Green
Write-Host " Tamas Lounge - Desktop Shortcut Successfully Created" -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "Target:   $TargetExe"
Write-Host "Icon:     $IconFile (Tamas Lounge Official Logo)"
Write-Host "Shortcut: $ShortcutPath"
