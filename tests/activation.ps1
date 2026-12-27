$ErrorActionPreference='Stop'
$script=Join-Path $PSScriptRoot '..\windows\Activate-Force.ps1'
if((& $script -ForceIP '192.0.2.70' -CheckOnly) -ne '--activate 192.0.2.70 --project-saved'){throw 'Activation arguments incorrect'}
foreach($bad in @('::1','host','1.2.3.4 x')){$refused=$false;try{& $script -ForceIP $bad -CheckOnly | Out-Null}catch{$refused=$true};if(-not $refused){throw "Address accepted: $bad"}}
Write-Output 'PASS: activation script arguments and address check; no SSH or MPC restart'
