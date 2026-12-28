using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Center {
    (Window window,StackPanel body) Sheet(string title,Func<System.Windows.Input.Key,bool>? keys=null){
        var body=new StackPanel{Margin=new(24,18,24,24)};
        var win=new Window{Owner=this,Title=title,Width=670,Height=735,MaxHeight=SystemParameters.WorkArea.Height,
            MinWidth=490,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Night,
            Foreground=Ink,FontSize=14,FontFamily=FontFamily,Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        win.PreviewKeyDown+=(_,e)=>{
            if(keys?.Invoke(e.Key)==true){e.Handled=true;return;}
            if(e.Key==System.Windows.Input.Key.Escape)win.Close();
        };
        win.Show();
        return (win,body);
    }
    static void Heading(StackPanel panel,string title){
        Add(panel,Label(title,18)).FontWeight=FontWeights.SemiBold;
        ((TextBlock)panel.Children[^1]).Margin=new(0,18,0,9);
    }
    static StackPanel Block(StackPanel panel){
        var box=new StackPanel();
        Add(panel,Surface(box,15)).Margin=new(0,0,0,7);return box;
    }
    static TextBlock Identity(StackPanel body,FrameworkElement icon,string name,string subtitle){
        var head=Add(body,new DockPanel{Margin=new(0,4,0,18)});
        Add(head,icon,Dock.Left).Margin=new(0,0,16,0);
        var copy=Add(head,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
        Add(copy,Label(name,24)).FontWeight=FontWeights.SemiBold;
        return Add(copy,Label(subtitle,14,Muted));
    }
    static readonly Brush Good=Color("#83DEBC"),Alert=Color("#FF9CA9");
    internal static string Reason(int code,string sub)=>code switch{
        4=>"Fallo de la aplicación",5=>"Fallo de código nativo",6=>"La aplicación dejó de responder",
        12=>"Error al iniciar",3=>"Android necesitaba liberar memoria RAM",9=>"Uso excesivo de recursos",
        10 or 11=>"Cierre solicitado por el usuario",1=>"La aplicación terminó por sí misma",
        13 when sub=="TOO MANY EMPTY PROCS"=>"Android retiró un proceso vacío",
        13=>"Cierre gestionado por Android",14 or 15=>"Cambio o actualización de la app",
        _=>"Cierre sin causa concluyente"
    };
    internal static bool Fault(int code)=>code is 4 or 5 or 6 or 12;
    async Task TvCommand(string cmd){
        await tv.Verify();
        var result=await tv.Shell(cmd);
        if(result.Contains("Error",StringComparison.OrdinalIgnoreCase)||result.Contains("unable to resolve"))
            throw new Exception("Android TV no pudo abrir esa pantalla. Comprueba que esté disponible en el Onn.");
    }
    async Task Diagnose(Installed app){
        var (win,body)=Sheet("Diagnóstico · "+app.Name);
        Identity(body,AppTile(app,60),app.Name,$"Diagnóstico   ·   Versión {app.Version}");
        var loading=Add(body,Label("Leyendo el historial de Android…",15,Muted));
        try{
            await tv.Verify();
            var raw=await tv.Shell("dumpsys","activity","exit-info",app.Id);
            var disk=Regex.Split((await tv.Shell("df -k /data | tail -1")).Trim(),@"\s+");
            int free=int.Parse(disk[3])/1024;
            var rows=Regex.Matches(raw,@"timestamp=(.{19})[^\n]*\n\s*process=\S+ reason=(\d+) \(([^)]+)\)(?: subreason=\d+ \(([^)]+)\))?")
                .Take(12).Select(m=>(date:m.Groups[1].Value,code:int.Parse(m.Groups[2].Value),sub:m.Groups[4].Value,raw:m.Value)).ToList();
            if(!win.IsVisible)return;
            body.Children.Remove(loading);
            int faults=rows.Count(x=>Fault(x.code));
            var summary=Block(body);
            Add(summary,Label(rows.Count==0?"Sin historial disponible":faults>0?$"Fallos registrados: {faults}":"Sin fallos confirmados",20,rows.Count==0?Muted:faults>0?Alert:Good)).FontWeight=FontWeights.SemiBold;
            Add(summary,Label(rows.Count==0?"Abre la app, reproduce el problema y vuelve a analizar.":
                rows.All(x=>x.code==13&&x.sub=="TOO MANY EMPTY PROCS")?"Android retiró procesos vacíos en segundo plano. Es normal y no requiere reparación.":
                $"Se revisaron {rows.Count} cierres recientes. Los cierres del sistema no demuestran un fallo de reproducción.",14,Muted)).Margin=new(0,5,0,9);
            Add(summary,Label($"{free} MiB libres en el Onn"+(free<1024?"   ·   Poco espacio":""),14,free<1024?Gold:Good));
            Heading(body,"Qué puedes hacer");
            void Advice(string text)=>Add(body,Label("•   "+text,14)).Margin=new(0,0,0,6);
            if(rows.Any(x=>x.code==6))Advice("Si se congela, cierra la app y vuelve a abrirla. Si continúa, borra solo la caché desde Ajustes.");
            if(rows.Any(x=>x.code is 4 or 5 or 12))Advice("Revisa si hay una actualización oficial. Si el fallo se repite, informa al desarrollador con la versión y hora del cierre.");
            if(rows.Any(x=>x.code is 3 or 9))Advice("Cierra las apps que no uses y reinicia el Onn si sigue lento.");
            if(free<1024)Advice("Antes de actualizar, revisa el almacenamiento. Evita borrar datos si quieres conservar tus sesiones.");
            if(faults==0)Advice("Si el vídeo falla, prueba otro título y otra app para distinguir un problema de red de uno del servicio.");
            var buttons=Add(body,new WrapPanel());
            Add(buttons,Btn("Ajustes de la app",()=>TvCommand("am start -a android.settings.APPLICATION_DETAILS_SETTINGS -d package:"+app.Id),true));
            Add(buttons,Btn("Almacenamiento",()=>TvCommand("am start -a android.settings.INTERNAL_STORAGE_SETTINGS")));
            Add(buttons,Btn("Repetir análisis",()=>{win.Close();return Diagnose(app);}));
            Heading(body,$"Historial de cierres  ·  {rows.Count}");
            foreach(var group in rows.GroupBy(x=>Reason(x.code,x.sub)).OrderByDescending(g=>Fault(g.First().code))){
                var entry=group.First();
                var history=Block(body);
                var line=Add(history,new DockPanel());
                Add(line,Label("× "+group.Count(),16,Blue),Dock.Right);
                Add(line,Label(group.Key,15,Fault(entry.code)?Alert:Ink)).FontWeight=FontWeights.SemiBold;
                Add(history,Label("Último registro: "+entry.date,13,Muted)).Margin=new(0,4,0,6);
                var logs=Add(history,new StackPanel{Visibility=Visibility.Collapsed});
                foreach(var log in group)Add(logs,Label(log.date,13,Muted)).ToolTip=log.raw;
                Button? toggle=null;
                toggle=Add(history,Btn("Ver fechas",()=>{
                    logs.Visibility=logs.IsVisible?Visibility.Collapsed:Visibility.Visible;
                    toggle!.Content=logs.Visibility==Visibility.Visible?"Ocultar fechas":"Ver fechas";
                    return Task.CompletedTask;
                }));
            }
        }catch(Exception ex){loading.Text="No se pudo leer el diagnóstico. Sincroniza el Onn y vuelve a intentarlo.\n"+ex.Message;}
        if(PreviewMode && win.IsVisible){Snapshot(win,"diagnostico.png");win.Close();}
    }
}
