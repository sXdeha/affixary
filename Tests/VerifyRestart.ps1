# One press on Update from the closing app to the new one, on private folders and with an invented program.
# The invented program notes how it was started. No installed copy, shortcut or registry value is touched.
$ErrorActionPreference='Stop'
$workspace=Split-Path $PSScriptRoot -Parent
$base=(New-Item -ItemType Directory -Path "$workspace\work\restart-$([guid]::NewGuid().ToString('N'))").FullName
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$names='Affixary.Core.dll','Affixary.dll','Affixary.deps.json','Affixary.runtimeconfig.json','README.md','Setup.ps1','Affixary.exe'
Set-Content "$base\App.cs" 'static class App{static void Main(string[] a){var dir=System.AppDomain.CurrentDomain.BaseDirectory;System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"started.txt"),System.Diagnostics.FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(dir,"Affixary.exe")).FileVersion+" "+string.Join(" ",a));}}'
$version=([xml](Get-Content -Raw "$workspace\Directory.Build.props")).Project.PropertyGroup.Version
function New-Program([string]$dir,[string]$number){
    New-Item -ItemType Directory $dir -Force|Out-Null
    & "$workspace\Updater\Stamp.ps1" -Out "$base\$number.cs" -Version $number
    & $csc /nologo /target:winexe "/out:$dir\Affixary.exe" "$base\App.cs" "$base\$number.cs"
    foreach($name in 'Affixary.dll','Affixary.Core.dll'){& $csc /nologo /target:library "/out:$dir\$name" "$base\$number.cs"}
    foreach($name in $names){if(!(Test-Path "$dir\$name")){Set-Content "$dir\$name" "$name $number"}}
}
New-Program "$base\old" '1.0.0'; New-Program "$base\new" $version
& "$workspace\Updater\Stamp.ps1" -Out "$base\Release.cs"
$payload=foreach($name in $names){"/resource:$base\new\$name,payload.$name"}
& $csc /nologo /target:winexe /define:REHEARSAL /platform:x64 /codepage:65001 "/out:$base\Package.exe" @payload "$base\Release.cs" "$workspace\Updater\Update.cs" "$workspace\Updater\Runtime.cs"
if($LASTEXITCODE){throw 'Rehearsal build failed'}
function New-Home([string]$label){
    $root="$base\$label"; $dir="$root\Games\My Affixary"
    New-Item -ItemType Directory "$dir\Data","$root\Local","$root\DesktopDirectory","$root\Programs","$root\ApplicationData" -Force|Out-Null
    Copy-Item "$base\old\*" $dir; Set-Content "$dir\portable.flag" 'x'; Set-Content "$dir\Data\profiles.json" 'mine'
    $root,$dir
}
function Start-Package([string]$root,[string]$dir){
    $info=New-Object Diagnostics.ProcessStartInfo "$base\Package.exe","--from `"$dir`""
    $info.UseShellExecute=$false; $info.EnvironmentVariables['AFFIXARY_REHEARSAL']=$root
    [Diagnostics.Process]::Start($info)
}
function Wait-Text([string]$path){for($i=0;$i -lt 60 -and !(Test-Path $path);$i++){Start-Sleep -Milliseconds 100}; Start-Sleep -Milliseconds 100; if(Test-Path $path){Get-Content -Raw $path}}

# The app is still closing, and a scanner holds a file a little longer.
$root,$dir=New-Home 'closing'
$gate=New-Object Threading.Mutex $true,'Local\AffixaryRehearsal'
$hold=[IO.File]::Open("$dir\Affixary.dll",'Open','Read','Read')
$run=Start-Package $root $dir
Start-Sleep -Milliseconds 900
if($run.HasExited -or (Get-Item "$dir\Affixary.exe").VersionInfo.FileVersion -ne '1.0.0.0'){throw 'The package did not wait for the app'}
$gate.ReleaseMutex();$gate.Dispose(); Start-Sleep -Milliseconds 1000; $hold.Dispose()
if(!$run.WaitForExit(15000) -or $run.ExitCode){throw "Package exit $($run.ExitCode)"}
$told=Wait-Text "$dir\started.txt"
if("$told".Trim() -ne "$version.0 --updated"){throw "Started: $told"}
foreach($name in $names){if((Get-FileHash "$dir\$name").Hash -ne (Get-FileHash "$base\new\$name").Hash){throw $name}}
if((Get-Content "$dir\Data\profiles.json") -ne 'mine' -or (Test-Path "$root\told.txt") -or (Get-ChildItem $dir -Force|Where-Object Name -match '\.(new|previous|pending)$')){throw 'Leftovers'}
'PASS The package waits for the app, replaces it, keeps the data and starts the new version'

# A file that never becomes free. The old version comes back and says why.
$root,$dir=New-Home 'locked'
$hold=[IO.File]::Open("$dir\Affixary.dll",'Open','Read','Read')
try{$run=Start-Package $root $dir; if(!$run.WaitForExit(20000)){throw 'No end'}}finally{$hold.Dispose()}
$told=Wait-Text "$dir\started.txt"
if($run.ExitCode -ne 1 -or "$told".Trim() -ne '1.0.0.0' -or !(Test-Path "$root\told.txt")){throw "Locked: $($run.ExitCode) $told"}
foreach($name in $names){if((Get-FileHash "$dir\$name").Hash -ne (Get-FileHash "$base\old\$name").Hash){throw $name}}
'PASS A failed update restores the old version, explains it and opens it again'
