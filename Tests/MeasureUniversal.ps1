# Measure the actual draft builders from the two production assemblies. Synthetic data only.
param([Parameter(Mandatory)][string]$Baseline,[Parameter(Mandatory)][string]$Candidate)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$run=New-Item -ItemType Directory -Path "$root\work\measure-draft-$([guid]::NewGuid().ToString('N'))"
$program=@'
using System.Diagnostics;
using System.Globalization;
using Lens;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
var cases=new[]{"SoulStinger","MorbidWhorl","WrathCoat","LoathPalm","StormCore"}.Select(x=>Reader.Parse(File.ReadAllText(Path.Combine(args[0],x+".txt")))).ToArray();
var s=new State{ChatMode=true,UiLanguage="tr",ReplyLanguage="tr"};
Words.Apply(s);
var p=s.Active;
p.Level=52;
p.Record("Main I",cases[0]);
p.Record("Body",cases[2]);
p.Record("Gloves",cases[3]);
var hash=ReviewLog.BuildKey(p);
string Compose(Item i){
#if UNIVERSAL
    return new UniversalRequest(p,s,"",[i],snapshot:hash).Prompt;
#else
    return ChatDraft.Compose(p,i);
#endif
}
for(int i=0;i<3000;i++)Compose(cases[i%5]);
Thread.Sleep(1200);
var sample=new double[5000];
long len=0;
long start=GC.GetAllocatedBytesForCurrentThread();
for(int i=0;i<sample.Length;i++){
    long t=Stopwatch.GetTimestamp();
    var result=Compose(cases[i%5]);
    sample[i]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
    len+=result.Length;
}
long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
Array.Sort(sample);
Console.WriteLine($"version={typeof(Item).Assembly.GetName().Version} p50Ms={sample[2499]:F4} p95Ms={sample[4749]:F4} chars={len/5000d:F1} KiB={allocated/5120000d:F2}");
'@
foreach($ref in 'old','current'){
    $dir=New-Item -ItemType Directory -Path "$run\$ref"
    $core=if($ref -eq 'old'){$Baseline}else{$Candidate}
    $version=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $core).Path).Version
    $flag=if($version -ge [version]'1.2.0.0'){'UNIVERSAL'}else{'REFERENCE'}
    $name=[IO.Path]::GetFileNameWithoutExtension($core)
    Copy-Item -LiteralPath $core -Destination "$dir\$name.dll"
    @"
<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><DefineConstants>$flag</DefineConstants></PropertyGroup>
<ItemGroup><Reference Include="$name"><HintPath>$name.dll</HintPath></Reference></ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$dir\Measure.csproj" -Encoding UTF8
    Set-Content -LiteralPath "$dir\Program.cs" -Value $program -Encoding UTF8
    dotnet run -c Release --project "$dir\Measure.csproj" -- "$PSScriptRoot\Fixtures"
    if($LASTEXITCODE){throw 'Draft measurement failed'}
}
