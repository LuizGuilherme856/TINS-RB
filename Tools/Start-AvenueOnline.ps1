# Windows development build. The other PC must be on the same private VPN.
[CmdletBinding()]
param(
    [ValidateSet('host','guest')][string]$Role,
    [string]$Player = (Join-Path $PSScriptRoot 'TINS.exe'),
    [string]$Adapter = 'Radmin VPN',
    [string]$RemoteIP,
    [ValidateRange(1024,65535)][int]$Port = 38641
)
$ErrorActionPreference = 'Stop'
$game = Get-Item -LiteralPath $Player
if ($game.Extension -ne '.exe') { throw 'Use o executável TINS.exe.' }
if (!$Role) {
    $roleChoice = Read-Host '1 - Criar sala    2 - Entrar'
    if ($roleChoice -eq '1') { $Role = 'host' }
    elseif ($roleChoice -eq '2') { $Role = 'guest' }
    else { throw 'Opção inválida.' }
}
$localIP = (Get-NetIPAddress -InterfaceAlias $Adapter -AddressFamily IPv4 -AddressState Preferred |
    Where-Object { $_.IPAddress -notlike '169.254.*' } | Select-Object -First 1).IPAddress
if (!$localIP) { throw "Conecte-se à rede privada $Adapter primeiro." }
Write-Host "Seu IP na rede privada é $localIP"
if (!$RemoteIP) { $RemoteIP = Read-Host 'IP do outro PC na mesma rede privada' }
$address = [System.Net.IPAddress]::Parse($RemoteIP)
if ($address.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork -or $address.ToString() -eq $localIP) {
    throw 'Use o IPv4 do outro computador.'
}
$bytes = New-Object byte[] 32
if ($Role -eq 'host') {
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($bytes) } finally { $generator.Dispose() }
    $token = [Convert]::ToBase64String($bytes)
    Write-Host 'Compartilhe este código somente com o convidado, por um canal privado.'
    Write-Host $token
} else {
    $token = (Read-Host 'Código da sala').Trim()
    if ([Convert]::FromBase64String($token).Length -ne 32) { throw 'Código inválido.' }
}
$previous = $env:TINS_AVENUE_ROOM
try {
    $env:TINS_AVENUE_ROOM = $token
    $settings = @("-tins-$Role",'-tins-port',$Port,'-tins-bind',$localIP,'-tins-peer',$address.ToString(),'-logFile',"avenue-$Role.log")
    Start-Process -FilePath $game.FullName -WorkingDirectory $game.DirectoryName -ArgumentList $settings
} finally {
    $env:TINS_AVENUE_ROOM = $previous
    [Array]::Clear($bytes,0,$bytes.Length)
    $token=$null
}
