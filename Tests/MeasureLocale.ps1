# Offline Release microbenchmark. No app profile, user input or model calls.
param([Parameter(Mandatory)][string]$Core)
$ErrorActionPreference='Stop'
$workspace=Split-Path $PSScriptRoot -Parent
$dir=New-Item -ItemType Directory -Path "$workspace\work\words-$([guid]::NewGuid().ToString('N'))"
Copy-Item -LiteralPath $Core -Destination "$dir\Affixary.Core.dll"
@"
<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><Reference Include="Affixary.Core"><HintPath>Affixary.Core.dll</HintPath></Reference></ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$dir\Words.csproj" -Encoding UTF8
@"
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Lens;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
const int n=1000000;
[MethodImpl(MethodImplOptions.NoInlining)]
static int ReadWords()=>Words.Settings.Length+Words.Profile.Length+Words.Diagnostics.Length+Words.Ready.Length;
[MethodImpl(MethodImplOptions.NoInlining)]
static int ReadPlain()=>("Settings".Length+"Profile".Length+"Diagnostics".Length+"Ready".Length);
foreach(string code in new[]{"tr","en"}){
    Words.Apply(new State{UiLanguage=code,ReplyLanguage=code});
    foreach(var (label,read) in new (string,Func<int>)[]{("literal",ReadPlain),("catalog",ReadWords)}){
        long guard=0;
        var times=new double[9];
        for(int i=0;i<n;i++)guard+=read();
        long alloc=GC.GetAllocatedBytesForCurrentThread();
        for(int round=0;round<times.Length;round++){
            long start=Stopwatch.GetTimestamp();
            for(int i=0;i<n;i++)guard+=read();
            times[round]=Stopwatch.GetElapsedTime(start).TotalNanoseconds/n;
        }
        long bytes=GC.GetAllocatedBytesForCurrentThread()-alloc;
        Array.Sort(times);
        Console.WriteLine("{0} {1} nsPerFour={2:F3} bytes={3} checksum={4}",code,label,times[4],bytes,guard);
    }
}
"@ | Set-Content -LiteralPath "$dir\Program.cs" -Encoding UTF8
dotnet run -c Release --project "$dir\Words.csproj"
if($LASTEXITCODE){throw 'Language benchmark failed'}
