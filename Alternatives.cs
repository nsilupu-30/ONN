using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

partial class Center {
    readonly StackPanel alternatives=new();
    CancellationTokenSource? search;
    readonly Dictionary<string,(DateTime time,List<Option> results,string message)> recent=new();
    static readonly HttpClient web=new(){Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=6000000};
    record Option(string Name,string Detail,string Url,string Id="",double Rank=0,string Info="",string? Comments=null);
    static string Category(string id)=>id switch{
        "org.smarttube.stable" or "com.liskovsoft.smarttubetv.beta" or "com.liskovsoft.videomanager"=>"youtube",
        "com.android.chrome"=>"browser",
        "live.playerpro"=>"iptv",
        "com.spocky.projengmenu"=>"launcher",
        "com.appgeneration.itunerfree"=>"radio",
        "com.bubblesoft.android.bubbleupnp"=>"dlna",
        "com.esaba.downloader"=>"file manager",
        "ch.protonvpn.android"=>"vpn",
        "cm.aptoide.pt" or "cm.aptoidetv.pt" or "com.uptodown"=>"app store",
        "app.revanced.android.gms"=>"microg",
        "com.apkmody.nfpremium" or "app.netmirror.newtv" or "tv.pluto.android" or "com.android.mgstv"
            or "com.apple.atve.androidtv.appletv" or "com.crunchyroll.crunchyroid" or "com.wbd.stream"
            or "com.iqiyi.i18n.tv" or "com.hulu.livingroomplus" or "com.amazon.amazonvideo.livingroom"
            or "com.disney.disneyplus" or "com.mercadolibre.android.mplay_tv" or "com.google.android.youtube.tvunplugged"=>"streaming",
        _=>""
    };
    static Option Play(string name,string id,string desc)=>new(name,desc,"https://play.google.com/store/apps/details?id="+id+"&hl=es",id,100,"Google Play");
    static List<Option> Picks(string category)=>category switch{
        "streaming"=>[
            Play("Pluto TV","tv.pluto.android","Canales y películas gratis con anuncios. Depende del país."),
            Play("Plex","com.plexapp.android","Películas y TV con anuncios. Algunas funciones son de pago."),
            Play("Mercado Play","com.mercadolibre.android.mplay_tv","Películas y series con anuncios en países de Latinoamérica."),
            Play("Tubi","com.tubitv","Series y cine con publicidad. Disponibilidad regional.")],
        "youtube"=>[Play("YouTube para TV","com.google.android.youtube.tv","Vídeos gratuitos con anuncios y opción Premium."),
            new("NewPipe","Cliente libre de vídeo. Comprueba la navegación con mando.","https://newpipe.net/","org.schabi.newpipe",85,"Web oficial")],
        "iptv" or "video player" or "dlna"=>[
            Play("VLC","org.videolan.vlc","Archivos locales y listas de red. No incluye canales."),
            Play("Kodi","org.xbmc.kodi","Biblioteca, DLNA y listas IPTV mediante complementos."),
            Play("Just Player","com.brouken.player","Reproducción de vídeo sin catálogo propio.")],
        "browser"=>[Play("TV Bro","com.phlox.tvwebbrowser","Navegador pensado para el control remoto.")],
        "launcher"=>[new("FLauncher","Inicio alternativo para Android TV.","https://gitlab.com/flauncher/flauncher","me.efesser.flauncher",100,"GitLab"),
            Play("Projectivy Launcher","com.spocky.projengmenu","Inicio para TV con funciones gratuitas y extras de pago.")],
        "app store"=>[new("F-Droid","Tienda de aplicaciones libres. Puede requerir ratón.","https://f-droid.org/es/","org.fdroid.fdroid",95,"Web oficial"),
            new("Droid-ify","Catálogo libre compatible con repositorios F-Droid. Mando sin verificar.","https://github.com/Droid-ify/client","com.looker.droidify",80,"GitHub")],
        "file manager"=>[Play("Send Files to TV","com.yablio.sendfilestotv","Transferencia de archivos por WiFi; no descarga enlaces web.")],
        "radio"=>[Play("TuneIn Radio","tunein.player","Emisoras con publicidad y opciones de suscripción.")],
        "vpn"=>[Play("Windscribe","com.windscribe.vpn","Plan gratuito con límite de datos."),Play("Proton VPN","ch.protonvpn.android","Plan gratuito con selección limitada de servidores.")],
        _=>[]
    };
    static async Task<string> Fetch(string url,CancellationToken token){
        using var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.UserAgent.ParseAdd("OnnControlCenter/1.1");
        using var resp=await web.SendAsync(request,token);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(token);
    }
    static async Task<List<Option>> Ratings(Option item,CancellationToken token){
        var html=await Fetch(item.Url,token);
        var script=Regex.Match(html,"<script type=\"application/ld\\+json\"[^>]*>(.*?)</script>",RegexOptions.Singleline);
        using var doc=JsonDocument.Parse(script.Groups[1].Value);
        var root=doc.RootElement;
        if(root.GetProperty("offers")[0].GetProperty("price").ToString()!="0")return [];
        var rating=root.GetProperty("aggregateRating");
        double score=double.Parse(rating.GetProperty("ratingValue").ToString(),System.Globalization.CultureInfo.InvariantCulture);
        long count=long.Parse(rating.GetProperty("ratingCount").ToString());
        return [item with{Rank=100+score+Math.Log10(count+1)*.1,Info=$"Google Play  ·  ★ {score.ToString("F1",es)}/5  ·  {count.ToString("N0",es)} votos"}];
    }
    static async Task<List<Option>> Git(string category,CancellationToken token,int page=1){
        string q=Uri.EscapeDataString($"\"android tv\" {category} archived:false fork:false stars:>5");
        using var doc=JsonDocument.Parse(await Fetch($"https://api.github.com/search/repositories?sort=stars&per_page=30&page={page}&q="+q,token));
        var results=new List<Option>();
        foreach(var entry in doc.RootElement.GetProperty("items").EnumerateArray()){
            var name=entry.GetProperty("full_name").GetString()!;
            if(!Regex.IsMatch(name,@"^[\w.-]+/[\w.-]+$") || entry.GetProperty("license").ValueKind!=JsonValueKind.Object)continue;
            var license=entry.GetProperty("license").GetProperty("spdx_id").GetString();
            if(license==null || !Regex.IsMatch(license,@"^(A?GPL-|LGPL-|MIT$|Apache-|BSD-|MPL-|Unlicense$)"))continue;
            var desc=entry.GetProperty("description").ToString();
            var text=name+" "+desc;
            if(!Regex.IsMatch(text,@"android[ -]?tv",RegexOptions.IgnoreCase) ||
                Regex.IsMatch(text,@"\b(library|sample|template|tutorial|awesome|framework|sdk|remote control|scraper|examples?|backup|mirror of|clone of|boilerplate)\b",RegexOptions.IgnoreCase))continue;
            if(Regex.IsMatch(text,@"\b(rooting|remapping|patches|proxy|blocker|bridge|guides?|tweaks?|adblock|plugins?|extensions?)\b",RegexOptions.IgnoreCase))continue;
            if(!category.Split(' ').Any(w=>text.Contains(w,StringComparison.OrdinalIgnoreCase)))continue;
            var stars=entry.GetProperty("stargazers_count").GetInt32();
            var date=entry.GetProperty("pushed_at").GetDateTime();
            var url="https://github.com/"+name;
            results.Add(new(name,desc.Length>140?desc[..137]+"…":desc,url,"",50+Math.Log10(stars+1)+(date>DateTime.UtcNow.AddYears(-1)?5:0),
                $"GitHub · ★ {stars:N0} · {license} · {date:yyyy-MM}",url+"/issues"));
        }
        return results;
    }
    static async Task<List<Option>> Droid(string category,CancellationToken token){
        var html=await Fetch("https://search.f-droid.org/?q="+Uri.EscapeDataString(category)+"&lang=es",token);
        var hits=new List<Option>();
        foreach(Match link in Regex.Matches(html,"class=\"package-header\" href=\"https://f-droid.org/(?:en|es)/packages/([\\w.]+)\"[^>]*>(.*?)</a>",RegexOptions.Singleline)){
            string Part(string field)=>WebUtility.HtmlDecode(Regex.Match(link.Groups[2].Value,"class=\"package-"+field+"\">([^<]+)").Groups[1].Value.Trim());
            var name=Part("name");var desc=Part("summary");var id=link.Groups[1].Value;
            if(name.Length==0 || !Regex.IsMatch(name+" "+desc+" "+id,@"\bTV\b|androidtv|television",RegexOptions.IgnoreCase))continue;
            hits.Add(new(name,desc,"https://f-droid.org/es/packages/"+id+"/",id,75,"F-Droid · "+Part("license")));
        }
        return hits;
    }
    static string Normal(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^a-z0-9]","");
    int visibleCount=8,githubPage=1;
    void DrawOptions(Installed app,List<Option> options,string message,bool loading=false){
        alternatives.Children.Clear();
        Add(alternatives,Label("Alternativas gratuitas",18)).FontWeight=FontWeights.SemiBold;
        Add(alternatives,Label(message,12,Muted)).Margin=new(0,4,2,9);
        var seen=new HashSet<string>{Normal(app.Name),Normal(app.Name.Replace(" estable","").Replace(" Beta",""))};
        var shown=0;
        foreach(var opt in options.OrderByDescending(x=>x.Rank)){
            var key=Normal(opt.Name.Split('/').Last());
            if(opt.Id==app.Id || key.Length==0 || !seen.Add(key) || (app.Id.Contains("smarttube") && key.Contains("smarttube")))continue;
            var box=new StackPanel();
            if(++shown>visibleCount)break;
            var tile=Add(alternatives,Surface(box,13));
            tile.Margin=new(0,0,0,9);
            tile.Cursor=System.Windows.Input.Cursors.Hand;
            tile.MouseLeftButtonUp+=async(_,e)=>{e.Handled=true;await Store(opt);};
            var installed=tv.Apps.FirstOrDefault(x=>x.Id==opt.Id);
            var head=Add(box,new DockPanel());
            if(installed!=null)Add(head,AppTile(installed,32),Dock.Left).Margin=new(0,0,10,0);
            Add(head,Label(opt.Name,16,Blue)).FontWeight=FontWeights.SemiBold;
            Add(box,Label(opt.Info,12,Muted)).Margin=new(0,5,0,4);
            var detail=Add(box,Label(opt.Detail,13));
            Translate(detail,opt.Detail,CancellationToken.None);
            if(installed!=null)Add(box,Label("Ya instalada",12,Gold));
            Add(box,Btn("Ver ficha · capturas · reseñas",()=>Store(opt))).Margin=new(0,9,0,0);
        }
        if(alternatives.Children.Count==2)Add(alternatives,Label("Sin coincidencias directas. Puedes ampliar la búsqueda en Explorar apps.",14,Muted));
        if(loading)return;
        var more=Add(alternatives,Btn(shown>visibleCount?"Mostrar más alternativas":"Seguir buscando en GitHub",async()=>{
            if(shown>visibleCount){visibleCount+=8;DrawOptions(app,options,message);return;}
            search?.Cancel();
            using var next=new CancellationTokenSource();
            search=next;
            var old=alternatives.Children[^1] as Button;
            if(old!=null){old.Content="Buscando…";old.IsEnabled=false;}
            try{
                var found=await Git(SearchTerm(app),next.Token,githubPage+1);
                if(next.IsCancellationRequested)return;
                githubPage++;
                int before=options.Count;
                options.AddRange(found.Where(x=>options.All(y=>y.Url!=x.Url)).ToList());
                visibleCount+=8;
                DrawOptions(app,options,options.Count==before?"Sin coincidencias nuevas en esta página.":message);
            }catch(Exception){
                if(!next.IsCancellationRequested)DrawOptions(app,options,"GitHub no respondió. Vuelve a intentarlo más tarde.");
            }finally{if(search==next)search=null;}
        }));
        if(githubPage>=10 && shown<=visibleCount){more.Content="Fin de la búsqueda";more.IsEnabled=false;}
    }
    static string SearchTerm(Installed app)=>Category(app.Id) is {Length:>0} term?term:app.Name==app.Id?"android tv":app.Name;
    Task pending=Task.CompletedTask;
    void FindAlternatives(Installed app,bool force=false)=>pending=SearchOptions(app,force);
    async Task SearchOptions(Installed app,bool force){
        search?.Cancel();
        using var source=new CancellationTokenSource();
        search=source;
        var token=source.Token;
        visibleCount=8;githubPage=1;
        var category=SearchTerm(app);
        try{
            if(!force && recent.TryGetValue(category,out var cached) && DateTime.UtcNow-cached.time<TimeSpan.FromMinutes(30)){
                DrawOptions(app,[..cached.results],cached.message);return;
            }
            var options=Picks(category);
            DrawOptions(app,options,"Buscando en la web y repositorios…",true);
            await Task.Delay(430,token);
            var failures=new HashSet<string>();
            async Task Query(string site,Task<List<Option>> task){
                try{
                    var found=await task;
                    token.ThrowIfCancellationRequested();
                    foreach(var item in found){
                        options.RemoveAll(x=>x.Url==item.Url);
                        options.Add(item);
                    }
                }catch(Exception) when(!token.IsCancellationRequested){failures.Add(site);}
            }
            var jobs=options.Where(x=>x.Info=="Google Play").ToList().Select(x=>Query("Play",Ratings(x,token))).ToList();
            jobs.Add(Query("GitHub",Git(category,token)));
            jobs.Add(Query("F-Droid",Droid(category,token)));
            await Task.WhenAll(jobs);
            token.ThrowIfCancellationRequested();
            string note="Por afinidad, valoración y actividad. Verifica ARM 32 bits, país y posibles extras de pago.";
            if(failures.Count>0)note+=" Consulta parcial: "+string.Join(", ",failures)+".";
            if(PreviewMode){
                int gp=options.Count(x=>x.Info.StartsWith("Google")),gh=options.Count(x=>x.Info.StartsWith("GitHub")),fd=options.Count(x=>x.Info.StartsWith("F-Droid"));
                Console.WriteLine($"{category} · Google Play: {gp} · GitHub: {gh} · F-Droid: {fd} · {note}");
            }
            recent[category]=(DateTime.UtcNow,[..options],note);
            DrawOptions(app,options,note);
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception) when(!token.IsCancellationRequested){DrawOptions(app,Picks(category),"No se completó la búsqueda. Mostrando opciones locales.");}
        finally{if(search==source)search=null;}
    }
}
