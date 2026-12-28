using System.Windows;
class Program {
    [STAThread]
    static void Main(string[] args){
        if(args.Contains("--check")){Checks.Run().GetAwaiter().GetResult();return;}
        var app=new Application();
        app.Resources.Source=new Uri("Theme.xaml",UriKind.Relative);
        var window=new Center();
        if(args.Contains("--preview"))window.PreviewMode=true;
        app.Run(window);
    }
}
partial class Center:Window {}
