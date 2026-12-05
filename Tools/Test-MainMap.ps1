param([string]$Unity)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$versions = Get-Content "$PSScriptRoot/unity-versions.json" -Raw | ConvertFrom-Json
$version = ($versions.editor[0] -split ': ')[1]
if (!$Unity) {
    $hub = "$env:APPDATA/UnityHub/editors-v2.json"
    if (Test-Path -LiteralPath $hub) {
        $Unity = python -c "import json,sys; print(next((e['location'][0] for e in json.load(open(sys.argv[1],encoding='utf-8'))['data'] if e['version']==sys.argv[2]),''))" $hub $version
    }
}
if (!$Unity -or !(Test-Path -LiteralPath $Unity -PathType Leaf)) {
    throw "Specify -Unity with the path to Unity.exe ($version)."
}
if ((Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -notlike "$version*") {
    throw "Use Unity $version."
}
if (Test-Path "$root/Temp/UnityLockfile") {
    try { [System.IO.File]::Open("$root/Temp/UnityLockfile",'Open','ReadWrite','None').Dispose() }
    catch { throw 'Project is open. Run MainMapTests in Test Runner or use a clean worktree.' }
}
python "$PSScriptRoot/check_unity.py"
if ($LASTEXITCODE) { throw 'Unity asset check failed.' }

$logs = Join-Path $root 'Logs'
New-Item -ItemType Directory -Force $logs | Out-Null
$id = [guid]::NewGuid().ToString('N')
$xml = Join-Path $logs "MainMap-$id.xml"
$log = Join-Path $logs "MainMap-$id.log"
$cli = '-batchmode -projectPath "{0}" -runTests -testPlatform PlayMode -testFilter MainMapTests -testResults "{1}" -logFile "{2}"' -f $root,$xml,$log
$proc = Start-Process -FilePath $Unity -ArgumentList $cli -WindowStyle Hidden -PassThru
$proc.WaitForExit()
if (!(Test-Path $xml)) { throw "No test results. See $log" }
$summary = ([xml](Get-Content -LiteralPath $xml -Raw -Encoding UTF8)).'test-run'
Write-Output "$($summary.passed)/$($summary.total) passed. $xml"
if ($proc.ExitCode -ne 0 -or $summary.result -ne 'Passed' -or
    [int]$summary.passed -lt 5 -or $summary.passed -ne $summary.total) {
    throw "MainMap checks failed. See $log"
}
