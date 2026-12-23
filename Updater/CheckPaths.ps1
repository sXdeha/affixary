param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference='Stop'
$bytes=[IO.File]::ReadAllBytes($Package)
foreach($value in @([Text.Encoding]::UTF8.GetString($bytes),[Text.Encoding]::Unicode.GetString($bytes),[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1))){
    foreach($path in @($HOME,'\Users\','/Users/')){
        if($path -and $value.IndexOf($path,[StringComparison]::OrdinalIgnoreCase) -ge 0){throw 'Local build path in release package'}
    }
}
