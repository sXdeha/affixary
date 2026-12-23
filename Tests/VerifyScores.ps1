# Compare the actual two assemblies. Keep the workload synthetic and print only aggregate results.
param([Parameter(Mandatory)][string]$Baseline,[Parameter(Mandatory)][string]$Candidate)
$ErrorActionPreference='Stop'
$workspace=Split-Path $PSScriptRoot -Parent
$root=New-Item -ItemType Directory -Path (Join-Path $workspace ("work\parity-"+[guid]::NewGuid().ToString('N')))
$program=@'
using Lens;
using System.Text.Json;
using System.Globalization;
CultureInfo.CurrentCulture=new CultureInfo("tr-TR");
var samples=Directory.GetFiles(args[0],"*.txt").Order(StringComparer.Ordinal).Select(f=>Reader.Parse(File.ReadAllText(f))).ToArray();
int count=0;
using var output=File.CreateText(args[1]);
// The attack plans exist in every release. Newer plans have no older result to compare with.
foreach(string plan in Profile.Plans.Take(3))
foreach(string set in new[]{"I","II"})
foreach(int level in new[]{0,15,50})
foreach(string focus in new[]{"Auto","Savunma","Hasar","Hareket"}){
    var p=new Profile{Level=level,Set=set,Plan=plan,Focus=focus};
    foreach(var item in samples)
        foreach(var slot in Slots.For(item.Kind))
            if(Slots.Shared(slot)||Slots.Set(slot)==set)p.Record(slot,item);
    foreach(var item in samples){
        foreach(bool extra in new[]{false,true}){
            var candidate=Reader.Parse(item.Raw);
            if(extra){
                candidate.Stats["Mana leech %"]=4;
                candidate.Stats["Life leech %"]=2;
                candidate.Stats["Added Chaos"]=3;
                candidate.Stats["Lightning %"]=7;
            }
            foreach(var row in Compare.All(p,candidate)){
                output.WriteLine(JsonSerializer.Serialize(new {row.Slot,row.Fit,row.Previous,row.Verdict,row.Blocked,
                    row.Build.Score,row.Build.High,row.Build.Low,row.Build.Factors,row.Changes}));
                count++;
            }
        }
    }
}
if(count==0)throw new Exception("No comparisons");
Console.WriteLine(count);
'@
$project=@'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
  <ItemGroup><Reference Include="ExileLens.Core"><HintPath>ExileLens.Core.dll</HintPath></Reference></ItemGroup>
</Project>
'@
$i=0
foreach($inputFile in $Baseline,$Candidate){
    # The assembly was called ExileLens.Core before 1.9.0.
    $core=[IO.Path]::GetFileNameWithoutExtension($inputFile)
    $dir=New-Item -ItemType Directory -Path "$root\case$i"
    Copy-Item -LiteralPath $inputFile -Destination "$dir\$core.dll"
    Set-Content -LiteralPath "$dir\Parity.csproj" -Value $project.Replace('ExileLens.Core',$core) -Encoding utf8
    Set-Content -LiteralPath "$dir\Program.cs" -Value $program -Encoding utf8
    dotnet run -c Release --project "$dir\Parity.csproj" -- "$PSScriptRoot\Fixtures" "$root\$i.jsonl"
    if($LASTEXITCODE){throw "Cannot test $inputFile"}
    $i++
}
if((Get-FileHash "$root\0.jsonl").Hash -ne (Get-FileHash "$root\1.jsonl").Hash){throw 'Score parity mismatch'}
"PASS reference and release produce identical comparison outputs"

# Run the candidate twice more, this time explicitly selecting each UI, reply and numeric culture.
foreach($language in 'en','tr'){
    $langInit='CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("'+$language+'");Words.Apply(new State{UiLanguage="'+$language+'",ReplyLanguage="'+$language+'"});'
    $code=$program.Replace('CultureInfo.CurrentCulture=new CultureInfo("tr-TR");',$langInit)
    if($code -eq $program){throw 'No language initialization'}
    Set-Content -LiteralPath "$dir\Program.cs" -Value $code -Encoding utf8
    dotnet run -c Release --project "$dir\Parity.csproj" -- "$PSScriptRoot\Fixtures" "$root\$language.jsonl"
    if($LASTEXITCODE -or (Get-FileHash "$root\0.jsonl").Hash -ne (Get-FileHash "$root\$language.jsonl").Hash){throw "Parity failed for $language"}
    "PASS Decision parity in $language"
}
