# Writes the version of a package into one generated source file, so releases never edit code.
param([Parameter(Mandatory)][string]$Out,[string]$Version,[string]$Newest)
$ErrorActionPreference='Stop'
$current=([xml](Get-Content -Raw (Join-Path (Split-Path $PSScriptRoot -Parent) 'Directory.Build.props'))).Project.PropertyGroup.Version
if(!$Version){$Version=$current}
if(!$Newest){$Newest=$current}
foreach($text in $Version,$Newest){if($text -notmatch '^\d+\.\d+\.\d+$'){throw "Version $text"}}
[IO.File]::WriteAllText($Out,@"
[assembly:System.Reflection.AssemblyVersion("$Version.0")]
[assembly:System.Reflection.AssemblyFileVersion("$Version.0")]
internal static class Release {
    public const string Version="$Version";
    // The newest installed files this package may replace.
    public static readonly System.Version Newest=new System.Version("$Newest");
}
"@)
