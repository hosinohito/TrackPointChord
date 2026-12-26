param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) { throw '.NET Framework x64 C# compiler not found.' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$out = (Resolve-Path -LiteralPath $OutputDirectory).Path
& $csc /nologo /target:winexe /platform:x64 /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$out\TrackPointChord.exe" (Join-Path $PSScriptRoot 'TrackPointChord.cs')
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
& $csc /nologo /target:winexe /platform:x64 /optimize+ /reference:System.Windows.Forms.dll "/out:$out\Install.exe" (Join-Path $PSScriptRoot 'Setup.cs')
if ($LASTEXITCODE -ne 0) { throw 'Setup build failed.' }
foreach ($name in @('Uninstall.exe','Disable-LenovoScroll.exe','Restore-LenovoScroll.exe')) {
    Copy-Item -LiteralPath (Join-Path $out 'Install.exe') -Destination (Join-Path $out $name) -Force
}
$test = Start-Process -FilePath (Join-Path $out 'TrackPointChord.exe') -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode -ne 0) { throw "Self-test failed: $($test.ExitCode)" }
Write-Output "Build and self-test passed: $out"