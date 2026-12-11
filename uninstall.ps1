$ErrorActionPreference = 'Stop'
$installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\VoiceOffline'
$installedExe = Join-Path $installDirectory 'VoiceOffline.exe'
Get-Process -Name VoiceOffline -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $installedExe } | Stop-Process
$shortcutLocations = @(
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Voice Offline.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Programs')) 'Voice Offline.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Startup')) 'Voice Offline.lnk')
)
foreach ($shortcutPath in $shortcutLocations) {
    if (Test-Path -LiteralPath $shortcutPath) { Remove-Item -LiteralPath $shortcutPath }
}
if (Test-Path -LiteralPath $installedExe) { Remove-Item -LiteralPath $installedExe }
foreach ($name in @('VoiceOffline.previous.exe', 'VoiceOffline.new.exe')) {
    $file = Join-Path $installDirectory $name
    if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
}
Write-Output 'Voice Offline removed. Personal voice and position settings were kept.'
