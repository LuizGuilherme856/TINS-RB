# Same-machine test for the private network path. Does not contact a second PC.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Player,
    [ValidateRange(1024, 65535)][int]$Port = 38642,
    [string]$Adapter='Radmin VPN',
    [string]$LogFolder,
    [ValidateRange(60, 600)][int]$TimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'
$game = Get-Item -LiteralPath $Player
if ($game.Extension -ne '.exe') { throw 'Expected a Windows Development Build (.exe).' }
if (Get-NetUDPEndpoint -LocalPort $Port -ErrorAction SilentlyContinue) { throw "UDP port $Port already in use" }
if (!$LogFolder) { $LogFolder = $game.DirectoryName }
$LogFolder=(Resolve-Path -LiteralPath $LogFolder -ErrorAction Stop).Path
$run = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$players = @()
$previous = $env:TINS_AVENUE_ROOM
$address = (Get-NetIPAddress -InterfaceAlias $Adapter -AddressFamily IPv4 -AddressState Preferred |
    Where-Object { $_.IPAddress -notlike '169.254.*' } | Select-Object -First 1).IPAddress
if (!$address) { throw 'Select a private interface for the local simulation.' }
$bytes = New-Object byte[] 32
$generator = [Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $generator.GetBytes($bytes)
    $env:TINS_AVENUE_ROOM = [Convert]::ToBase64String($bytes)
    foreach ($role in @('host', 'guest')) {
        $logName = "avenue-$run-$role.log"
        $log = Join-Path $LogFolder $logName
        $argsForPlayer = @("-tins-$role", '-tins-port', $Port, '-tins-bind', $address, '-tins-peer', $address, '-tins-probe', '-noaudio',
            '-screen-fullscreen', 0, '-screen-width', 960, '-screen-height', 540,
            '-logFile', ('"' + $log + '"'))
        $process = Start-Process -FilePath $game.FullName -WorkingDirectory $game.DirectoryName `
            -ArgumentList $argsForPlayer -WindowStyle Hidden -PassThru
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
        if (!($lines | Select-String -Pattern '^\[Avenue\] (guest|host) authenticated ')) { throw "Wrong transport" }
        if ($instance.Process.ExitCode -ne 0 -or "$report" -notmatch '^\[Avenue\] PASS' -or $errors) {
            $errors | Select-Object -First 3 | ForEach-Object { Write-Output $_.Line }
            $passed = $false
        }
    }
    if (!$passed) { throw 'Avenue test failed. See the two player logs.' }
}
finally {
    $env:TINS_AVENUE_ROOM = $previous
    $generator.Dispose()
    [Array]::Clear($bytes,0,$bytes.Length)
    # Limit cleanup to processes created by this invocation.
    foreach ($instance in $players) {
        if (!$instance.Process.HasExited) {
            [void]$instance.Process.CloseMainWindow()
            if (!$instance.Process.WaitForExit(5000)) { $instance.Process.Kill() }
        }
        $instance.Process.Dispose()
    }
}

