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
# A reinstall stopped between two files. The mark comes last, so the folder has none and only this package can finish it.
New-Item "$root\Stopped\Data" -ItemType Directory -Force|Out-Null
Set-Content "$root\Stopped\Data\profiles.json" 'fixture'
foreach($name in $names[0..2]){Copy-Item -LiteralPath "$Release\$name" -Destination "$root\Stopped"}
$told=& "$root\Trial.exe" "$root\Stopped"
if($LASTEXITCODE -or !(Test-Path -LiteralPath "$root\Stopped\.lens-install") -or (Get-Content "$root\Stopped\Data\profiles.json") -ne 'fixture'){throw "Stopped reinstall: $told"}
foreach($name in $names){if((Get-FileHash "$root\Stopped\$name").Hash -ne (Get-FileHash "$Release\$name").Hash){throw $name}}
# The same with every file there, one of them held by another program. Nothing may be lost, so the next run can finish.
New-Item "$root\Held\Data" -ItemType Directory -Force|Out-Null
foreach($name in $names){Copy-Item -LiteralPath "$Release\$name" -Destination "$root\Held"}
foreach($name in 'Affixary.exe','README.md','Affixary.Core.dll'){
    $lock=[IO.File]::Open("$root\Held\$name",'Open','Read','None')
    try{$told=& "$root\Trial.exe" "$root\Held"}finally{$lock.Dispose()}
    if($LASTEXITCODE -ne 1){throw "Setup did not notice that $name is held"}
    foreach($n in $names){if(!(Test-Path "$root\Held\$n") -or (Get-FileHash "$root\Held\$n").Hash -ne (Get-FileHash "$Release\$n").Hash){throw "Setup lost $n while $name was held"}}
}
$told=& "$root\Trial.exe" "$root\Held"
if($LASTEXITCODE -or !(Test-Path -LiteralPath "$root\Held\.lens-install")){throw "Held reinstall: $told"}
if(Get-ChildItem -LiteralPath $root -Directory|Where-Object Name -match '\.stage-'){throw 'Setup left a folder behind'}
# A folder of somebody else, also when a file in it has the name of ours.
New-Item "$root\Foreign" -ItemType Directory|Out-Null
Set-Content "$root\Foreign\Affixary.Core.dll" 'not ours'
$reject=& "$root\Trial.exe" "$root\Foreign"
if($LASTEXITCODE -ne 1 -or (Get-Content "$root\Foreign\Affixary.Core.dll") -ne 'not ours'){throw 'Setup wrote into a foreign folder'}
'PASS Setup finishes a reinstall that stopped and leaves a foreign folder alone'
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
    # What DELETE DATA promises: the key, the waiting items, the reported verdicts and what an interruption left.
    $private=New-Item -Path "$root\Data\Private" -ItemType Directory
    $id='0123456789abcdef0123456789abcdef'
    $known="$private\api-google.dat","$private\api-google.dat.$id.tmp","$private\pending-$id-google.dat","$private\pending-$id-google.dat.unreadable","$root\Data\wrong-verdicts.json","$root\Data\reviews-$id.json.unfinished","$root\Data\profiles.json.$id.tmp"
    $kept="$private\mine.dat","$root\Data\reviews.json","$root\Data\wrong-verdicts.txt"
    foreach($path in $known+$kept){Set-Content -LiteralPath $path -Value 'fixture'}
    Clear-LensRecords "$root\Data"
    if($known|Where-Object{Test-Path -LiteralPath $_}){throw "Records left: $($known|Where-Object{Test-Path -LiteralPath $_})"}
    if($kept|Where-Object{!(Test-Path -LiteralPath $_)}){throw 'A file of the player was deleted'}
    'PASS Record deletion also removes keys, waiting items and reported verdicts'
}
# Windows refuses script files by default. An invented script stands in for Setup.ps1, nothing is uninstalled here.
$stub=New-Item "$testRoot\Stub" -ItemType Directory
Copy-Item -LiteralPath "$Release\Uninstall.cmd","$Release\Install.cmd" -Destination $stub
Set-Content "$stub\Setup.ps1" 'param([switch]$Uninstall) Set-Content "$PSScriptRoot\ran-$Uninstall.txt" x; if($Uninstall){Remove-Item "$PSScriptRoot\Uninstall.cmd"}'
$before=$env:PSExecutionPolicyPreference
try{
    $env:PSExecutionPolicyPreference='Restricted'
    foreach($name in 'Install.cmd','Uninstall.cmd'){cmd /c "`"$stub\$name`" <nul"|Out-Null}
}finally{$env:PSExecutionPolicyPreference=$before}
if(!(Test-Path "$stub\ran-True.txt") -or !(Test-Path "$stub\ran-False.txt")){throw 'The scripts do not start where Windows refuses script files'}
'PASS Install and Uninstall start where Windows refuses script files'
