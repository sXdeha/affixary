# Validate updates from Exile Lens and Affixary copies on private folders only. Never invoke the production updater here.
param(
    [Parameter(Mandatory)] [string]$Release,
    [Parameter(Mandatory)] [string]$DesktopCopy,
    [Parameter(Mandatory)] [string]$InstalledCopy,
    [switch]$Rollback
)
$ErrorActionPreference='Stop'
$workspace=Split-Path $PSScriptRoot -Parent
if($Rollback){$previous=Get-Content -Raw "$workspace\Updater\previous.json"|ConvertFrom-Json}
$stamp="$workspace\work\stamp-$([guid]::NewGuid().ToString('N')).cs"
if($Rollback){& "$workspace\Updater\Stamp.ps1" -Out $stamp -Version $previous.version}else{& "$workspace\Updater\Stamp.ps1" -Out $stamp}
$to,$toLink='Affixary','Affixary.lnk'
$from,$fromLink=if(Test-Path -LiteralPath "$DesktopCopy\Affixary.exe"){$to,$toLink}else{'ExileLens','Exile Lens.lnk'}
$renames=$from -ne $to
function Get-Names([string]$brand){"$brand.Core.dll","$brand.dll","$brand.deps.json","$brand.runtimeconfig.json",'README.md','Setup.ps1',"$brand.exe"}
$before=Get-Names $from; $after=Get-Names $to
$base=New-Item -ItemType Directory -Path (Join-Path $workspace ("work\trial-"+[guid]::NewGuid().ToString('N')))
$payload=foreach($name in $after){"/resource:$(Join-Path $Release $name),payload.$name"}
# The way out of an installation is repaired too. A rollback leaves the one that is there, it works with either release.
if(!$Rollback){$payload+="/resource:$(Join-Path $Release 'Uninstall.cmd'),payload.Uninstall.cmd"}
$defines=if($Rollback){'/define:FIXTURE;ROLLBACK'}else{'/define:FIXTURE'}
$tool="$base\UpdateTest.exe"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" '/nologo' '/target:exe' $defines '/platform:x64' "/out:$tool" @payload $stamp "$workspace\Updater\Update.cs" "$workspace\Updater\Runtime.cs" '/codepage:65001'
if($LASTEXITCODE){throw 'Fixture build failed'}
$shell=New-Object -ComObject WScript.Shell
$runKey='Software\AffixaryTest-'+[guid]::NewGuid().ToString('N')

function New-Trial([string]$label){
    $root=New-Item -ItemType Directory -Path "$base\$label"
    foreach($part in 'Desktop','Local'){
        $dest="$root\$part\$from"; $source=if($part -eq 'Desktop'){$DesktopCopy}else{$InstalledCopy}
        New-Item -ItemType Directory -Path "$dest\Data\Private" -Force|Out-Null
        foreach($name in $before){Copy-Item -LiteralPath "$source\$name" -Destination $dest}
        Set-Content -Path "$dest\Data\profiles.json" -Value '{"Profiles":[{"Name":"Fixture","Set":"II","Gear":{}}]}'
        Set-Content -Path "$dest\Data\reviews-test.json" -Value 'existing record'
        Set-Content -Path "$dest\Data\Private\api-google.dat" -Value 'opaque key fixture'
        Set-Content -Path "$dest\Data\Private\pending-test-google.dat" -Value 'opaque queue fixture'
    }
    Set-Content "$root\Desktop\$from\portable.flag" 'x'
    Set-Content "$root\Local\$from\.lens-install" '1'
    Set-Content "$root\Local\$from\Uninstall.cmd" 'former way out'
    New-Item -ItemType Directory -Path "$root\Programs","$root\Pins"|Out-Null
    foreach($path in "$root\Desktop\$fromLink","$root\Programs\$fromLink","$root\Pins\Pinned.lnk"){
        $link=$shell.CreateShortcut($path);$link.TargetPath="$root\Local\$from\$from.exe";$link.Save()
    }
    $link=$shell.CreateShortcut("$root\Pins\Other.lnk");$link.TargetPath="$env:WINDIR\notepad.exe";$link.Save()
    "$root"
}
function Get-State([string]$root){(Get-ChildItem -LiteralPath $root -Recurse -File -Force|Sort-Object FullName|ForEach-Object{$_.FullName.Substring($root.Length)+' '+(Get-FileHash -LiteralPath $_.FullName).Hash}) -join "`n"}
function Assert-Done([string]$root,[string]$folder=$to){
    foreach($part in 'Desktop','Local'){
        $dest="$root\$part\$folder"
        foreach($name in $after){if((Get-FileHash "$dest\$name").Hash -ne (Get-FileHash "$Release\$name").Hash){throw "Payload $dest\$name"}}
        foreach($name in $before){if($after -notcontains $name -and (Test-Path -LiteralPath "$dest\$name")){throw "Former file left $name"}}
        if($part -eq 'Desktop'){if(Test-Path "$dest\Uninstall.cmd"){throw 'A portable copy has nothing to uninstall'}}
        elseif($Rollback){if((Get-Content "$dest\Uninstall.cmd") -ne 'former way out'){throw 'A rollback changed Uninstall.cmd'}}
        elseif((Get-FileHash "$dest\Uninstall.cmd").Hash -ne (Get-FileHash "$Release\Uninstall.cmd").Hash){throw 'The way out was not repaired'}
        if(Get-ChildItem -LiteralPath $dest -Force|Where-Object Name -match '\.(new|previous|pending)$'){throw 'Temporary files left'}
        if((Get-Content "$dest\Data\profiles.json") -notmatch '"Fixture"' -or (Get-Content "$dest\Data\reviews-test.json") -ne 'existing record' -or
           (Get-Content "$dest\Data\Private\api-google.dat") -ne 'opaque key fixture' -or (Get-Content "$dest\Data\Private\pending-test-google.dat") -ne 'opaque queue fixture'){throw 'Records changed'}
        if($folder -eq $to -and $renames -and (Test-Path -LiteralPath "$root\$part\$from")){throw 'Former folder left'}
    }
}

