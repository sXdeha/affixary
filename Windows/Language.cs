using System.Text.Json;

namespace Lens;

// Display only. Never translate clipboard tokens, slot IDs or comparison logic.
internal static class Language
{
    static readonly Dictionary<string,string> Terms=Read();
    static Dictionary<string,string> Read(){
        string path=Path.Combine(AppContext.BaseDirectory,"ui.json");
        try{
            if(File.Exists(path)&&new FileInfo(path).Length<=131072)
                return JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path))??new();
        }catch(Exception ex) when(ex is JsonException or IOException or UnauthorizedAccessException){ }
        return new();
    }
    public static string Text(string original)=>Terms.GetValueOrDefault(original)??original;
}
