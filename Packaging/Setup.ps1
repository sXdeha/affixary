param([switch]$Uninstall,[switch]$Check,[switch]$Turkish)
$inTurkish=[bool]$Turkish
function Select-LensText([string]$Local,[string]$English) {
    if ($inTurkish){return $Local}
    return $English
}
function Clear-LensRecords([string]$Data) {
    $resolved=[IO.Path]::GetFullPath($Data)
    if($resolved -ne (Join-Path $root 'Data')){throw 'Data'}
    $draft='(\.[0-9a-f]{32}\.tmp)?'
    $known=@{
        ''="^(autoask-status\.txt|profiles\.json(\.bak)?$draft|profiles\.before-\d+\.\d+\.\d+\.json$draft|reviews-[0-9a-f]{32}\.json(\.tmp|\.unfinished)?|wrong-verdicts\.json$draft)$"
        'Backups'="^profiles-(\d{4}-\d{2}-\d{2}|unreadable-[0-9A-F]{12})\.json$draft$"
        # The key of the AI service and the items that wait for it.
        'Private'="^(api|pending-[0-9a-f]{32})-[a-z]+\.dat(\.unreadable|$draft)$"
    }
    foreach($part in $known.Keys){
        $dir=if($part){Join-Path $resolved $part}else{$resolved}
        if(!(Test-Path -LiteralPath $dir -PathType Container)){continue}
        if((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw $dir}
        $pattern=$known[$part]
        foreach($file in (Get-ChildItem -LiteralPath $dir -File -Force)){
            if($file.Name -match $pattern -and !($file.Attributes -band [IO.FileAttributes]::ReparsePoint)){
                Remove-Item -LiteralPath $file.FullName
            }
        }
    }
}
$ErrorActionPreference = 'Stop'
$root = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Affixary'
# Exile Lens was the name before 1.9.0. An updated copy may still live in that folder.
$former = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'ExileLens'
$legacy = !(Test-Path -LiteralPath (Join-Path $root '.lens-install')) -and (Test-Path -LiteralPath (Join-Path $former '.lens-install'))
if ($Uninstall -and $legacy) { $root = $former }
$files = @('Affixary.exe','Affixary.dll','Affixary.Core.dll','Affixary.deps.json','Affixary.runtimeconfig.json','README.md','Setup.ps1','Uninstall.cmd')
$exe = Join-Path $root 'Affixary.exe'
if (!$Uninstall) {
    foreach ($name in $files) {
        if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $name) -PathType Leaf)) { throw (Select-LensText "$name eksik. Paketi tamamen çıkart." "Missing $name. Extract the whole package.") }
    }
    if (!(Test-Path -Path "$env:ProgramFiles\dotnet\shared\Microsoft.WindowsDesktop.App\10.*")) {
        throw (Select-LensText "Microsoft .NET 10 Desktop Runtime (x64) kurulmalı." "Install the x64 .NET 10 Desktop Runtime from Microsoft first.")
    }
}
if ($Check) { Write-Output (Select-LensText "Paket dosyaları ve Desktop Runtime doğrulandı." "Package files and desktop runtime verified."); return }
if (!$Uninstall -and $legacy) { throw (Select-LensText "Exile Lens kurulu. Affixary’ye geçmek için Update paketini kullan." "Exile Lens is installed. Use the Update package to move to Affixary.") }
if (Get-Process -Name Affixary,ExileLens -ErrorAction SilentlyContinue) { throw (Select-LensText "Önce sistem tepsisinden Affixary’yi kapat." "Exit Affixary from its tray menu before continuing.") }
$links = @((Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Affixary.lnk'), (Join-Path ([Environment]::GetFolderPath('Programs')) 'Affixary.lnk'))
$ws = New-Object -ComObject WScript.Shell
if (Test-Path -LiteralPath $root) {
    $entry=Get-Item -LiteralPath $root
    if (!$entry.PSIsContainer -or ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw (Select-LensText "Hedef güvenli değil." "Unsafe destination.")}
    if (!(Test-Path -LiteralPath (Join-Path $root '.lens-install')) -and (Get-ChildItem -LiteralPath $root -Force | Where-Object { $_.Name -ne 'Data' })) {throw (Select-LensText "Var olan klasör Affixary’ye ait değil." "Existing folder is not managed by Affixary.")}
}
if ($Uninstall) {
    if (!(Test-Path -LiteralPath (Join-Path $root '.lens-install'))) {throw (Select-LensText "Kurulum bulunamadı." "No managed installation.")}
    if ((Read-Host (Select-LensText "Affixary ve kısayolları kaldırılsın mı? Profiller korunur. Onay için YES yaz." "Remove Affixary and its shortcuts? Profiles will be kept. Type YES")) -ne 'YES') {return}
    foreach ($link in $links) {
        if ((Test-Path -LiteralPath $link) -and $ws.CreateShortcut($link).TargetPath -eq $exe) { Remove-Item -LiteralPath $link }
    }
    $run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    if ((Get-ItemProperty -LiteralPath $run -Name Affixary -ErrorAction SilentlyContinue).Affixary -eq ('"'+$exe+'" --tray')) { Remove-ItemProperty -LiteralPath $run -Name Affixary }
    foreach ($name in ($files + '.lens-install')) {
        $file=Join-Path $root $name
        if (Test-Path -LiteralPath $file -PathType Leaf) {Remove-Item -LiteralPath $file}
    }
    # Records kept by an earlier Exile Lens uninstall may still be in use from their own folder.
    foreach ($place in @($root,$former | Select-Object -Unique)) {
        if ($place -ne $root -and (Test-Path -LiteralPath (Join-Path $place '.lens-install'))) { continue }
        $root=$place
        $data=Join-Path $root 'Data'
        if (!(Test-Path -LiteralPath $data -PathType Container)) { continue }
        Write-Output $data
        $choice=Read-Host (Select-LensText 'Profilleri, ayarları, API anahtarlarını, geçmişi ve yedekleri KALICI olarak silmek için DELETE DATA yaz. Korumak için Enter' 'Type DELETE DATA to permanently erase profiles, settings, API keys, history and backups. Press Enter to keep them')
        if ($choice -ceq 'DELETE DATA') {
            Clear-LensRecords $data
            Write-Output (Select-LensText 'Bilinen kayıt dosyaları kaldırıldı.' 'Known record files removed.')
        } else { Write-Output (Select-LensText 'Kayıtlar korundu.' 'Records retained.') }
    }
} else {
    foreach ($link in $links) {
        if ((Test-Path -LiteralPath $link) -and $ws.CreateShortcut($link).TargetPath -ne $exe) { throw (Select-LensText "Kısayol zaten var. $link" "Shortcut already exists. $link") }
    }
    New-Item -Path $root -ItemType Directory -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $root '.lens-install') -Value (Get-Item -LiteralPath (Join-Path $PSScriptRoot 'Affixary.dll')).VersionInfo.ProductVersion.Split('+')[0]
    foreach ($name in $files) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $root $name) -Force }
    foreach ($link in $links) {
        $sc=$ws.CreateShortcut($link)
        $sc.TargetPath=$exe
        $sc.WorkingDirectory=$root
        $sc.IconLocation=$exe+',0'
        $sc.Save()
    }
    Write-Output (Select-LensText "Kurulum tamamlandı. Başlat menüsünden aç. $root" "Installed to $root. Open Affixary from Start.")
}