# 1. A locked program file late in the run restores both copies, names and folders included.
$root=New-Trial 'locked'; $state=Get-State $root
$lock=[IO.File]::Open("$root\Local\$from\$from.exe",'Open','Read','Read')
try{& $tool $root|Out-Null; if($LASTEXITCODE -ne 1){throw 'Expected replacement failure'}}finally{$lock.Dispose()}
if((Get-State $root) -ne $state){throw 'Locked file was not rolled back'}
"PASS Two-copy rollback on late file lock from $from"

# 2. The process ended between adding a new file and retiring the former one.
$root=New-Trial 'full'
[IO.File]::WriteAllText("$root\Local\$from\.lens-update.pending",'ExileLens program files')
Copy-Item -LiteralPath "$Release\$to.Core.dll" -Destination "$root\Local\$from"
if($renames){Remove-Item -LiteralPath "$root\Local\$from\$from.Core.dll"}
$key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($runKey)
try{
    $key.SetValue($from,"`"$root\Local\$from\$from.exe`" --tray"); $key.SetValue('Other','keep')
    foreach($i in 1,2){
        & $tool $root $runKey
        if($LASTEXITCODE){throw "Update $i failed"}
        Assert-Done $root
        foreach($path in "$root\Desktop\$toLink","$root\Programs\$toLink","$root\Pins\Pinned.lnk"){
            if($shell.CreateShortcut($path).TargetPath -ne "$root\Local\$to\$to.exe"){throw "Shortcut $path"}
        }
        if($renames -and ((Test-Path "$root\Desktop\$fromLink") -or (Test-Path "$root\Programs\$fromLink"))){throw 'Former shortcut left'}
        if($shell.CreateShortcut("$root\Pins\Other.lnk").TargetPath -ne "$env:WINDIR\notepad.exe"){throw 'Unrelated shortcut changed'}
        if($key.GetValue($to) -ne "`"$root\Local\$to\$to.exe`" --tray" -or ($renames -and $null -ne $key.GetValue($from)) -or $key.GetValue('Other') -ne 'keep'){throw 'Automatic start'}
        "PASS Two $from installations updated with profiles, history, private files, shortcuts and automatic start, run $i"
    }
}finally{$key.Dispose();[Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($runKey,$false)}

# 2b. The run ended while the mark was being written, before any program file changed. The same package has to finish it.
foreach($torn in '','ExileLens pro',"`0`0`0`0"){
    $root=New-Trial ('torn'+$torn.Length)
    foreach($part in 'Desktop','Local'){[IO.File]::WriteAllText("$root\$part\$from\.lens-update.pending",$torn)}
    $told=& $tool $root; if($LASTEXITCODE){throw "A torn mark of $($torn.Length) characters blocks the update: $told"}
    Assert-Done $root
}
'PASS An update that stopped at its mark is finished by the same package'
$root=New-Trial 'foreign'; [IO.File]::WriteAllText("$root\Local\$from\.lens-update.pending",'something else'); $state=Get-State $root
& $tool $root|Out-Null
if($LASTEXITCODE -ne 1 -or (Get-State $root) -ne $state){throw 'A foreign mark was replaced'}
'PASS A file that is not ours still stops the update'
# The disk is full at the mark. The former version has to stay usable, without a mark.
$root=New-Trial 'full disk'; $state=Get-State $root
$env:LENS_FIXTURE_FULL='1'
try{& $tool $root|Out-Null;$code=$LASTEXITCODE}finally{$env:LENS_FIXTURE_FULL=$null}
if($code -ne 1 -or (Get-State $root) -ne $state){throw 'A full disk left something behind'}
& $tool $root|Out-Null; if($LASTEXITCODE){throw 'The update after a full disk'}
Assert-Done $root
'PASS A full disk at the mark leaves the former version as it was'

# A program file that a scanner removed. The package carries it, so it is put back in both copies.
$root=New-Trial 'gap'
Remove-Item -LiteralPath "$root\Local\$from\$from.Core.dll","$root\Desktop\$from\Setup.ps1"
$told=& $tool $root; if($LASTEXITCODE){throw "A missing program file blocks the update: $told"}
Assert-Done $root
'PASS A missing program file is put back'

# 3. The new folder name is already taken.
if($renames){
$root=New-Trial 'taken'
foreach($part in 'Desktop','Local'){New-Item -ItemType Directory -Path "$root\$part\$to"|Out-Null;Set-Content "$root\$part\$to\mine.txt" 'user file'}
$state=Get-State $root
& $tool $root|Out-Null
if($LASTEXITCODE){throw 'Occupied folder stopped the update'}
Assert-Done $root $from
if((Get-Content "$root\Local\$to\mine.txt") -ne 'user file' -or $shell.CreateShortcut("$root\Programs\$toLink").TargetPath -ne "$root\Local\$from\$to.exe"){throw 'Occupied folder'}
'PASS Update keeps the former folder when the new name is taken'
}

# 4. A portable copy outside the usual places updates itself. A folder without a marker is never touched.
if(!$renames){
$root=New-Trial 'elsewhere'
$own="$root\Games\My Affixary"; New-Item -ItemType Directory -Path "$root\Games"|Out-Null
Copy-Item -LiteralPath "$root\Desktop\$from" -Destination $own -Recurse
$loose="$root\Games\Loose"; Copy-Item -LiteralPath $own -Destination $loose -Recurse; Remove-Item -LiteralPath "$loose\portable.flag"
$state=Get-State $loose
& $tool $root $runKey $own|Out-Null
if($LASTEXITCODE){throw 'Portable copy failed'}
Assert-Done $root
foreach($name in $after){if((Get-FileHash "$own\$name").Hash -ne (Get-FileHash "$Release\$name").Hash){throw "Portable copy $name"}}
if((Get-Content "$own\Data\reviews-test.json") -ne 'existing record'){throw 'Portable records changed'}
& $tool $root $runKey $loose|Out-Null
if((Get-State $loose) -ne $state){throw 'A folder without a marker was changed'}
'PASS A portable copy in another folder updates itself, an unmarked folder stays untouched'
}

# 5. Files from a later release are never replaced by this package.
$root=New-Trial 'newer'
$late="$root\Release.cs"; & "$workspace\Updater\Stamp.ps1" -Out $late -Version 1.99.0
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" '/nologo' '/target:library' "/out:$root\Late.dll" $late
Copy-Item -LiteralPath "$root\Late.dll" -Destination "$root\Local\$from\$from.Core.dll" -Force
$state=Get-State $root
& $tool $root|Out-Null
if($LASTEXITCODE -ne 1 -or (Get-State $root) -ne $state){throw 'A later release was replaced'}
'PASS A later release is never replaced'

$asset=if($Rollback){"$workspace\outputs\AffixaryRollback-$($previous.version).exe"}else{"$workspace\outputs\AffixaryUpdate.exe"}
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($asset))
$embedded=$assembly.GetManifestResourceNames()
if($embedded.Count -ne $(if($Rollback){7}else{8})){throw 'Missing payload'}
foreach($entry in $embedded){
    $handle=$assembly.GetManifestResourceStream($entry)
    try{if((Get-FileHash -InputStream $handle).Hash -ne (Get-FileHash -LiteralPath "$Release\$($entry.Substring(8))").Hash){throw $entry}}finally{$handle.Dispose()}
}
'PASS All embedded files match the release build'
