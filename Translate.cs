using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Controls;

partial class Center {
    static readonly Dictionary<string,string> glossary=new();
    static readonly HashSet<string> translating=new();
    /// <summary>Devuelve el texto en español. Si ya estaba en español, lo devuelve sin tocar.</summary>
    static async Task<string> Spanish(string text,CancellationToken token){
        var clean=Regex.Replace(text.Trim(),@"\s+"," ");
        if(clean.Length<4||clean.Length>470||Regex.IsMatch(clean,"[ñáéíóúü¿¡]"))return clean;
        if(glossary.TryGetValue(clean,out var saved))return saved;
        if(!translating.Add(clean)){await Task.Delay(120,token);return glossary.TryGetValue(clean,out var wait)?wait:clean;}
        try{
            var url="https://api.mymemory.translated.net/get?q="+Uri.EscapeDataString(clean)+"&langpair=autodetect%7Ces";
            using var doc=JsonDocument.Parse(await web.GetStringAsync(url,token));
            var data=doc.RootElement.GetProperty("responseData");
            var detected=data.TryGetProperty("detectedLanguage",out var lang)?lang.GetString():"";
            var output=data.TryGetProperty("translatedText",out var tr)?tr.GetString()??"" :"";
            var result=detected=="es"||output.Length==0?clean:WebUtility.HtmlDecode(output);
            glossary[clean]=result;
            return result;
        }catch(Exception){return clean;}
        finally{translating.Remove(clean);}
    }
    /// <summary>Traduce el texto de un bloque cuando conviene; deja el original si ya está en español.</summary>
    static void Translate(TextBlock target,string source,CancellationToken token){
        if(source.Length<6||!Regex.IsMatch(source,@"[A-Za-z]{5}")||Regex.IsMatch(source,"[ñáéíóúü¿¡]"))return;
        _=Task.Run(async()=>{
            try{
                var text=await Spanish(source,token);
                if(!text.Equals(source,StringComparison.Ordinal)&&!token.IsCancellationRequested)
                    _=target.Dispatcher.InvokeAsync(()=>{if(!token.IsCancellationRequested)target.Text=text;});
            }catch(Exception){ /* La fuente original sigue visible si la traducción falla. */ }
        },CancellationToken.None);
    }
}
