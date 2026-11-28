<#
.SYNOPSIS
    Runs the two-instance co-op sync test: one Unity instance hosts, a second one joins as a client,
    and each checks that it sees what the other did (CoopTwoInstanceTests).

.DESCRIPTION
    A single Unity editor cannot be both sides, and two editors cannot open the same project folder,
    so this script mirrors the project into a second folder and starts one batch-mode editor on each.

    Close the Unity editor for this project before running (a project can only be open once).
    The first run copies the whole project including its Library folder (a few GB); later runs only
    copy what changed.

.EXAMPLE
    .\Tools\Run-CoopTwoInstanceTest.ps1
    .\Tools\Run-CoopTwoInstanceTest.ps1 -UnityPath "C:\Program Files\Unity\Hub\Editor\6000.5.1f1\Editor\Unity.exe"
#>
param(
    [string]$UnityPath = "G:\Unity\6000.5.1f1\Editor\Unity.exe",
    [string]$ClientCopy = (Join-Path $env:TEMP "RailboundCoopClient"),
    [int]$Port = 47822
)

$ErrorActionPreference = "Stop"

$project = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path $UnityPath)) {
    throw "Unity was not found at '$UnityPath'. Pass -UnityPath with the path to Unity.exe (version 6000.5.1f1)."
}

# Logs/ is ignored by git.
$resultsDir = Join-Path $project "Logs\CoopTwoInstance"
New-Item -ItemType Directory -Force -Path $resultsDir | Out-Null

function Copy-Mirror {
    param([string]$From, [string]$To, [string[]]$ExcludeDirs = @())

    $robocopyArgs = @($From, $To, "/MIR", "/NFL", "/NDL", "/NJH", "/NJS", "/NP", "/MT:16")
    if ($ExcludeDirs.Count -gt 0) { $robocopyArgs += @("/XD") + $ExcludeDirs }
    robocopy @robocopyArgs | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "robocopy failed with exit code $LASTEXITCODE while copying '$From'."
    }
}

if (-not (Test-Path (Join-Path $ClientCopy "Library"))) {
    # First run: seed the copy with the import cache too, so it does not re-import every asset.
    Write-Host "Creating client copy at $ClientCopy (first run, copies the Library folder) ..."
    Copy-Mirror -From $project -To $ClientCopy -ExcludeDirs @(".git", "Temp", "Logs", "UserSettings")
}
else {
    # Later runs: only sources. Each copy keeps its own Library; overwriting it with the other
    # project's compile output leaves mismatched assemblies and breaks compilation.
    Write-Host "Updating client copy at $ClientCopy ..."
    foreach ($folder in @("Assets", "Packages", "ProjectSettings")) {
        Copy-Mirror -From (Join-Path $project $folder) -To (Join-Path $ClientCopy $folder)
    }
}

function Start-Side {
    param([string]$Role, [string]$ProjectPath)

    $resultFile = Join-Path $resultsDir "$Role-results.xml"
    $logFile = Join-Path $resultsDir "$Role.log"
    Remove-Item -Force -ErrorAction SilentlyContinue $resultFile, $logFile

    $unityArgs = @(
        "-batchmode", "-nographics",
        "-projectPath", "`"$ProjectPath`"",
        "-runTests", "-testPlatform", "EditMode",
        "-testFilter", "CoopTwoInstanceTests",
        "-testResults", "`"$resultFile`"",
        "-logFile", "`"$logFile`""
    )

    # The test reads its role and port from the environment of the editor process.
    $env:COOP_TEST_ROLE = $Role
    $env:COOP_TEST_PORT = "$Port"
    return Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -PassThru
}

Write-Host "Starting host and client (UDP port $Port) ..."
$hostProcess = Start-Side -Role "host" -ProjectPath $project
$clientProcess = Start-Side -Role "client" -ProjectPath $ClientCopy
Remove-Item Env:\COOP_TEST_ROLE, Env:\COOP_TEST_PORT -ErrorAction SilentlyContinue

$sides = @(
    @{ Role = "host"; Process = $hostProcess },
    @{ Role = "client"; Process = $clientProcess }
)

# Wait for both. If one side quits without producing a result (it failed to start or compile),
# stop the other one instead of letting it wait minutes for a partner that will never come.
while (-not ($hostProcess.HasExited -and $clientProcess.HasExited)) {
    Start-Sleep -Seconds 2
    foreach ($side in $sides) {
        $resultFile = Join-Path $resultsDir "$($side.Role)-results.xml"
        if ($side.Process.HasExited -and -not (Test-Path $resultFile)) {
            foreach ($other in $sides) {
                if (-not $other.Process.HasExited) {
                    Write-Host "$($side.Role) exited without a result; stopping $($other.Role)." -ForegroundColor Yellow
                    Stop-Process -Id $other.Process.Id -Force -Confirm:$false
                    $other.Process.WaitForExit()
                }
            }
        }
    }
}

$failed = $false
foreach ($role in @("host", "client")) {
    $resultFile = Join-Path $resultsDir "$role-results.xml"
    if (-not (Test-Path $resultFile)) {
        Write-Host "$role : no result file (see $resultsDir\$role.log)" -ForegroundColor Red
        $failed = $true
        continue
    }

    [xml]$xml = Get-Content -Raw -Path $resultFile
    $run = $xml.'test-run'
    $summary = "$role : $($run.result)  (passed $($run.passed), failed $($run.failed), skipped $($run.skipped))"
    if ($run.result -eq "Passed") {
        Write-Host $summary -ForegroundColor Green
    }
    else {
        Write-Host $summary -ForegroundColor Red
        $failed = $true
        foreach ($message in $xml.SelectNodes("//test-case[@result!='Passed']//message")) {
            Write-Host "    $($message.InnerText.Trim())"
        }
    }
}

Write-Host "Results and logs: $resultsDir"
if ($failed) { exit 1 }
exit 0
