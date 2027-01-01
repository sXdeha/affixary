# Compiles the code of the app ahead of time, so a player waits less for the first window.
#
#   .\scripts\Ahead.ps1 <folder with Affixary.dll and Affixary.Core.dll>
#
# It needs crossgen2, the compiler that Microsoft uses for .NET itself. Unpack the package microsoft.netcore.app.crossgen2.win-x64
# from nuget.org into work\tools\crossgen2-<version>\files. Without it the files stay as they are and the app only opens a little later.
# The plain code stays inside the files too. A .NET that cannot use what was made here compiles it on the spot, as it always did.
param([Parameter(Mandatory,Position=0)][string]$Folder,[switch]$Required)
$ErrorActionPreference='Stop'
$Folder=(Resolve-Path -LiteralPath $Folder).ProviderPath.TrimEnd('\')
$tools=Join-Path (Split-Path $PSScriptRoot) 'work\tools'
$tool=Get-ChildItem "$tools\crossgen2-*\files\tools\crossgen2.exe" -ErrorAction SilentlyContinue|Sort-Object LastWriteTime|Select-Object -Last 1
if(!$tool){
    $text='Not compiled ahead of time, crossgen2 is missing. scripts\Ahead.ps1 tells where it belongs.'
    if($Required){throw $text}
    Write-Host $text -ForegroundColor Yellow;return
}
# What it writes reaches players, so it has to be the file that Microsoft signed.
$seal=Get-AuthenticodeSignature -LiteralPath $tool.FullName
if($seal.Status -ne 'Valid' -or $seal.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation'){throw "$($tool.FullName) does not carry a valid signature of Microsoft."}
# The newest .NET of the right kind on this computer. The result also runs on every other version with the same first number.
$wanted=(Get-Content -Raw -LiteralPath "$Folder\Affixary.runtimeconfig.json"|ConvertFrom-Json).runtimeOptions.frameworks|Where-Object name -eq 'Microsoft.WindowsDesktop.App'
$major=([version]$wanted.version).Major
$net=dotnet --list-runtimes|ForEach-Object{
    if($_ -match "^Microsoft\.WindowsDesktop\.App ($major\.\d+\.\d+) \[(.+)\\Microsoft\.WindowsDesktop\.App\]$"){[pscustomobject]@{Version=[version]$Matches[1];Shared=$Matches[2]}}
}|Where-Object{Test-Path "$($_.Shared)\Microsoft.NETCore.App\$($_.Version)"}|Sort-Object Version|Select-Object -Last 1
if(!$net){throw ".NET $major for Windows was not found."}
$new="$Folder-ahead"
if(Test-Path -LiteralPath $new){throw "$new is left from a run that was stopped. Look at it and remove it."}
New-Item -ItemType Directory -Path $new|Out-Null
try{
    foreach($name in 'Affixary.Core.dll','Affixary.dll'){
        $log=& $tool.FullName "$Folder\$name" -o "$new\$name" -r "$($net.Shared)\Microsoft.NETCore.App\$($net.Version)\*.dll" `
            -r "$($net.Shared)\Microsoft.WindowsDesktop.App\$($net.Version)\*.dll" -r "$Folder\Affixary.Core.dll" --targetos windows --targetarch x64 -O
        if($LASTEXITCODE){throw "$name could not be compiled ahead of time.`n$(($log|Select-Object -Last 5) -join "`n")"}
        $was=[Reflection.AssemblyName]::GetAssemblyName("$Folder\$name").FullName;$is=[Reflection.AssemblyName]::GetAssemblyName("$new\$name").FullName
        if($was -ne $is -or (Get-Item "$new\$name").Length -le (Get-Item "$Folder\$name").Length){throw "$name came out wrong."}
    }
    # Both or none, a folder never holds one new and one old file because a compilation failed.
    Copy-Item "$new\*.dll" -Destination $Folder -Force
}finally{Remove-Item -LiteralPath $new -Recurse -Force}
Write-Host "Compiled ahead of time with crossgen2 for .NET $($net.Version)."
