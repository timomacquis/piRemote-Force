# Windows cannot start a program stored in WSL: from \\wsl.localhost, give -TestDir a folder on a Windows drive.
param([string]$TestDir)
$ErrorActionPreference='Stop'
$out=Join-Path $PSScriptRoot '..\build\windows'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /optimize+ /codepage:65001 /platform:anycpu /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll (('/win32manifest:')+(Join-Path $PSScriptRoot 'app.manifest')) (('/win32icon:')+(Join-Path $PSScriptRoot 'piRemote.ico')) (('/out:')+(Join-Path $out 'πRemote.exe')) (('/resource:')+(Join-Path $PSScriptRoot 'fonts\titillium.ttf')+',titillium.ttf') (('/resource:')+(Join-Path $PSScriptRoot 'fonts\titillium_semi.ttf')+',titillium_semi.ttf') (Join-Path $PSScriptRoot 'PiRemote.cs') (Join-Path $PSScriptRoot 'Connection.cs') (Join-Path $PSScriptRoot 'Theme.cs')
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
foreach($f in @('πRemote.exe.config','piRemote.ico','Activate-Force.ps1')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f) -Destination (Join-Path $out $f) -Force}
[IO.File]::WriteAllText((Join-Path $out 'Force-IP.txt'),'', [Text.UTF8Encoding]::new($false))
$run=$out
if($TestDir){New-Item -ItemType Directory -Path $TestDir -Force | Out-Null;Copy-Item -Path (Join-Path $out '*') -Destination $TestDir -Force;$run=$TestDir}
& (Join-Path $run 'πRemote.exe') --selftest | Out-Null
if($LASTEXITCODE -ne 0){throw 'Application self-test failed'}
$inputs=[ordered]@{}
Get-ChildItem -LiteralPath $PSScriptRoot -File | Where-Object {$_.Extension -in @('.cs','.ps1','.config','.ico','.manifest')} | Sort-Object Name | ForEach-Object {$inputs[$_.Name]=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}
$receipt=[ordered]@{version='0.2.0';target='Windows 10/11, .NET Framework 4.8';exe_sha256=(Get-FileHash -LiteralPath (Join-Path $out 'πRemote.exe') -Algorithm SHA256).Hash.ToLowerInvariant();inputs=$inputs;selftest='passed';device_tested=$false}
$receipt | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $out 'BUILD.json') -Encoding UTF8
