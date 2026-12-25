# Run a Windows Development Build with CampaignTitle first and Velaria - Avenida included.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Player,
    [ValidateRange(1024, 65535)][int]$Port = 38641,
    [ValidateRange(60, 600)][int]$TimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'
$game = Get-Item -LiteralPath $Player
if ($game.Extension -ne '.exe') { throw 'Expected a Windows Development Build (.exe).' }
if (Get-NetUDPEndpoint -LocalPort $Port -ErrorAction SilentlyContinue) { throw "UDP port $Port already in use" }
$run = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$players = @()
try {
    foreach ($role in @('host', 'guest')) {
        $logName = "avenue-$run-$role.log"
        $argsForPlayer = @("-tins-$role", '-tins-port', $Port, '-tins-probe', '-noaudio',
            '-screen-fullscreen', 0, '-screen-width', 960, '-screen-height', 540,
            '-logFile', $logName)
        $process = Start-Process -FilePath $game.FullName -WorkingDirectory $game.DirectoryName `
            -ArgumentList $argsForPlayer -WindowStyle Hidden -PassThru
        $log = Join-Path $game.DirectoryName $logName
        $players += [PSCustomObject]@{ Role = $role; Process = $process; Log = $log }
        Write-Output "$role PID $($process.Id) $log"
        Start-Sleep -Milliseconds 750
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ($players.Process.HasExited -contains $false) {
        if ([DateTime]::UtcNow -ge $deadline) { throw 'Avenue test timed out.' }
        Start-Sleep -Milliseconds 500
    }

    $passed = $true
    foreach ($instance in $players) {
        $lines = Get-Content -LiteralPath $instance.Log
        $report = $lines | Select-String -Pattern '^\[Avenue\] (PASS|FAIL)'
        Write-Output "$($instance.Role) exit $($instance.Process.ExitCode) $report"
        $errors = $lines | Select-String -Pattern 'Exception\s*:|^Error:|^Assertion failed|^Crash!!!'
        if ($instance.Process.ExitCode -ne 0 -or "$report" -notmatch '^\[Avenue\] PASS' -or $errors) {
            $errors | Select-Object -First 3 | ForEach-Object { Write-Output $_.Line }
            $passed = $false
        }
    }
    if (!$passed) { throw 'Avenue test failed. See the two player logs.' }
}
finally {
    # Limit cleanup to processes created by this invocation.
    foreach ($instance in $players) {
        if (!$instance.Process.HasExited) {
            [void]$instance.Process.CloseMainWindow()
            if (!$instance.Process.WaitForExit(5000)) { $instance.Process.Kill() }
        }
        $instance.Process.Dispose()
    }
}
