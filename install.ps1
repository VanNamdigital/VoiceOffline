$ErrorActionPreference = 'Stop'
$sourceExe = Join-Path $PSScriptRoot 'bin\VoiceOffline.exe'
& (Join-Path $PSScriptRoot 'build.ps1')
$installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\VoiceOffline'
$installedExe = Join-Path $installDirectory 'VoiceOffline.exe'
New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
$running = @(Get-Process -Name VoiceOffline -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $installedExe })
if ($running.Count -gt 0) {
    Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class VoiceInstallWindow { [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, int m, IntPtr p, IntPtr l); }'
    $window = [VoiceInstallWindow]::FindWindow([NullString]::Value, 'Voice Offline')
    if ($window -ne [IntPtr]::Zero) { [VoiceInstallWindow]::PostMessage($window, 0x8002, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null }
    foreach ($process in $running) { if (-not $process.WaitForExit(2000)) { Stop-Process -Id $process.Id; $process.WaitForExit() } }
}
# Stage the new executable; keep the previous version for rollback.
$stagedExe = Join-Path $installDirectory 'VoiceOffline.new.exe'
$previousExe = Join-Path $installDirectory 'VoiceOffline.previous.exe'
try {
    Copy-Item -LiteralPath $sourceExe -Destination $stagedExe -Force
    if ((Get-FileHash -LiteralPath $sourceExe).Hash -ne (Get-FileHash -LiteralPath $stagedExe).Hash) { throw 'The staged application did not pass verification.' }
    if (Test-Path -LiteralPath $installedExe) { [IO.File]::Replace($stagedExe, $installedExe, $previousExe) }
    else { [IO.File]::Move($stagedExe, $installedExe) }
}
catch {
    if (Test-Path -LiteralPath $stagedExe) { Remove-Item -LiteralPath $stagedExe }
    if ($running.Count -gt 0 -and (Test-Path -LiteralPath $installedExe)) { Start-Process -FilePath $installedExe -WindowStyle Normal }
    throw
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'uninstall.ps1') -Destination (Join-Path $installDirectory 'uninstall.ps1') -Force
$shortcutLocations = @(
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Voice Offline.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Programs')) 'Voice Offline.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Startup')) 'Voice Offline.lnk')
)
$shortcutShell = New-Object -ComObject WScript.Shell
foreach ($shortcutPath in $shortcutLocations) {
    $shortcut = $shortcutShell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $installedExe
    $shortcut.WorkingDirectory = $installDirectory
    $shortcut.Description = 'Voice Offline - Read, pause and resume English text offline'
    $shortcut.Save()
}
# This is the user's interactive toolbar, not a background helper.
Start-Process -FilePath $installedExe -WindowStyle Normal
Write-Output "Installed: $installedExe"
Write-Output 'Desktop, Start menu, and Windows startup shortcuts created.'
Write-Output 'Existing voice, speed, volume and automatic reading preferences were preserved.'
