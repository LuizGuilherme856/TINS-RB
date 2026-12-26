# Read a copy of a playtest save. Output contains no player identifier.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Save)
$ErrorActionPreference='Stop'
$profile=Get-Content -LiteralPath $Save -Encoding UTF8 -Raw | ConvertFrom-Json
if (!$profile.logbook) { throw 'This version of the save has no campaign journal.' }
$goals=[ordered]@{
  'Tutorial'=@('^velaria/0$',5,10)
  'Dumont 14b'=@('^velaria/[1-3]$',15,25)
  'Kepler 33b'=@('^nivora/[0-4]$',25,35)
  'Kartsch 94a'=@('^marevia/[0-4]$',30,40)
  'Lutz 45'=@('^asterim/[0-4]$',30,40)
  'Planck 21'=@('^dorsalia/[0-4]$',35,45)
  'Lattes 47'=@('^varkora/[0-4]$',40,50)
  'Sun'=@('^sun/0$',10,15)
}
foreach($name in $goals.Keys){
    $rule=$goals[$name]
    $runs=@($profile.logbook.missions | Where-Object { $_.key -match $rule[0] })
    $minutes=[math]::Round(($runs | Measure-Object -Property duration -Sum).Sum/60,1)
    [PSCustomObject]@{
        Segment=$name; Minutes=$minutes; Target="$($rule[1])-$($rule[2])"
        Attempts=[int]($runs | Measure-Object -Property attempts -Sum).Sum
        Wins=[int]($runs | Measure-Object -Property wins -Sum).Sum
    }
}
[PSCustomObject]@{Segment='Ship, all cycles';Minutes=[math]::Round($profile.logbook.aboard/60,1);Target='30-60';Attempts=$null;Wins=$null}
