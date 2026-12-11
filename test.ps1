$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$speech = Get-ChildItem -LiteralPath (Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Speech') -Filter System.Speech.dll -Recurse | Select-Object -First 1 -ExpandProperty FullName
$testOutput = Join-Path $PSScriptRoot ('test-results\integration-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $testOutput -Force | Out-Null
& $compiler /nologo /target:winexe /main:IntegrationTests /platform:x64 /optimize+ "/out:$PSScriptRoot\bin\IntegrationTests.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll /reference:System.Xml.Linq.dll "/reference:$speech" (Join-Path $PSScriptRoot 'IntegrationTests.cs') (Join-Path $PSScriptRoot 'VoiceOffline.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
$installedExe = Join-Path $env:LOCALAPPDATA 'Programs\VoiceOffline\VoiceOffline.exe'
$runningInstalled = @(Get-Process -Name VoiceOffline -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $installedExe })
try {
    # Keep real clipboard tests from triggering the user's installed reader.
    if ($runningInstalled.Count -gt 0) {
        Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class VoiceTestWindow { [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, int m, IntPtr p, IntPtr l); }'
        $window = [VoiceTestWindow]::FindWindow([NullString]::Value, 'Voice Offline')
        if ($window -ne [IntPtr]::Zero) { [VoiceTestWindow]::PostMessage($window, 0x8002, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null }
        foreach ($process in $runningInstalled) { if (-not $process.WaitForExit(1500)) { Stop-Process -Id $process.Id; $process.WaitForExit() } }
    }
    $runner = Start-Process -FilePath (Join-Path $PSScriptRoot 'bin\IntegrationTests.exe') -ArgumentList @(('"' + (Join-Path $PSScriptRoot 'bin\VoiceOffline.exe') + '"'), ('"' + $testOutput + '"')) -WindowStyle Hidden -PassThru
    if (-not $runner.WaitForExit(55000)) { Stop-Process -Id $runner.Id; throw 'Integration tests timed out.' }
    Get-Content -LiteralPath (Join-Path $testOutput 'results.txt')
    if ($runner.ExitCode -ne 0) { throw 'Integration tests failed.' }
    Write-Output "Test artifacts: $testOutput"
}
finally {
    if ($runningInstalled.Count -gt 0) { Start-Process -FilePath $installedExe -WindowStyle Normal }
}
