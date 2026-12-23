param([Parameter(Mandatory)][string]$Release)
$ErrorActionPreference='Stop'
$workspace=Split-Path $PSScriptRoot -Parent
$version=([xml](Get-Content -Raw "$workspace\Directory.Build.props")).Project.PropertyGroup.Version
$root=New-Item -ItemType Directory -Path "$workspace\work\setup-$([guid]::NewGuid().ToString('N'))"
$names='Affixary.Core.dll','Affixary.dll','Affixary.deps.json','Affixary.runtimeconfig.json','README.md','Setup.ps1','Uninstall.cmd','Affixary.exe'
$payload=foreach($name in $names){"/resource:$(Join-Path $Release $name),payload.$name"}
$package=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$workspace\outputs\AffixarySetup-$version.exe"))
if($package.GetManifestResourceNames().Count -ne 8){throw 'Unexpected payload'}
foreach($name in $names){
    $handle=$package.GetManifestResourceStream("payload.$name")
    try{if((Get-FileHash -InputStream $handle).Hash -ne (Get-FileHash "$Release\$name").Hash){throw $name}}
    finally{$handle.Dispose()}
}
& "$workspace\Updater\Stamp.ps1" -Out "$root\Release.cs"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" '/nologo' '/target:exe' '/define:FIXTURE' '/platform:x64' '/codepage:65001' "/out:$root\Trial.exe" @payload "$root\Release.cs" "$workspace\Updater\Setup.cs" "$workspace\Updater\Runtime.cs"
if($LASTEXITCODE){throw 'Could not compile setup test'}
$dest="$root\New installation"
$missing=& "$root\Trial.exe" $dest "$root\EmptyRuntime"
if($LASTEXITCODE -ne 1 -or ($missing -join ' ') -notmatch 'Desktop Runtime' -or (Test-Path -LiteralPath $dest)){throw 'Runtime requirement'}
& "$root\Trial.exe" $dest
if($LASTEXITCODE -or !(Test-Path -LiteralPath "$dest\.lens-install") -or (Test-Path -LiteralPath "$dest\Data")){throw 'Fresh setup'}
foreach($name in $names){if((Get-FileHash "$dest\$name").Hash -ne (Get-FileHash "$Release\$name").Hash){throw $name}}
$reject=& "$root\Trial.exe" $dest
if($LASTEXITCODE -ne 1){throw 'Setup overwrote an installation'}
New-Item "$root\Retained\Data" -ItemType Directory -Force|Out-Null
Set-Content "$root\Retained\Data\profiles.json" 'fixture'
& "$root\Trial.exe" "$root\Retained"
if($LASTEXITCODE -or (Get-Content "$root\Retained\Data\profiles.json") -ne 'fixture'){throw 'Reinstall failed'}
New-Item "$root\Legacy\ExileLens" -ItemType Directory -Force|Out-Null
Set-Content "$root\Legacy\ExileLens\.lens-install" '1.8.10'
$reject=& "$root\Trial.exe" "$root\Legacy\Affixary"
if($LASTEXITCODE -ne 1 -or (Test-Path "$root\Legacy\Affixary")){throw 'Setup ignored an Exile Lens installation'}
'PASS Setup sends an existing Exile Lens installation to the Update package'
'PASS Setup payload, missing runtime, clean install, existing install refusal and retained Data'

$testRoot=$root.FullName
& {
    # Import only the checked helper. No real links, registry or user profile actions.
    . "$Release\Setup.ps1" -Check
    $root=Join-Path $testRoot 'Retained'
    New-Item -Path "$root\Data\Backups" -ItemType Directory | Out-Null
    Set-Content -LiteralPath "$root\Data\other.txt" -Value 'unrelated'
    Set-Content -LiteralPath "$root\Data\Backups\profiles-2026-01-01.json" -Value 'fixture'
    Clear-LensRecords "$root\Data"
    if((Test-Path "$root\Data\profiles.json") -or (Test-Path "$root\Data\Backups\profiles-2026-01-01.json") -or !(Test-Path "$root\Data\other.txt")){throw 'Scoped deletion failed'}
    'PASS Optional record deletion scoped to known temporary records'
}
