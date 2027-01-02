# Builds GameMode Lite in a temporary folder and tests it with dummy programs. Takes about a minute.
# Your installed copy, its settings and your real apps are not touched.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $work = Join-Path $env:TEMP 'gamemodelite-tests'; New-Item -ItemType Directory -Force $work | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"; $refs = '/r:System.Management.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll'
foreach ($f in 'GameModeLite.cs', 'GameModeLite.ico', 'app.manifest', 'build.ps1') { Copy-Item "$root\$f" $work -Force }
& "$work\build.ps1"; if ($LASTEXITCODE) { throw 'GameMode Lite did not build' }
function Build-Test($src, $main, $out) { & $csc /nologo /target:exe "/out:$work\$out" "/main:$main" $refs "/resource:$work\GameModeLite.ico,icon.ico" "$PSScriptRoot\$src" "$work\GameModeLite.cs"; if ($LASTEXITCODE) { throw "$src did not build" } }
foreach ($n in 'GmlFakeApp', 'GmlFakeSoft', 'GmlFakeNo', 'GmlFakeGame') { & $csc /nologo /target:winexe "/out:$work\$n.exe" "$PSScriptRoot\Dummy.cs"; if ($LASTEXITCODE) { throw 'Dummy did not build' } }
Build-Test 'EngineTest.cs' 'T' 'engine-test.exe'; Build-Test 'PauseAndWindowTest.cs' 'T2' 'pause-test.exe'
# The groups use different dummy programs, so they can run side by side.
$runs = @(@('engine-test.exe', "`"$work`"", 'engine'), @('pause-test.exe', "`"$work`" pause", 'pause'), @('pause-test.exe', "`"$work`" ui", 'window'), @('pause-test.exe', "`"$work`" riot", 'riot'), @('pause-test.exe', "`"$work`" helper", 'helper')) | ForEach-Object {
    [pscustomobject]@{ Name = $_[2]; P = Start-Process "$work\$($_[0])" $_[1] -PassThru -WindowStyle Hidden -RedirectStandardOutput "$work\$($_[2]).txt" -RedirectStandardError "$work\$($_[2]).err" } }
$pass = 0; $fail = 0
foreach ($r in $runs) {
    if (-not $r.P.WaitForExit(100000)) { $r.P.Kill(); "FAIL $($r.Name): timed out"; $fail++ }
    $o = @(Get-Content "$work\$($r.Name).txt") -match '^(PASS|FAIL)'; "== $($r.Name)"; $o; $pass += @($o -like 'PASS*').Count; $fail += @($o -like 'FAIL*').Count
    $e = Get-Content "$work\$($r.Name).err" -Raw; if ($e) { $e; $fail++ } }
"$pass passed, $fail failed"; exit [int]($fail -gt 0)
