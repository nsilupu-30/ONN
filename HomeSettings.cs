using System.Windows;
using System.Windows.Controls;

partial class Center {
    Window? homeEditor;
    Task OpenHomeSettings(){
        if(homeEditor!=null){homeEditor.Activate();return Task.CompletedTask;}
        var panel=new StackPanel{Margin=new(22)};
        var win=homeEditor=new Window{
            Title="Personalizar inicio de Google TV",
            Owner=this,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Night,
            Width=560,
            SizeToContent=SizeToContent.Height,
            ResizeMode=ResizeMode.NoResize,
            Content=panel,
            FontSize=14,
            FontFamily=FontFamily
        };
        win.Closed+=(_,_)=>homeEditor=null;

        Add(panel,Label("Inicio original de Google TV",22));
        var hint=Add(panel,Label("Usa las opciones nativas del Onn sin reemplazar el launcher ni instalar apps extra.",13,Muted));
        hint.Margin=new(0,4,0,16);

        void Action(string title,string desc,Func<Task> run,bool primary=false){
            var box=new DockPanel{Margin=new(0,0,0,10)};
            Add(box,Btn(title,run,primary),Dock.Right).MinWidth=160;
            var info=new StackPanel{Margin=new(0,0,14,0)};
            Add(info,Label(title,14));
            Add(info,Label(desc,12,Muted)).TextWrapping=TextWrapping.Wrap;
            Add(box,info);
            Add(panel,Surface(box,12)).Margin=new(0,0,0,8);
        }

        Action("Ir a Inicio","Muestra la pantalla principal original de Google TV.",()=>TvCommand("input keyevent 3"),true);
        Action("Ajustes del sistema","Abre Configuración para entrar en Cuentas y acceso > Tus servicios o modo Solo aplicaciones.",()=>TvCommand("am start -a android.settings.SETTINGS"));
        Action("Mantener OK (Mover)","Envía una pulsación larga de OK sobre la app o tarjeta enfocada en la TV.",()=>TvCommand("input keyevent --longpress 23"));
        Action("Abrir Mi cartelera (editor)","Abre el editor de filas guardado en Windows por si quieres consultarlo o editarlo.",EditBoard);

        win.Show();
        return Task.CompletedTask;
    }
}
