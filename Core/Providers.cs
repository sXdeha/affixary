using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lens;

// The endpoint, authentication scheme, envelope and response reader belong to the adapter.
// No endpoint, HTTP headers or secret can be supplied by item text, a model or a profile.
public abstract class Provider(string id,string label,string home,string keys,string pricing,string models){
    public string KeysUrl=>keys;
    public string PriceUrl=>pricing;
    public string ModelsUrl=>models;
    protected abstract void Authorize(HttpRequestMessage r,string key);
    protected abstract IEnumerable<string> Models(JsonElement root);
    static ApiError HttpError(HttpStatusCode code)=>code switch{
        HttpStatusCode.Unauthorized=>ApiError.Key,
        // The key was read. Its project or account may not use the service, for example without the free quota.
        HttpStatusCode.Forbidden=>ApiError.Access,
        HttpStatusCode.TooManyRequests=>ApiError.Limit,
        HttpStatusCode.BadRequest or HttpStatusCode.NotFound=>ApiError.Configuration,
        // 529 is how Claude says that it is overloaded. After any other code nobody knows whether the request was answered.
        HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout or (HttpStatusCode)529=>ApiError.Busy,
        _=>ApiError.Uncertain};
    static readonly string[] OtherTypes=["audio","live","vision-only","image","tts","transcribe","realtime","embedding","search","robotics","computer-use","deep-research","moderation","video","music","codex","agent","lyria","nano-banana"];
    // Explicit list action only. No prompt, user data, generation or retry.
    public async Task<ModelList> ListModels(HttpClient client,string key,CancellationToken token){
        if(!KeyOk(key))return new(ApiError.Key,[]);
        try{
            using var r=new HttpRequestMessage(HttpMethod.Get,models);
            Authorize(r,key);
            using var response=await client.SendAsync(r,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            // This request holds nothing but the key, and Google answers a wrong one with 400.
            if(!response.IsSuccessStatusCode)return new(response.StatusCode==HttpStatusCode.BadRequest?ApiError.Key:HttpError(response.StatusCode),[]);
            await response.Content.LoadIntoBufferAsync(1048576,token).ConfigureAwait(false);
            using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
            var options=Models(doc.RootElement).Where(x=>ModelOk(x) && !x.Contains(key,StringComparison.Ordinal)
                && !OtherTypes.Any(t=>x.Contains(t,StringComparison.OrdinalIgnoreCase)))
                .Distinct(StringComparer.Ordinal).OrderBy(x=>x.Contains("preview")||x.Contains("experimental"))
                .ThenByDescending(x=>x.Contains("mini") || x.Contains("haiku") || x.Contains("flash"))
                .ThenBy(x=>x.Length).ThenBy(x=>x,StringComparer.Ordinal).Take(80).ToArray();
            // Decision models answer another endpoint, so the list by generation method leaves them out.
            if(options.Length>0 && Id=="google")options=[DecisionModel.Id,..options.Where(x=>x!=DecisionModel.Id)];
            return new(options.Length==0?ApiError.Format:ApiError.None,options);
        }catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException){
            return new(ApiError.Format,[]);
        }catch(Exception e) when(e is OperationCanceledException or HttpRequestException or IOException){
            return new(ApiError.Uncertain,[]);
        }
    }
    public string Id=>id;
    public string Label=>label;
    public string Home=>home;
    public static readonly Provider[] All=[new OpenAI(),new Google(),new Anthropic()];
    public static Provider? Find(string? id)=>Array.Find(All,x=>x.Id==id);
    public abstract HttpRequestMessage Create(string model,string key,string prompt);
    // A short text for the player. Same endpoint, with the writing settings of the provider.
    protected virtual HttpRequestMessage Prose(string model,string key,string prompt,string effort)=>Create(model,key,prompt);
    protected abstract string Extract(JsonElement root);
    protected static HttpRequestMessage Post(string uri,object body)=>new(HttpMethod.Post,uri){
        Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json")
    };
    protected static string Text(JsonElement blocks,string type)=>string.Concat(blocks.EnumerateArray()
        .Where(x=>x.GetProperty("type").GetString()==type).Select(x=>x.GetProperty("text").GetString()));
    public static bool ModelOk(string? model)=>model!=null && Regex.IsMatch(model,@"\A[A-Za-z0-9][A-Za-z0-9._:-]{0,109}\z")
        && !model.StartsWith("sk-",StringComparison.OrdinalIgnoreCase) && !model.StartsWith("AIza",StringComparison.Ordinal);
    public static bool KeyOk(string? key)=>key is {Length:>=8 and <=1024} && key.All(c=>c is >= '!' and <= '~');
    public async Task<TransportResult> Send(HttpClient client,string model,string key,string prompt,CancellationToken token,bool prose=false,string effort="low"){
        if(!ModelOk(model)||!KeyOk(key))return new(ApiError.Configuration);
        try{
            using var request=prose?Prose(model,key,prompt,effort):Create(model,key,prompt);
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            if(!response.IsSuccessStatusCode)return new(HttpError(response.StatusCode),"","http_"+(int)response.StatusCode);
            await response.Content.LoadIntoBufferAsync(524288,token).ConfigureAwait(false);
            using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
            string value=Extract(doc.RootElement);
            if(value.Length==0)return new(ApiError.Format,"","provider_empty");
            if(value.Length>32768)return new(ApiError.Format,"","provider_length");
            if(value.Contains(key,StringComparison.Ordinal))return new(ApiError.Format,"","provider_secret_echo");
            return new(ApiError.None,value);
        }catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException){
            return new(ApiError.Format,"","provider_envelope");
        }catch(OperationCanceledException){
            return new(ApiError.Timeout,"","provider_timeout");
        }catch(Exception e) when(e is HttpRequestException or IOException){
            return new(ApiError.Uncertain,"","provider_network");
        }
    }
    sealed class OpenAI():Provider("openai","ChatGPT","https://chatgpt.com/",
        "https://platform.openai.com/api-keys","https://developers.openai.com/api/docs/pricing","https://api.openai.com/v1/models"){
        protected override void Authorize(HttpRequestMessage r,string key)=>r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
        protected override IEnumerable<string> Models(JsonElement root)=>root.GetProperty("data").EnumerateArray()
            .Select(x=>x.GetProperty("id").GetString()??"").Where(x=>x.StartsWith("gpt-",StringComparison.Ordinal));
        public override HttpRequestMessage Create(string model,string key,string prompt){
            var r=Post("https://api.openai.com/v1/responses",new{model,input=prompt,store=false});
            Authorize(r,key);return r;
        }
        protected override string Extract(JsonElement root){
            if(root.GetProperty("status").GetString()!="completed")return "";
            var messages=root.GetProperty("output").EnumerateArray().Where(x=>x.GetProperty("type").GetString()=="message");
            return Text(messages.Single().GetProperty("content"),"output_text");
        }
    }
    sealed class Google():Provider("google","Gemini","https://gemini.google.com/app",
        "https://aistudio.google.com/api-keys","https://ai.google.dev/gemini-api/docs/pricing","https://generativelanguage.googleapis.com/v1beta/models?pageSize=100"){
        protected override void Authorize(HttpRequestMessage r,string key)=>r.Headers.Add("x-goog-api-key",key);
        protected override IEnumerable<string> Models(JsonElement root)=>root.GetProperty("models").EnumerateArray()
            .Where(m=>m.TryGetProperty("supportedGenerationMethods",out var methods) &&
                methods.EnumerateArray().Any(x=>x.GetString()=="generateContent"))
            .Select(x=>x.GetProperty("name").GetString()??"")
            .Where(x=>x.StartsWith("models/gemini-",StringComparison.Ordinal)).Select(x=>x[7..]);
        public override HttpRequestMessage Create(string model,string key,string prompt){
            if(DecisionModel.Is(Id,model)){
                var choice=new HttpRequestMessage(HttpMethod.Post,"https://generativelanguage.googleapis.com/v1beta/decisions"){Content=new StringContent(prompt,Encoding.UTF8,"application/json")};
                Authorize(choice,key);return choice;
            }
            var r=Post("https://generativelanguage.googleapis.com/v1beta/models/"+Uri.EscapeDataString(model)+":generateContent",
                new{contents=new[]{new{role="user",parts=new[]{new{text=prompt}}}},generationConfig=new{responseMimeType="application/json"}});
            Authorize(r,key);return r;
        }
        // The default level writes without any draft, which shows in Turkish.
        protected override HttpRequestMessage Prose(string model,string key,string prompt,string effort){
            var r=Post("https://generativelanguage.googleapis.com/v1beta/models/"+Uri.EscapeDataString(model)+":generateContent",
                new{contents=new[]{new{role="user",parts=new[]{new{text=prompt}}}},generationConfig=new{responseMimeType="application/json",thinkingConfig=new{thinkingLevel=effort}}});
            Authorize(r,key);return r;
        }
        protected override string Extract(JsonElement root){
            if(root.TryGetProperty("answers",out var answers))return answers.GetRawText();
            var row=root.GetProperty("candidates").EnumerateArray().Single();
            if(row.GetProperty("finishReason").GetString()!="STOP")return "";
            return string.Concat(row.GetProperty("content").GetProperty("parts").EnumerateArray()
                .Where(x=>(!x.TryGetProperty("thought",out var flag)||!flag.GetBoolean()) &&
                    x.TryGetProperty("text",out var text) && text.ValueKind==JsonValueKind.String)
                .Select(x=>x.GetProperty("text").GetString()));
        }
    }
    sealed class Anthropic():Provider("anthropic","Claude","https://claude.ai/new",
        "https://platform.claude.com/keys/api-keys","https://platform.claude.com/docs/en/about-claude/pricing","https://api.anthropic.com/v1/models"){
        protected override void Authorize(HttpRequestMessage r,string key){
            r.Headers.Add("x-api-key",key);r.Headers.Add("anthropic-version","2023-06-01");
        }
        protected override IEnumerable<string> Models(JsonElement root)=>root.GetProperty("data").EnumerateArray()
            .Select(x=>x.GetProperty("id").GetString()??"").Where(x=>x.StartsWith("claude-",StringComparison.Ordinal));
        public override HttpRequestMessage Create(string model,string key,string prompt){
            // What it thinks counts against this limit too. At 4096 a longer thought would cut the answer off, paid for and unreadable.
            var r=Post("https://api.anthropic.com/v1/messages",new{model,max_tokens=16000,messages=new[]{new{role="user",content=prompt}}});
            Authorize(r,key);return r;
        }
        protected override string Extract(JsonElement root)=>root.GetProperty("stop_reason").GetString()=="end_turn"
            ?Text(root.GetProperty("content"),"text"):"";
    }
}
public enum ApiError {None,Configuration,Key,Limit,Busy,Timeout,Uncertain,Format,Access}
public sealed record TransportResult(ApiError Error,string Text="",string Detail="");

public sealed record ModelList(ApiError Error,string[] Names);
