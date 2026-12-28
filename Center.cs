using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
using static System.Windows.Controls.Dock;

partial class Center {
    static Brush Color(string hex)=> (Brush)new BrushConverter().ConvertFromString(hex)!;
    static readonly Brush Ink=Color("#FAF9FF"),Muted=Color("#B5B5C8"),PanelBg=Color("#1B1C26"),Blue=Color("#C4ACFF"),Gold=Color("#FFBF78"),Night=Color("#111219");
    readonly Device tv=new();
    readonly DockPanel root=new(){Margin=new(24)};
    readonly TextBlock state=Label("Conectando…",13,Muted), storage=Label("",13,Gold), title=Label("Mis aplicaciones",23);
    readonly TextBox address=Input(""), query=Input("");
    readonly ListBox list=new(){Background=PanelBg,Foreground=Ink,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
    readonly StackPanel actions=new();
    readonly ProgressBar space=new(){Height=6,Maximum=100,Background=PanelBg,Foreground=Gold,BorderThickness=new(0),Margin=new(0,8,0,18)};
    bool busy;
    public bool PreviewMode;
    static TextBlock Label(string text,double size=15,Brush? color=null)=>new(){Text=text,FontSize=size,Foreground=color??Ink,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    static TextBox Input(string value)=>new(){Text=value,Padding=new(10,7,10,7),Background=PanelBg,Foreground=Ink,CaretBrush=Ink,BorderBrush=Color("#465879"),VerticalContentAlignment=VerticalAlignment.Center};
    static T Add<T>(Panel parent,T element,Dock dock=Dock.Top) where T:UIElement{
        DockPanel.SetDock(element,dock);parent.Children.Add(element);return element;
    }
    static Button Btn(string text,Func<Task> click,bool primary=false){
        var b=new Button{Content=text,Foreground=primary?Night:Ink,Background=primary?Blue:Color("#2C2D3B"),FontWeight=FontWeights.SemiBold,Padding=new(10,7,10,7),Margin=new(3),MinHeight=36,Cursor=System.Windows.Input.Cursors.Hand};
        b.Click+=async(_,_)=>{try{await click();}catch(Exception ex){MessageBox.Show(ex.Message[..Math.Min(900,ex.Message.Length)],"Onn Control Center");}};
        return b;
    }
    public Center(){
        Title="Onn Control Center"; Width=1160; Height=842; MinWidth=905; MinHeight=570;
        MaxHeight=SystemParameters.WorkArea.Height;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Night;Foreground=Ink; FontFamily=new("Segoe UI Variable Text, Segoe UI");FontSize=14;Content=root;
        LayoutCenter();
        query.TextChanged+=(_,_)=>Filter();list.SelectionChanged+=(_,_)=>Details();
        Closed+=(_,_)=>{
            search?.Cancel();
            if(mirror is {HasExited:false})mirror.CloseMainWindow();
        };
        Loaded+=async(_,_)=>{
            if(!PreviewMode){
                await Work(Refresh);
                if(Environment.GetCommandLineArgs().Contains("--board") && tv.Transport!=""){
                    try{await EditBoard();}catch(Exception ex){MessageBox.Show(ex.Message,Title);}
                }
                if(Environment.GetCommandLineArgs().Contains("--mirror") && tv.Transport!=""){
                    try{await Mirror();}catch(Exception ex){MessageBox.Show(ex.Message,Title);}
                }
                return;
            }
            await Refresh();
            if(Environment.GetCommandLineArgs().Contains("--test-board")){
                await EditBoard();Close();return;
            }
            if(Environment.GetCommandLineArgs().Contains("--test-video")){
                video=(1,false,false);
                var first=Mirror();
                await Task.Delay(3800);
                if(mirror==null || !liveText.Contains("1280x720"))throw new Exception("No se recibió vídeo HD");
                video=(5,true,true);
                await RestartMirror();
                await first;
                if(!liveText.StartsWith("1920x")||!liveText.Contains("25 Mbps"))throw new Exception("Cambio de perfil fallido");
                Console.WriteLine("Cambio HD a máximo con audio duplicado y pantalla completa: OK");
                Close();return;
            }
            query.Text="no_such_package";
            if(list.Items.Count!=0)throw new Exception("Filtro");
            query.Text="";
            if(list.Items.Count!=tv.Apps.Count)throw new Exception("Lista");
            await pending;
            if(alternatives.Children.Count<4)throw new Exception("Faltan alternativas");
            Snapshot(this,"preview.png");
            var more=alternatives.Children[^1] as Button;
            if(more?.Content.ToString()=="Mostrar más alternativas"){
                int count=alternatives.Children.Count;
                more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(alternatives.Children.Count<=count)throw new Exception("Paginación sin resultados");
                Console.WriteLine("Mostrar más: OK");
            }
            await Diagnose(tv.Apps.First(x=>x.Id=="com.apple.atve.androidtv.appletv"));
            var streaming=recent["streaming"].results;
            await Store(streaming.First(x=>x.Id=="com.tubitv"));
            var repo=streaming.FirstOrDefault(x=>x.Comments!=null);
            if(repo!=null)await Store(repo);
            var fd=streaming.FirstOrDefault(x=>x.Info.StartsWith("F-Droid"));
            if(fd!=null){await Store(fd);Console.WriteLine($"Ficha F-Droid {fd.Name}: OK");}
            var (probe,probeIcon)=await FdroidPage("https://f-droid.org/es/packages/org.jellyfin.androidtv/",CancellationToken.None);
            if(probe.Count==0||!probeIcon.Contains("f-droid.org"))throw new Exception("Galería F-Droid");
            Console.WriteLine($"F-Droid galería: {probe.Count} capturas, icono oficial");
            await Mirror();Snapshot(remoteWindow!,"remote.png");remoteWindow!.Close();
            query.Text="Player Pro";
            await pending;
            Snapshot(this,"player.png");
            Width=MinWidth;Height=MinHeight;query.Text="SmartTube estable";
            await pending;
            Snapshot(this,"compact.png");
            var explorer=new Explorer(this,"");explorer.Show();
            Snapshot(explorer,"explorer.png");explorer.Close();Close();
        };
        AllowDrop=true;
        Drop+=async(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length==1) await InstallFile(files[0]);};
    }
    static void Snapshot(Window window,string path){
        window.UpdateLayout();
        var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
        image.Render(window);
        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using var file=File.Create(path);encoder.Save(file);
    }
    async Task Work(Func<Task> task){
        if(busy)return;
        busy=true;root.IsEnabled=false;
        try{await task();}
        catch(Exception ex){state.Text="Operación interrumpida · Vuelve a sincronizar";MessageBox.Show(this,ex.Message[..Math.Min(ex.Message.Length,800)],Title);}
        finally{busy=false;root.IsEnabled=true;}
    }
    async Task Refresh(){
        state.Text="Buscando el Onn…";tv.Address=address.Text.Trim();
        tv.Apps.Clear();Filter();storage.Text="";space.Value=0;
        await tv.Load();address.Text=tv.Address;
        try{await LoadIcons();}catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
        if(PreviewMode)Console.WriteLine($"Iconos originales: {images.Count}/{tv.Apps.Count}");
        state.Text=$"Sincronizado a las {DateTime.Now:HH:mm}   ·   {tv.Abi.Split(',')[0]}";
        state.ToolTip=$"Android API {tv.Api} · {tv.Ram} MiB RAM";
        space.Value=100.0*(tv.Total-tv.Free)/tv.Total;
        storage.Text=tv.Free<1024?$"Poco espacio · {tv.Free} MiB libres":$"{tv.Free} MiB libres de {tv.Total} MiB";
        storage.ToolTip=$"{space.Value:F0} % usado de {tv.Total} MiB";
        Filter();
    }
    void Filter(){
        list.Items.Clear();
        foreach(var app in tv.Apps.Where(a=>(a.Name+" "+a.Id).Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
            var row=new DockPanel{Margin=new(12,9,12,9)};
            var version=Add(row,Label(app.Version,13,Muted),Right);
            version.MaxWidth=130;version.ToolTip=app.Version;
            version.TextWrapping=TextWrapping.NoWrap;version.TextTrimming=TextTrimming.CharacterEllipsis;
            Add(row,AppTile(app,40),Dock.Left).Margin=new(0,0,14,0);
            var text=Add(row,new StackPanel());
            Add(text,Label(app.Name,16)).FontWeight=FontWeights.SemiBold;
            Add(text,Label(app.Source+"   ·   "+app.Date,13,Muted));
            var item=new ListBoxItem{Content=row,Tag=app,ToolTip=app.Id};
            item.MouseDoubleClick+=async(_,_)=>{
                if(app.Source=="Google Play")await Store(Play(app.Name,app.Id,"Instalada en el Onn · "+app.Version));
                else await Diagnose(app);
            };
            System.Windows.Automation.AutomationProperties.SetName(item,app.Name+" "+app.Version);
            list.Items.Add(item);
        }
        title.Text=list.Items.Count==0?"Sin resultados":$"Mis apps  ·  {list.Items.Count}";
        if(list.Items.Count>0)list.SelectedIndex=0;else Details();
    }
    void Details(){
        side.ScrollToTop();
        actions.Children.Clear();
        search?.Cancel();alternatives.Children.Clear();
        if(list.SelectedItem is not ListBoxItem {Tag:Installed a}){
            Add(actions,Label(tv.Apps.Count>0?"Prueba otro nombre o borra el filtro.":"Sincroniza para ver tus apps.",14,Muted));
            return;
        }
        var head=Add(actions,new DockPanel{Margin=new(3,0,3,13)});
        Add(head,AppTile(a,48),Dock.Left).Margin=new(0,0,12,0);
        var copy=Add(head,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
        Add(copy,Label(a.Name,19)).FontWeight=FontWeights.SemiBold;
        Add(copy,Label(a.Id,12,Muted));
        var grid=Add(actions,new UniformGrid{Columns=2});
        void Command(string text,string cmd)=>Add(grid,Btn(text,()=>Work(async()=>{
            await tv.Verify();var res=await tv.Shell(cmd);
            if(res.Contains("Error")||res.Contains("unable to resolve"))MessageBox.Show(res);
        }),text=="Abrir"));
        Command("Abrir","monkey -p "+a.Id+" -c android.intent.category.LEANBACK_LAUNCHER -c android.intent.category.LAUNCHER 1");
        Command("Ajustes en TV","am start -a android.settings.APPLICATION_DETAILS_SETTINGS -d package:"+a.Id);
        Add(grid,Btn("Diagnosticar",()=>Diagnose(a)));
        Add(grid,Btn("Volver a buscar",()=>{FindAlternatives(a,true);return Task.CompletedTask;}));
        Add(grid,Btn("Forzar cierre",()=>Work(async()=>{
            if(!Confirm("¿Cerrar "+a.Name+"? Se interrumpirá la reproducción."))return;
            await tv.Verify();await tv.Shell("am","force-stop",a.Id);
        })));
        if(a.Source=="Google Play")Command("Ver en Play","am start -a android.intent.action.VIEW -d market://details?id="+a.Id+" -p com.android.vending");
        else Add(grid,Btn("Actualizar APK",()=>Pick(a.Id)));
        if(a.Id=="org.smarttube.stable")Add(actions,Btn("Buscar versión estable en GitHub",()=>Work(()=>Stable(a))));
        FindAlternatives(a);
    }
    bool Confirm(string message)=>MessageBox.Show(this,message,Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    async Task Stable(Installed app){
        const string repo="https://github.com/yuliskov/SmartTube/releases/latest";
        using var client=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromSeconds(15)};
        client.DefaultRequestHeaders.UserAgent.ParseAdd("OnnControlCenter/1.0");
        var json=await client.GetStringAsync("https://api.github.com/repos/yuliskov/SmartTube/releases/latest");
        using var doc=System.Text.Json.JsonDocument.Parse(json);
        var release=doc.RootElement.GetProperty("tag_name").GetString()!;
        var status="Compara las versiones manualmente.";
        if(Version.TryParse(app.Version,out var local) && Version.TryParse(release.TrimEnd('s'),out var latest))
            status=latest>local?"Hay una versión más reciente.":"No se encontró una versión más reciente.";
        if(Confirm($"SmartTube estable\nInstalada: {app.Version}\nPublicada: {release}\n{status}\n\n¿Abrir la publicación en el navegador de Windows?"))
            Process.Start(new ProcessStartInfo(repo){UseShellExecute=true});
    }
    Task Install()=>Pick(null);
    Task Pick(string? expected){
        var picker=new OpenFileDialog{Filter="Aplicación Android|*.apk"};
        return picker.ShowDialog(this)==true?InstallFile(picker.FileName,expected):Task.CompletedTask;
    }
    Task InstallFile(string path,string? expected=null)=>Work(async()=>{
        if(!path.EndsWith(".apk",StringComparison.OrdinalIgnoreCase))throw new Exception("Selecciona un archivo .apk individual.");
        await tv.Verify();
        using var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        var info=await tv.Inspect(path);
        if(expected!=null && !Device.ForPackage(info,expected))
            throw new Exception("El APK no corresponde a la aplicación seleccionada. Se canceló la actualización.");
        if(!Confirm($"{Path.GetFileName(path)}\n{info}\n\nSe verificaron arquitectura declarada y Android mínimo. No se ha verificado el origen ni el uso con mando. Android comprobará la firma al instalar.\n\n¿Instalar o actualizar este paquete en tu Onn?"))return;
        await tv.Install(path);MessageBox.Show("Instalación completada.");await Refresh();
    });
}
