using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

partial class Center {
    class Explorer:Window {
        readonly Center center;
        static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(16)};
        readonly TextBox input=Input("");
        readonly StackPanel items=new();
        readonly TextBlock note=Label("",14,Muted);
        static readonly (string name,string tags,string description,string url)[] catalog=[
            ("VLC","video reproductor iptv player pro","Vídeos locales, listas y transmisiones de red.","https://www.videolan.org/vlc/download-android.html"),
            ("Kodi","video reproductor iptv player pro","Biblioteca multimedia y televisión mediante complementos PVR.","https://kodi.tv/download/android/"),
            ("Just Player","video reproductor player pro","Reproductor sencillo basado en Media3.","https://github.com/moneytoo/Player"),
            ("Nova Video Player","video reproductor player pro","Biblioteca de películas en red y almacenamiento local.","https://github.com/nova-video-player/aos-AVP"),
            ("Pluto TV","streaming canales gratis xuper netmirror","Canales gratuitos con anuncios; catálogo según país.","https://play.google.com/store/apps/details?id=tv.pluto.android"),
            ("Plex","streaming canales gratis xuper netmirror video","Biblioteca personal y canales según región.","https://www.plex.tv/apps-devices/"),
            ("YouTube para TV","smarttube youtube video","Cliente oficial para televisión.","https://play.google.com/store/apps/details?id=com.google.android.youtube.tv"),
            ("Jellyfin","streaming biblioteca video","Acceso a tus archivos desde un servidor Jellyfin.","https://github.com/jellyfin/jellyfin-androidtv"),
            ("FLauncher","launcher inicio publicidad","Pantalla de inicio alternativa para Android TV.","https://gitlab.com/flauncher/flauncher")
        ];
        public static string Similar(string id)=>id switch{
            "tv.pluto.android" or "app.netmirror.newtv" or "com.android.mgstv" or "com.disney.disneyplus" or "com.amazon.amazonvideo.livingroom" or "com.wbd.stream"=>"streaming",
            "live.playerpro"=>"reproductor","com.spocky.projengmenu"=>"launcher",
            "org.smarttube.stable" or "com.liskovsoft.smarttubetv.beta"=>"youtube",_=>""};
        public Explorer(Center parent,string term){
            center=parent;Owner=parent;
            Title="Explorar apps · Onn Control Center"; Width=800;Height=650;MinWidth=620;MinHeight=420;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Night;Foreground=Ink;FontSize=14;
            var panel=new DockPanel{Margin=new(24)};Content=panel;
            Add(panel,Label("Explorar aplicaciones",26)).Margin=new(0,0,0,14);
            var bar=Add(panel,new DockPanel());
            Add(bar,Btn("Buscar en GitHub",Search,true),Dock.Right);
            Add(bar,Btn("F-Droid",()=>Open("https://search.f-droid.org/?q="+Uri.EscapeDataString(input.Text))),Dock.Right);
            Add(bar,input);input.Text=term;input.TextChanged+=(_,_)=>Local();
            System.Windows.Automation.AutomationProperties.SetName(input,"Buscar alternativas para TV");
            var shortcuts=Add(panel,new WrapPanel{Margin=new(0,10,0,0)});
            foreach(var (title,tag) in new[]{("Todas",""),("Reproductores","reproductor"),("Streaming","streaming"),("IPTV","iptv"),("Inicio de TV","launcher")})
                Add(shortcuts,Btn(title,()=>{input.Text=tag;Local();return Task.CompletedTask;}));
            Add(panel,note).Margin=new(0,12,0,10);
            Add(panel,new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Local();
        }
        static Task Open(string url){
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});return Task.CompletedTask;
        }
        void Row(string name,string description,string url,string? repo=null){
            var line=new DockPanel();
            Add(items,Surface(line,6)).Margin=new(0,0,6,8);
            Add(line,Tile(name,42),Dock.Left).Margin=new(10,0,0,0);
            var links=Add(line,new StackPanel{Margin=new(6)},Dock.Right);
            var id=System.Text.RegularExpressions.Regex.Match(url,@"[?&]id=([\w.]+)").Groups[1].Value;
            var option=id.Length>0?Play(name,id,description):new Option(name,description,url,"",0,repo!=null?"GitHub":"Sitio del proyecto");
            Add(links,Btn("Ver ficha",()=>center.Store(option)));
            line.Cursor=System.Windows.Input.Cursors.Hand;
            line.MouseLeftButtonUp+=async(_,e)=>{e.Handled=true;await center.Store(option);};
            if(repo!=null){
                Add(links,Btn("Versiones",()=>Open(url+"/releases")));
                Add(links,Btn("Comentarios",()=>Open(url+"/issues")));
            }
            var text=Add(line,new StackPanel{Margin=new(15)});
            Add(text,Label(name,18,Blue));Add(text,Label(description,14,Muted)).Margin=new(0,6,0,0);
        }
        void Local(){
            items.Children.Clear();
            foreach(var a in catalog.Where(a=>(a.name+" "+a.tags+" "+a.description).Contains(input.Text.Trim(),StringComparison.OrdinalIgnoreCase)))
                Row(a.name,a.description,a.url,a.url.Contains("github.com")?a.url:null);
            note.Text=(items.Children.Count==0?"Sin coincidencias locales. Prueba GitHub.":$"{items.Children.Count} en el catálogo local. Busca una versión para ARM de 32 bits.")+
                "\nAl buscar en GitHub o F-Droid, se envía el texto al sitio elegido.";
        }
        async Task Search(){
            var term=input.Text.Trim();
            var url="https://api.github.com/search/repositories?sort=stars&per_page=20&q="+Uri.EscapeDataString(term+" \"android tv\" archived:false");
            IsEnabled=false;note.Text="Buscando proyectos públicos…";
            try{
                using var req=new HttpRequestMessage(HttpMethod.Get,url);req.Headers.UserAgent.ParseAdd("OnnControlCenter/1.0");
                using var response=await http.SendAsync(req);response.EnsureSuccessStatusCode();
                using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                items.Children.Clear();
                foreach(var entry in json.RootElement.GetProperty("items").EnumerateArray()){
                    var name=entry.GetProperty("full_name").GetString()!;
                    if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^[\w.-]+/[\w.-]+$"))continue;
                    Row(name,$"★ {entry.GetProperty("stargazers_count")}   ·   Último envío: {entry.GetProperty("pushed_at").GetString()?[..10]}\n{entry.GetProperty("description")}","https://github.com/"+name,name);
                }
                note.Text=items.Children.Count==0?"Sin resultados. Prueba otra palabra en inglés.":"GitHub · Por estrellas. Pueden incluir bibliotecas. Compatibilidad y seguridad sin verificar.";
            } catch(Exception ex){Local();note.Text="GitHub no disponible. Se mantiene el filtro local. "+ex.Message;}
            finally{IsEnabled=true;}
        }
    }
}
