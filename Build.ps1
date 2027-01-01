# Tests, compiles and packs the app. The packages are written to outputs as AffixarySetup.exe and AffixaryUpdate.exe.
# Only a release writes them with the number of the version as well, so a trial never replaces a package that players already have.
param([switch]$UI,[switch]$Archives,[switch]$Final)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    $env:DOTNET_NOLOGO='1'
    $ticket=[guid]::NewGuid().ToString('N')
    $stage=Join-Path $PSScriptRoot "work\release-$ticket"
    $out=Join-Path $PSScriptRoot 'outputs'
    $app=Join-Path $stage 'Affixary'
    New-Item -ItemType Directory -Path $app,$out -Force | Out-Null
    dotnet run --project Tests -c Release
    if ($LASTEXITCODE) { throw 'Core tests failed.' }
    if ($UI) {
        dotnet build Windows -c Release -p:VerifyUI=true
        if ($LASTEXITCODE) { throw 'UI build failed.' }
        $test=Start-Process -FilePath ".\Windows\bin\Release\net10.0-windows\Affixary.exe" -ArgumentList "--verify work\ui-$ticket" -WindowStyle Hidden -PassThru -Wait
        Get-Content -LiteralPath "work\ui-$ticket\verify.log"
        if ($test.ExitCode) {throw 'UI smoke tests failed.'}
    }
    dotnet publish Windows/Affixary.csproj -c Release -p:VerifyUI=false -p:DebugType=None -p:DebugSymbols=false --artifacts-path "$stage\artifacts" -o $app --no-self-contained
    if ($LASTEXITCODE) {throw 'Publish failed.'}
    & "$PSScriptRoot\scripts\Ahead.ps1" $app
    Copy-Item -Path 'Packaging\*' -Destination $app
    Copy-Item -LiteralPath README.md -Destination $app
    Set-Content -LiteralPath (Join-Path $app 'portable.flag') -Value 'Local profiles in Data'
    & (Join-Path $app 'Setup.ps1') -Check
    # Replaces existing copies with the signed-in user's permissions. The app downloads this same file when an update is accepted.
    $stamp=Join-Path $stage 'Release.cs'
    & "$PSScriptRoot\Updater\Stamp.ps1" -Out $stamp
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $payload=foreach($name in 'Affixary.Core.dll','Affixary.dll','Affixary.deps.json','Affixary.runtimeconfig.json','README.md','Setup.ps1','Affixary.exe'){
        "/resource:$(Join-Path $app $name),payload.$name"
    }
    $updater=Join-Path $stage 'AffixaryUpdate.exe'
    & $compiler '/nologo' '/target:winexe' '/optimize+' '/platform:x64' '/win32icon:Windows\lens.ico' "/out:$updater" @payload "/resource:$app\Uninstall.cmd,payload.Uninstall.cmd" $stamp 'Updater\Update.cs' 'Updater\Runtime.cs' '/codepage:65001'
    if ($LASTEXITCODE) {throw 'Updater build failed.'}
    & "$PSScriptRoot\Updater\CheckPaths.ps1" -Package $updater
    Copy-Item -LiteralPath $updater -Destination $out -Force
    $version=([xml](Get-Content -Raw Directory.Build.props)).Project.PropertyGroup.Version
    if($Final){Copy-Item -LiteralPath $updater -Destination (Join-Path $out "AffixaryUpdate-$version.exe") -Force}
    $setup=Join-Path $stage "AffixarySetup-$version.exe"
    & $compiler '/nologo' '/target:winexe' '/optimize+' '/platform:x64' '/codepage:65001' '/win32icon:Windows\lens.ico' "/out:$setup" @payload "/resource:$app\Uninstall.cmd,payload.Uninstall.cmd" $stamp 'Updater\Setup.cs' 'Updater\Runtime.cs'
    if ($LASTEXITCODE) {throw 'Setup build failed.'}
    & "$PSScriptRoot\Updater\CheckPaths.ps1" -Package $setup
    Copy-Item -LiteralPath $setup -Destination (Join-Path $out 'AffixarySetup.exe') -Force
    if($Final){Copy-Item -LiteralPath $setup -Destination $out -Force}
    if(!$Archives){Write-Output "Ready: $app";return}
    Compress-Archive -LiteralPath $app -DestinationPath (Join-Path $out "Affixary-$version-win-x64.zip") -Force
    Write-Output "Output: $out"
} finally { Pop-Location }
