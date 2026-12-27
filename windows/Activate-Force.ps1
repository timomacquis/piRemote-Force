param(
    [Parameter(Mandatory=$true)][string]$ForceIP,
    [switch]$ProjectSaved,
    [switch]$CheckOnly
)
$ErrorActionPreference='Stop'
$ip=$null
if(-not [Net.IPAddress]::TryParse($ForceIP,[ref]$ip) -or $ip.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork){throw 'Invalid Force IPv4 address.'}
$app=Join-Path $PSScriptRoot ([char]0x3C0+'Remote.exe')
$arguments=@('--activate',$ip.ToString(),'--project-saved')
if($CheckOnly){Write-Output ($arguments -join ' ');return}
if(-not (Test-Path -LiteralPath $app)){throw 'The application is missing beside Activate-Force.ps1.'}
if(-not $ProjectSaved){
    $answer=Read-Host 'Activation restarts MPC. Save your project first. Type YES to continue'
    if($answer -cne 'YES'){Write-Host 'Cancelled.';exit 2}
}
& $app @arguments | Out-Null
if($LASTEXITCODE -ne 0){throw 'piRemote activation failed. Connect once with the application, then see INSTALL.md.'}
