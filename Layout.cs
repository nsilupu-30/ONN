using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;
using static System.Windows.Controls.Dock;

partial class Center {
    readonly ScrollViewer side=new(){Width=342,Margin=new(22,0,0,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    static Border Tile(string name,int size){
        var (symbol,shade)=name switch {
            "Apple TV"=>("tv","#393943"),"Aptoide"=>("A","#F45B22"),"Aptoide TV"=>("A","#DD394B"),
            "BubbleUPnP"=>("◎","#097DB1"),"Chrome"=>("C","#18725F"),"Crunchyroll"=>("C","#DA5400"),
            "Disney+"=>("D+","#1C4793"),"Hulu"=>("h","#167054"),"Max"=>("M","#3145E8"),
            "Player Pro"=>("P","#5840B1"),"Pluto TV"=>("pl","#7E3699"),"SmartTube Beta"=>("β","#AF335A"),
            "SmartTube estable" or "YouTube TV"=>("▶","#DB253C"),"Prime Video"=>("pv","#126699"),
            "NetMirror"=>("N","#B21B3A"),"Kodi"=>("K","#1184B5"),"VLC"=>("V","#DD580E"),
            _=>(name.StartsWith("com.")?"◇":name[..1].ToUpperInvariant(),"#495371")
        };
        var glyph=Label(symbol,size*.47);
        glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.FontWeight=FontWeights.Bold;
        return new Border{Width=size,Height=size,CornerRadius=new(size*.26),Background=Color(shade),Child=glyph,VerticalAlignment=VerticalAlignment.Center};
    }
    static Border Surface(UIElement content,int pad=16)=>new(){Background=PanelBg,CornerRadius=new(17),Padding=new(pad),Child=content};
    static Button IconButton(string glyph,string caption,Func<Task> run,bool primary=false){
        var b=Btn(caption,run,primary);
        var line=new StackPanel{Orientation=Orientation.Horizontal};
        Add(line,Label(glyph,16,b.Foreground)).FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets");
        if(caption.Length>0)Add(line,Label(caption,14,b.Foreground)).Margin=new(9,0,0,0);
        b.Content=line;AutomationProperties.SetName(b,caption);return b;
    }
    void LayoutCenter(){
        var bar=Add(root,new DockPanel{Margin=new(0,0,0,17)});
        Add(bar,IconButton("\uE710","Instalar APK",Install,true),Dock.Right).ToolTip="También puedes arrastrar un APK a la ventana";
        Add(bar,IconButton("\uE774","Explorar apps",()=>{new Explorer(this,"").Show();return Task.CompletedTask;}),Dock.Right);
        Add(bar,IconButton("\uE765","Control remoto",ShowRemote),Dock.Right);
        Add(bar,IconButton("\uE7F4","Ver TV",Mirror,true),Dock.Right).ToolTip="Ver la pantalla y ordenar las apps del Onn";
        Add(bar,Btn("Inicio TV",OpenHomeSettings),Dock.Right).ToolTip="Personalizar el inicio original de Google TV";
        Add(bar,Label("onn.",32,Blue),Dock.Left).FontWeight=FontWeights.Black;
        var brand=Add(bar,Label("Control Center",21));brand.Margin=new(13,4,0,0);
        SizeChanged+=(_,_)=>brand.Visibility=ActualWidth<1030?Visibility.Collapsed:Visibility.Visible;

        var strip=new DockPanel();
        Add(root,Surface(strip,18)).Margin=new(0,0,0,19);
        var connection=Add(strip,new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center},Dock.Right);
        address.Width=159;address.Height=38;address.ToolTip="IP y puerto de depuración inalámbrica";
        AutomationProperties.SetName(address,"IP y puerto de depuración inalámbrica");
        Add(connection,address);
        Add(connection,IconButton("\uE72C","Sincronizar",()=>Work(Refresh))).Margin=new(8,0,0,0);
        var disk=Add(strip,new StackPanel{Width=192,Margin=new(12,0,26,0),VerticalAlignment=VerticalAlignment.Center},Dock.Right);
        Add(disk,storage);space.Margin=new(0,8,0,0);space.Height=5;space.BorderThickness=new(0);space.Background=Color("#41404D");
        Add(disk,space);
        var screen=Add(strip,Label("\uE7F4",28,Blue),Dock.Left);
        screen.FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets");screen.Margin=new(0,0,15,0);
        var device=Add(strip,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
        Add(device,Label("Onn 4K Streaming Box",17)).FontWeight=FontWeights.SemiBold;
        Add(device,state);

        var tools=new StackPanel();
        side.Content=tools;
        Add(root,side,Dock.Right);
        SizeChanged+=(_,_)=>side.Width=Math.Clamp(ActualWidth*.33,342,510);
        Add(tools,Surface(actions));
        Add(tools,alternatives).Margin=new(0,16,0,0);
        var header=Add(root,new DockPanel{Margin=new(0,0,0,12)});
        query.Width=186;query.ToolTip="Buscar por nombre o paquete";
        AutomationProperties.SetName(query,"Buscar aplicaciones");
        Add(header,query,Dock.Right);Add(header,Label("Buscar   ",14,Muted),Dock.Right);
        Add(header,title).FontWeight=FontWeights.SemiBold;
        list.Background=Night;
        Add(root,list);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
    }
    Window? remoteWindow;
    Task ShowRemote(){
        if(remoteWindow==null){
            remoteWindow=new Window{Title="Control remoto · Onn 4K",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
                Width=360,MaxHeight=SystemParameters.WorkArea.Height,SizeToContent=SizeToContent.Height,Background=Night,Foreground=Ink,FontFamily=FontFamily,
                Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=Surface(Remote(),16)}};
            remoteWindow.Closed+=(_,_)=>remoteWindow=null;
            remoteWindow.PreviewKeyDown+=async(_,e)=>{
                if(e.OriginalSource is CheckBox or RadioButton)return;
                if(e.Key==System.Windows.Input.Key.Enter && e.OriginalSource is Button)return;
                var code=e.Key.ToString() switch{"Up"=>19,"Down"=>20,"Left"=>21,"Right"=>22,"Back"=>4,"Home"=>3,"Return"=>23,_=>0};
                if(e.Key==System.Windows.Input.Key.Escape){remoteWindow?.Close();return;}
                if(code==0)return;
                e.Handled=true;await Work(async()=>{await tv.Verify();await tv.Shell("input","keyevent",code.ToString());});
            };
            remoteWindow.Show();
        }else remoteWindow.Activate();
        return Task.CompletedTask;
    }
    StackPanel Remote(){
        var remote=new StackPanel();
        Add(remote,Label("Control remoto",18)).FontWeight=FontWeights.SemiBold;
        Button Key(string glyph,string name,int code){
            var b=IconButton(glyph,"",()=>Work(async()=>{await tv.Verify();await tv.Shell("input","keyevent",code.ToString());}));
            b.ToolTip=name;AutomationProperties.SetName(b,name);return b;
        }
        var pad=Add(remote,new Grid{Margin=new(0,9,0,8),Height=146});
        Add(pad,new Border{CornerRadius=new(73),Width=146,Height=146,Background=Color("#303241")});
        void Put(Button b,double x,double y){
            b.Width=42;b.Height=38;b.Padding=new(0);b.Background=Brushes.Transparent;
            b.HorizontalAlignment=HorizontalAlignment.Center;b.VerticalAlignment=VerticalAlignment.Center;
            b.RenderTransform=new TranslateTransform(x,y);Add(pad,b);
        }
        Put(Key("\uE70E","Arriba",19),0,-49);Put(Key("\uE70D","Abajo",20),0,49);
        Put(Key("\uE76B","Izquierda",21),-49,0);Put(Key("\uE76C","Derecha",22),49,0);
        var ok=Add(pad,Btn("OK",()=>Work(async()=>{await tv.Verify();await tv.Shell("input keyevent 23");}),true));
        ok.Width=54;ok.Height=54;
        var back=Add(pad,Key("\uE72B","Atrás",4));back.HorizontalAlignment=HorizontalAlignment.Left;back.VerticalAlignment=VerticalAlignment.Center;
        var home=Add(pad,Key("\uE80F","Inicio",3));home.HorizontalAlignment=HorizontalAlignment.Right;home.VerticalAlignment=VerticalAlignment.Center;
        var playback=Add(remote,new UniformGrid{Columns=5});
        Add(playback,Key("\uE993","Bajar volumen",25));Add(playback,Key("\uE892","Anterior",88));
        Add(playback,Key("\uE768","Reproducir o pausar",85));Add(playback,Key("\uE893","Siguiente",87));Add(playback,Key("\uE995","Subir volumen",24));
        Add(remote,Label("Ordenar apps en Google TV",16)).Margin=new(3,10,0,3);
        var organize=Add(remote,new UniformGrid{Columns=2});
        Add(organize,Btn("Ir al inicio",()=>Work(()=>TvCommand("input keyevent 3"))));
        Add(organize,Btn("Mantener OK",()=>Work(()=>TvCommand("input keyevent --longpress 23")),true));
        Add(remote,Label("Tus apps → Mantener OK → Mover → ← / → → OK y Listo.",12,Muted)).Margin=new(3,5,3,8);
        VideoOptions(remote);
        return remote;
    }
}
