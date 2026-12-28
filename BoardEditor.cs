using System.IO;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Center {
    const string boardId="local.onn.cartelera";
    const string apple="com.apple.atve.androidtv.appletv",crunchy="com.crunchyroll.crunchyroid",tube="org.smarttube.stable";
    record Film(string title,string url,string art="");
    record Shelf(string id,string name,List<Film> cards);
    static string boardFile=>Path.Combine(Path.GetDirectoryName(videoFile)!,"cartelera.json");
    static bool VideoApp(string id)=>id==tube||id=="com.liskovsoft.smarttubetv.beta"||id=="com.google.android.youtube.tv";
    static List<Film> Comics()=>[
        new("Attack on Titan","https://www.crunchyroll.com/series/GR751KNZY/attack-on-titan","https://cdn.myanimelist.net/images/anime/10/47347.jpg"),
        new("Black Clover","https://www.crunchyroll.com/series/GYQ4MW246/black-clover","https://cdn.myanimelist.net/images/anime/2/88336.jpg"),
        new("One Piece","https://www.crunchyroll.com/series/GRMG8ZQZR/one-piece","https://cdn.myanimelist.net/images/anime/6/73245.jpg"),
        new("My Hero Academia","https://www.crunchyroll.com/series/G6NQ5DWZ6/my-hero-academia","https://cdn.myanimelist.net/images/anime/10/78745.jpg")];
    static Film VideoCard(string name,string id)=>new(name,"https://www.youtube.com/watch?v="+id,"https://i.ytimg.com/vi/"+id+"/mqdefault.jpg");
    static async Task<List<Film>> PicksFor(string id){
        if(id==crunchy)return Comics();
        if(VideoApp(id))return [VideoCard("Big Buck Bunny","aqz-KE-bpKQ"),VideoCard("Sintel","eRsGyueVLvQ"),VideoCard("Tears of Steel","R6MlUcmOul8")];
        if(id!=apple)return [];
        var html=await Fetch("https://tv.apple.com/pe",CancellationToken.None);
        var hits=new List<Film>();
        foreach(Match m in Regex.Matches(html,@"href=""(https://tv\.apple\.com/pe/(?:movie|show)/[^""?]+)[^""]*""(.{0,6500}?)</a>",RegexOptions.Singleline,TimeSpan.FromSeconds(2))){
            var url=m.Groups[1].Value;
            var tag=m.Groups[2].Value;
            var name=WebUtility.HtmlDecode(Regex.Match(tag,@"alt=""([^""]+)""").Groups[1].Value);
            var art=Regex.Match(tag,@"https://is\d+-ssl\.mzstatic\.com/[^"" ,]+\.jpg").Value;
            if(name.Length>0 && art.Length>0 && hits.All(x=>x.url!=url))hits.Add(new(name,url,art));
        }
        if(hits.Count==0)throw new Exception("Apple TV no publicó títulos disponibles. Añade un enlace manual.");
        return hits.Where(x=>x.url.Contains("/movie/")).Take(6).Concat(hits.Where(x=>x.url.Contains("/show/")).Take(4)).ToList();
    }
    static string Payload(List<Shelf> rows){
        var value=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(rows)).Replace('+','-').Replace('/','_').TrimEnd('=');
        if(value.Length>78000)throw new Exception("La cartelera es demasiado grande. Retira algunos títulos.");
        return value;
    }
    static bool SafeUrl(string url)=>Regex.IsMatch(url,@"\Ahttps://[a-zA-Z0-9.-]+/[a-zA-Z0-9/._~%?=+&:#-]+\z")&&Uri.TryCreate(url,UriKind.Absolute,out _);
    async Task<bool> Accepts(string id,string url){
        if(!SafeUrl(url)||!Regex.IsMatch(id,@"\A[\w.]+\z"))return false;
        var handler=await tv.Shell($"cmd package resolve-activity --brief -a android.intent.action.VIEW -d '{url}' -p {id}");
        return handler.Contains(id+"/");
    }
    async Task<bool> SendBoard(List<Shelf> rows){
        if(rows.Count==0)throw new Exception("Elige al menos una app.");
        var encoded=Payload(rows);
        await tv.Verify();
        if(rows.Any(row=>tv.Apps.All(a=>a.Id!=row.id)))throw new Exception("Una app ya no está instalada. Retírala de la cartelera.");
        if(!(await tv.Shell("pm list packages --user current "+boardId)).Split('\n').Contains("package:"+boardId)){
            if(!Confirm("¿Instalar Mi cartelera en tu Onn? Es una app local independiente con acceso a Internet para mostrar portadas. No cambia tu inicio de Google TV."))return false;
            var apk=Path.Combine(AppContext.BaseDirectory,"Cartelera.apk");
            using var locked=File.Open(apk,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(!Device.ForPackage(await tv.Inspect(apk),boardId))throw new Exception("Paquete incorrecto.");
            await tv.Install(apk);
        }
        await TvCommand($"am start -n {boardId}/.Board --es board {encoded}");
        return true;
    }
    Window? editor;
    async Task EditBoard(){
        if(editor!=null){editor.Activate();return;}
        await tv.Verify();
        var apps=tv.Apps.Where(a=>a.Id!=boardId).ToList();
        var rows=File.Exists(boardFile)?JsonSerializer.Deserialize<List<Shelf>>(File.ReadAllText(boardFile))!:
            apps.Where(a=>a.Id is apple or crunchy or tube).Select(a=>new Shelf(a.Id,a.Name,[])).ToList();
        var panel=new DockPanel{Margin=new(22)};
        var win=editor=new Window{Title="Editar Mi cartelera",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Night,
            Width=1020,Height=720,MinWidth=820,MinHeight=510,MaxHeight=SystemParameters.WorkArea.Height,Content=panel,FontSize=14,FontFamily=FontFamily};
        win.Closed+=(_,_)=>editor=null;
        var top=Add(panel,new DockPanel{Margin=new(0,0,0,8)});
        var status=Add(panel,Label("Edita las filas aquí. Al enviar, confirma «Guardar» en la TV.",13,Muted));
        var shelfList=new StackPanel();
        var left=Add(panel,new DockPanel{Width=255,Margin=new(0,19,20,0)},Dock.Left);
        Add(left,Label("Filas en la TV",18));
        Add(left,new ScrollViewer{Content=shelfList,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var content=new StackPanel();
        Add(panel,new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new(0,16,0,0)});
        Shelf? chosen=rows.FirstOrDefault();
        void Save(){
            Directory.CreateDirectory(Path.GetDirectoryName(boardFile)!);
            File.WriteAllText(boardFile,JsonSerializer.Serialize(rows));
            status.Text="Guardado en la PC. Pulsa «Enviar al Onn» para actualizar la TV.";
        }
        async Task Load(Shelf row){
            var picks=await PicksFor(row.id);
            foreach(var film in picks)if(row.cards.All(x=>x.url!=film.url))row.cards.Add(film);
        }
        void Render(){
            shelfList.Children.Clear();content.Children.Clear();
            foreach(var row in rows){
                var line=Add(shelfList,new DockPanel());
                void Move(int offset){
                    var i=rows.IndexOf(row);var j=i+offset;
                    if(j<0||j>=rows.Count)return;
                    (rows[i],rows[j])=(rows[j],rows[i]);Save();Render();
                }
                Add(line,Btn("↓",()=>{Move(1);return Task.CompletedTask;}),Dock.Right);
                Add(line,Btn("↑",()=>{Move(-1);return Task.CompletedTask;}),Dock.Right);
                var select=Add(line,Btn(row.name,()=>{chosen=row;Render();return Task.CompletedTask;},chosen==row));
                select.Content=Label(row.name,13,select.Foreground);
            }
            Heading(shelfList,"Añadir app");
            foreach(var app in apps.Where(a=>rows.All(x=>x.id!=a.Id))){
                var add=Add(shelfList,Btn(app.Name,async()=>{
                    var row=new Shelf(app.Id,app.Name,[]);
                    rows.Add(row);chosen=row;Save();Render();
                    await Load(row);
                    if(rows.Contains(row)){Save();Render();}
                }));
                var display=new DockPanel{Width=187};
                Add(display,AppTile(app,26),Dock.Left).Margin=new(0,0,8,0);
                Add(display,Label(app.Name,13));add.Content=display;
            }
            if(chosen is not Shelf active){Heading(content,"Elige una app para añadir su fila");return;}
            var bar=Add(content,new DockPanel());
            Add(bar,Btn("Quitar fila",()=>{
                if(active.cards.Count==0||MessageBox.Show(win,"¿Quitar esta fila y sus accesos de la cartelera? La app seguirá instalada.","Quitar fila",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                    rows.Remove(active);chosen=rows.FirstOrDefault();Save();Render();
                }
                return Task.CompletedTask;
            }),Dock.Right);
            if(active.id is apple or crunchy || VideoApp(active.id))
                Add(bar,Btn("Añadir sugerencias",async()=>{await Load(active);Save();Render();}),Dock.Right);
            Add(bar,Label(active.name,20));
            string hint=active.id==apple?"Selección pública de Apple TV Perú. Algunos títulos requieren compra o suscripción.":
                active.id==crunchy||VideoApp(active.id)?"Selección inicial editable. Los títulos se abren con tu cuenta en la app.":
                "La fila incluye «Abrir app». Puedes añadir títulos si admite enlaces directos.";
            Add(content,Label(hint,13,Muted)).Margin=new(3,7,0,9);
            var form=Block(content);
            Add(form,Label("Nombre del título",13,Muted));var name=Add(form,Input(""));
            Add(form,Label("Enlace https de la película, serie o vídeo",13,Muted));var link=Add(form,Input(""));
            Add(form,Btn("Comprobar y añadir",async()=>{
                var url=link.Text.Trim();var title=name.Text.Trim();
                if(title.Length is 0 or >100 || url.Length>1000 || !SafeUrl(url))throw new Exception("Indica un título y un enlace https válido.");
                await tv.Verify();
                if(!await Accepts(active.id,url))throw new Exception("La aplicación no reconoce el enlace. Usa el enlace compartido por el servicio.");
                if(active.cards.Any(x=>x.url==url))return;
                var video=Regex.Match(url,@"(?:youtu\.be/|[?&]v=)([\w-]{11})");
                active.cards.Add(new(title,url,video.Success?"https://i.ytimg.com/vi/"+video.Groups[1].Value+"/mqdefault.jpg":""));
                Save();Render();
            },true));
            foreach(var item in active.cards){
                var line=new DockPanel();
                Add(content,Surface(line,7)).Margin=new(0,0,0,5);
                Add(line,Btn("Quitar",()=>{active.cards.Remove(item);Save();Render();return Task.CompletedTask;}),Dock.Right);
                Add(line,Btn("Abrir en TV",async()=>{
                    await tv.Verify();
                    if(!await Accepts(active.id,item.url))throw new Exception("La app no reconoce este enlace.");
                    await TvCommand($"am start -a android.intent.action.VIEW -d '{item.url}' -p {active.id}");
                }),Dock.Right);
                Add(line,Btn("↑",()=>{
                    int i=active.cards.IndexOf(item);
                    if(i>0){active.cards.RemoveAt(i);active.cards.Insert(i-1,item);Save();Render();}
                    return Task.CompletedTask;
                }),Dock.Right);
                if(item.art.Length>0 && Uri.TryCreate(item.art,UriKind.Absolute,out var uri)&&uri.Scheme=="https"){
                    var img=Add(line,new Image{Width=54,Height=52,Margin=new(0,0,10,0)},Dock.Left);
                    img.Source=new BitmapImage(uri);
                }
                Add(line,Label(item.title,14));
            }
        }
        Add(top,Btn("Enviar al Onn",async()=>{
            Save();
            if(await SendBoard(rows))status.Text="Comprueba el Onn y acepta «Guardar» si aparece la solicitud.";
        },true),Dock.Right);
        Add(top,Btn("Abrir cartelera",()=>TvCommand("am start -n "+boardId+"/.Board")),Dock.Right);
        Add(top,Label("Mi cartelera",25));
        win.Show();Render();
        if(!File.Exists(boardFile)){
            panel.IsEnabled=false;
            try{
                foreach(var row in rows.OrderBy(r=>r.id==apple))await Load(row);
                Save();
            }finally{panel.IsEnabled=true;Render();}
        }
        if(PreviewMode){
            Console.WriteLine($"Cartelera: {rows.Count} filas, {rows.Sum(r=>r.cards.Count)} títulos, {Payload(rows).Length} caracteres");
            foreach(var row in rows)foreach(var film in row.cards)
                if(!await Accepts(row.id,film.url))throw new Exception("Ruta rechazada: "+film.title);
            Snapshot(win,"cartelera.png");win.Close();
        }
    }
}
