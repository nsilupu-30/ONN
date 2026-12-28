using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Center {
    static readonly CultureInfo es=CultureInfo.GetCultureInfo("es-PE");
    static string Stars(double score){
        int full=Math.Clamp((int)Math.Round(score),0,5);
        return new string('★',full)+new string('☆',5-full);
    }
    static async Task FetchBitmap(string url,int width,CancellationToken token,Action<BitmapImage> use){
        try{
            var bytes=await web.GetByteArrayAsync(url,token);
            using var stream=new MemoryStream(bytes);
            var image=new BitmapImage();
            image.BeginInit();
            if(width>0)image.DecodePixelWidth=width;
            image.CacheOption=BitmapCacheOption.OnLoad;
            image.StreamSource=stream;
            image.EndInit();
            image.Freeze();
            if(!token.IsCancellationRequested)use(image);
        }catch(Exception){ /* La ficha sigue siendo útil sin la imagen. */ }
    }
    static Task StoreIcon(Uri uri,Border icon,CancellationToken token)=>
        Ornament(uri.AbsoluteUri+"=s144",icon,144,token);
    static async Task Ornament(string url,Border icon,int width,CancellationToken token){
        await FetchBitmap(url,width,token,image=>icon.Dispatcher.InvokeAsync(()=>{
            if(token.IsCancellationRequested)return;
            icon.Child=new Image{Source=image};icon.Background=null;
        }));
    }
    static Task Visit(string url){
        Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
        return Task.CompletedTask;
    }
    static IEnumerable<string> Reviews(string html){
        var block=Regex.Match(html,@"key: 'ds:\d+', hash: '\d+', data:(\[\[\[""[0-9a-f-]{36}"".*?), sideChannel:",RegexOptions.Singleline,TimeSpan.FromSeconds(1));
        if(!block.Success)yield break;
        using var json=JsonDocument.Parse(block.Groups[1].Value);
        foreach(var row in json.RootElement[0].EnumerateArray().Take(5)){
            if(row.GetArrayLength()<6 || row[4].ValueKind!=JsonValueKind.String || !row[2].TryGetInt32(out int stars))continue;
            var date=DateTimeOffset.FromUnixTimeSeconds(row[5][0].GetInt64());
            yield return $"★ {stars}/5   ·   {date:dd/MM/yyyy}\n{row[4].GetString()}";
        }
    }
    static List<string> PlayShots(string html){
        var list=new List<string>();
        foreach(Match m in Regex.Matches(html,"<img[^>]*alt=\"Captura de pantalla[^\"]*\"[^>]*>")){
            var url=Regex.Match(m.Value,"src=\"(https://play-lh\\.googleusercontent\\.com/[^\"]+)\"").Groups[1].Value;
            if(url.Length>0&&!list.Contains(url))list.Add(url);
        }
        return list;
    }
    static string Thumb(string url)=>url.Contains("play-lh.googleusercontent.com")?url.Split('=')[0]+"=s400":url;
    static string FullSize(string url)=>url.Contains("play-lh.googleusercontent.com")?url.Split('=')[0]+"=s1600":url;
    static async Task<List<string>> ReadmeShots(string repo,CancellationToken token){
        var list=new List<string>();
        string readme;
        try{readme=await Fetch($"https://raw.githubusercontent.com/{repo}/HEAD/README.md",token);}
        catch(Exception){return list;}
        foreach(Match m in Regex.Matches(readme,@"!\[[^\]]*\]\(\s*<?([^)\s>]+)>?\s*\)")){
            var path=m.Groups[1].Value.Trim('"','\'');
            if(path.StartsWith("data:"))continue;
            string url;
            if(path.StartsWith("http"))url=path;
            else url=$"https://raw.githubusercontent.com/{repo}/HEAD/"+path.TrimStart('.').TrimStart('/');
            if(!Regex.IsMatch(url,@"\.(png|jpe?g|webp)(\?.*)?$",RegexOptions.IgnoreCase)||list.Contains(url))continue;
            if(url.Contains("shields.io")||url.Contains("badge"))continue;
            list.Add(url);
            if(list.Count>=12)break;
        }
        return list;
    }
    static async Task<(List<string> shots,string icon)> FdroidPage(string url,CancellationToken token){
        var html=await Fetch(url,token);
        var icon=Regex.Match(html,"<img class=\"package-icon\"[^>]*src=\"([^\"]+)\"").Groups[1].Value;
        var found=new List<string>();
        foreach(Match m in Regex.Matches(html,"<li class=\"js_slide screenshot\"><img src=\"([^\"]+)\"")){
            var url2=m.Groups[1].Value;
            if(!found.Contains(url2))found.Add(url2);
        }
        return (found.Where(x=>x.Contains("tvScreenshots")).Concat(found.Where(x=>!x.Contains("tvScreenshots"))).ToList(),icon);
    }
    async Task Store(Option opt){
        Func<System.Windows.Input.Key,bool>? trap=null;
        var (win,body)=Sheet("Ficha · "+opt.Name,k=>trap?.Invoke(k)==true);
        var cancel=new CancellationTokenSource();
        var token=cancel.Token;
        win.Closed+=(_,_)=>{cancel.Cancel();cancel.Dispose();};
        var installed=tv.Apps.FirstOrDefault(x=>x.Id==opt.Id);
        var play=opt.Url.StartsWith("https://play.google.com/") && Regex.IsMatch(opt.Id,@"^[\w.]+$");
        var git=Regex.IsMatch(opt.Url,@"^https://github.com/[\w.-]+/[\w.-]+$");
        var fdroid=opt.Url.StartsWith("https://f-droid.org/") && Regex.IsMatch(opt.Id,@"^[\w.]+$");

        var icon=installed==null?Tile(opt.Name,72):AppTile(installed,72);
        var subtitle=Identity(body,icon,opt.Name,installed==null?opt.Info:"Instalada en tu Onn · "+installed.Version);
        var buttons=Add(body,new WrapPanel());
        if(installed!=null)
            Add(buttons,Btn("Abrir en el Onn",()=>TvCommand("monkey -p "+installed.Id+" -c android.intent.category.LEANBACK_LAUNCHER -c android.intent.category.LAUNCHER 1"),true));
        if(play){
            Add(buttons,Btn(installed==null?"Instalar en el Onn":"Ver en Google Play",async()=>{
                await TvCommand("am start -a android.intent.action.VIEW -d market://details?id="+opt.Id+" -p com.android.vending");
                MessageBox.Show(win,"Revisa la ficha en tu TV. Si Google Play ofrece la instalación, confírmala con el mando. Después pulsa Sincronizar en Windows.","Google Play en el Onn");
            },installed==null));
        }else{
            Add(buttons,Btn("Instalar APK local",()=>Pick(opt.Id.Length==0?null:opt.Id),installed==null));
            if(git)Add(buttons,Btn("Ver versiones",()=>Visit(opt.Url+"/releases")));
        }
        Add(buttons,Btn("Fuente original",()=>Visit(opt.Url)));
        Add(body,Label(play?"La instalación se confirma en Google Play en la TV. La disponibilidad depende del país y del dispositivo.":
            "Descarga un APK individual de la fuente oficial. Selecciónalo aquí para comprobar Android y ARM de 32 bits antes de confirmar. No se verifica la reputación del autor.",13,Muted)).Margin=new(3,8,0,0);

        var shots=new List<string>();
        Action showShot=()=>{},closeShot=()=>{};
        int shotIndex=0;
        var scroll=(ScrollViewer)win.Content;
        var stage=new Grid();
        win.Content=stage;
        stage.Children.Add(scroll);
        var overlay=new Grid{Visibility=Visibility.Collapsed,Background=Color("#E60A0A12")};
        overlay.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        overlay.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        stage.Children.Add(overlay);
        var topBar=new DockPanel{Margin=new(20,16,20,0)};
        var count=Add(topBar,Label("",15,Muted),Dock.Left);
        var close=Add(topBar,Btn("✕  Cerrar",()=>{closeShot();return Task.CompletedTask;}),Dock.Right);
        close.HorizontalAlignment=HorizontalAlignment.Right;
        Grid.SetRow(topBar,0);
        overlay.Children.Add(topBar);
        var mid=new DockPanel{Margin=new(14,10,14,14)};
        var prev=Add(mid,Btn("‹",()=>{shotIndex--;showShot();return Task.CompletedTask;}),Dock.Left);
        var next=Add(mid,Btn("›",()=>{shotIndex++;showShot();return Task.CompletedTask;}),Dock.Right);
        prev.Width=prev.Height=next.Width=next.Height=56;
        prev.FontSize=next.FontSize=32;prev.Padding=next.Padding=new(0);
        prev.VerticalAlignment=next.VerticalAlignment=VerticalAlignment.Center;
        prev.ToolTip="Captura anterior";next.ToolTip="Captura siguiente";
        var full=new Image{Stretch=Stretch.Uniform,MaxWidth=1040,MaxHeight=540,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var focusArea=new Grid{Children={full}};
        Add(mid,focusArea);
        Grid.SetRow(mid,1);
        overlay.Children.Add(mid);
        showShot=()=>{
            if(shots.Count==0)return;
            shotIndex=(shotIndex%shots.Count+shots.Count)%shots.Count;
            count.Text=$"{shotIndex+1} de {shots.Count} capturas";
            overlay.Visibility=Visibility.Visible;
            int mine=shotIndex;
            _=FetchBitmap(FullSize(shots[mine]),0,token,image=>full.Dispatcher.InvokeAsync(()=>{if(mine==shotIndex)full.Source=image;}));
        };
        closeShot=()=>{overlay.Visibility=Visibility.Collapsed;full.Source=null;};
        overlay.MouseLeftButtonUp+=(_,e)=>{if(e.OriginalSource==overlay)closeShot();};
        trap=k=>{
            if(overlay.Visibility!=Visibility.Visible)return false;
            if(k==System.Windows.Input.Key.Escape){closeShot();return true;}
            if(k==System.Windows.Input.Key.Left){shotIndex--;showShot();return true;}
            if(k==System.Windows.Input.Key.Right){shotIndex++;showShot();return true;}
            return true;
        };

        var gallery=Add(body,new StackPanel{Visibility=Visibility.Collapsed});
        Heading(gallery,"Capturas de la aplicación");
        var galleryCard=Block(gallery);
        var strip=Add(galleryCard,new WrapPanel());
        var galleryNote=Add(galleryCard,Label("",12,Muted));

        Heading(body,"Acerca de esta aplicación");
        var about=Block(body);
        var descLabel=Add(about,Label(opt.Detail));
        var meta=Add(about,Label("",14,Blue));
        var ratingLine=Add(about,Label("",14,Gold));

        var reviews=Add(body,new StackPanel());
        Heading(reviews,git?"Actividad de la comunidad":"Valoraciones y reseñas");
        var status=Add(reviews,Label("Consultando la fuente…",14,Muted));
        var comments=new List<string>();
        double score=0;long votes=0;bool described=false;
        try{
            if(play){
                var html=await Fetch(opt.Url,token);
                var script=Regex.Match(html,"<script type=\"application/ld\\+json\"[^>]*>(.*?)</script>",RegexOptions.Singleline);
                using var json=JsonDocument.Parse(script.Groups[1].Value);
                var root=json.RootElement;
                if(root.TryGetProperty("aggregateRating",out var rating)&&
                   double.TryParse(rating.GetProperty("ratingValue").ToString(),System.Globalization.CultureInfo.InvariantCulture,out var value)){
                    score=value;
                    long.TryParse(rating.GetProperty("ratingCount").ToString(),out votes);
                }
                if(installed==null && root.TryGetProperty("image",out var img) && img.ValueKind==JsonValueKind.String &&
                    Uri.TryCreate(img.GetString(),UriKind.Absolute,out var uri) && uri.Scheme=="https" && uri.Host=="play-lh.googleusercontent.com"){
                    await StoreIcon(uri,icon,token);
                }
                if(root.TryGetProperty("author",out var author) && author.TryGetProperty("name",out var authorName))
                    meta.Text="Desarrollador: "+authorName.GetString();
                if(root.TryGetProperty("description",out var desc) && desc.GetString() is string description){
                    var text=WebUtility.HtmlDecode(description).Trim();
                    descLabel.Text=text.Length>450?text[..450]+"…":text;
                    descLabel.Margin=new(0,9,0,0);
                    described=true;
                    Translate(descLabel,descLabel.Text,token);
                }
                shots.AddRange(PlayShots(html));
                comments.AddRange(Reviews(html));
                status.Text=comments.Count>0?"Reseñas publicadas en Google Play. Pueden corresponder a otros dispositivos.":"Google Play no publicó comentarios en esta ficha.";
            }else if(git){
                string repo=opt.Url["https://github.com/".Length..];
                using var json=JsonDocument.Parse(await Fetch($"https://api.github.com/repos/{repo}/issues?state=all&per_page=12",token));
                foreach(var issue in json.RootElement.EnumerateArray()){
                    if(issue.TryGetProperty("pull_request",out _))continue;
                    comments.Add($"#{issue.GetProperty("number")}   ·   {issue.GetProperty("created_at").GetDateTime():dd/MM/yyyy}\n{issue.GetProperty("title")}");
                    if(comments.Count==4)break;
                }
                status.Text=comments.Count==0?"No se encontraron incidencias recientes.":"Incidencias públicas de GitHub. No son valoraciones de tienda.";
                Add(reviews,Btn("Ver conversación en GitHub",()=>Visit(opt.Url+"/issues")));
                shots.AddRange(await ReadmeShots(repo,token));
            }else{
                status.Text="Esta fuente no proporciona reseñas verificables.";
                if(opt.Info.StartsWith("F-Droid") && Regex.IsMatch(opt.Id,@"^[\w.]+$")){
                    using var json=JsonDocument.Parse(await Fetch("https://f-droid.org/api/v1/packages/"+opt.Id,token));
                    var packages=json.RootElement.GetProperty("packages");
                    if(packages.GetArrayLength()>0)meta.Text="Versión publicada: "+packages[0].GetProperty("versionName").ToString();
                }
                if(fdroid){
                    var (fdShots,fdIcon)=await FdroidPage(opt.Url,token);
                    shots.AddRange(fdShots);
                    if(Uri.TryCreate(fdIcon,UriKind.Absolute,out var fdUri)&&fdUri.Scheme=="https")await Ornament(fdUri.AbsoluteUri,icon,144,token);
                }
            }
        }catch(Exception){status.Text="No se pudieron cargar todos los datos. Consulta la fuente original.";}
        if(!described)Translate(descLabel,opt.Detail,token);
        if(score>0){
            if(!subtitle.Text.Contains("★"))
                subtitle.Text+= $"   ·   {Stars(score)} {score.ToString("F1",es)}   ·   {votes.ToString("N0",es)} votos";
            ratingLine.Margin=new(0,7,0,0);
            ratingLine.Text=$"{Stars(score)}   {score.ToString("F1",es)} de 5   ·   {votes.ToString("N0",es)} votos en Google Play";
        }
        if(shots.Count>0){
            gallery.Visibility=Visibility.Visible;
            galleryNote.Text=$"{shots.Count} capturas   ·   pulsa una para ampliarla y usa ← → para recorrerlas";
            for(int i=0;i<shots.Count;i++){
                int at=i;
                var frame=new Border{Width=178,Height=100,CornerRadius=new(9),Background=Color("#26273A"),
                    BorderBrush=Color("#3A3B52"),BorderThickness=new(1),Margin=new(0,0,10,10),
                    Cursor=System.Windows.Input.Cursors.Hand,Child=new Image{Stretch=Stretch.Uniform}};
                frame.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;shotIndex=at;showShot();};
                frame.MouseEnter+=(_,_)=>frame.BorderBrush=Blue;
                frame.MouseLeave+=(_,_)=>frame.BorderBrush=Color("#3A3B52");
                strip.Children.Add(frame);
                _=FetchBitmap(Thumb(shots[at]),356,token,image=>frame.Dispatcher.InvokeAsync(()=>{
                    if(!token.IsCancellationRequested)frame.Child=new Image{Source=image,Stretch=Stretch.Uniform};
                }));
            }
        }
        foreach(var comment in comments){
            var parts=comment.Split('\n',2);
            var card=Block(reviews);
            Add(card,Label(parts[0],14,git?Blue:Gold));
            var line=Add(card,Label(parts[1],14));line.Margin=new(0,6,0,0);
            if(git)Translate(line,parts[1],token);
        }
        if(PreviewMode && win.IsVisible){
            Console.WriteLine($"Ficha {opt.Name}: {comments.Count} comentarios, {shots.Count} capturas");
            if(shots.Count>0){
                showShot();
                await Task.Delay(1500);
                Snapshot(win,"visor.png");
                closeShot();
            }
            await Task.Delay(shots.Count>0?900:2200);
            Snapshot(win,play?"ficha.png":git?"repositorio.png":"fdroid.png");win.Close();
        }
    }
}
