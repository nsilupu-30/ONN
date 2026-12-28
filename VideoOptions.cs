using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;

partial class Center {
    internal record Profile(string Title,int Width,int Rate,int Limit);
    internal static readonly Profile[] Profiles=[
        new("Ahorro",1280,4,30),new("Fluido",1280,10,30),new("Intermedio",1600,12,30),
        new("Equilibrado",1920,8,30),new("Alta",1920,16,60),new("Máxima",1920,25,60)
    ];
    static readonly string videoFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OnnControlCenter","video.txt");
    static (int profile,bool audio,bool full) LoadVideo(){
        try{
            var fields=File.ReadAllText(videoFile).Split(',');
            if(fields.Length==3 && int.TryParse(fields[0],out var idx) && idx>=0 && idx<Profiles.Length)
                return (idx,fields[1]=="True",fields[2]=="True");
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return (1,false,false);
    }
    (int profile,bool audio,bool full) video=LoadVideo();
    TextBlock? telemetry;
    string liveText="Sin transmisión";
    void Live(string text){
        liveText=text;
        if(telemetry!=null)telemetry.Text=text;
    }
    internal static string? Fps(string line){
        var m=Regex.Match(line,@"\b(\d+)\s+fps\b",RegexOptions.IgnoreCase);
        return m.Success?m.Groups[1].Value:null;
    }
    void VideoOptions(StackPanel remote){
        Add(remote,Label("Calidad de transmisión",17)).Margin=new(3,5,0,3);
        telemetry=Add(remote,Label(liveText,14,Good));telemetry.Margin=new(3,0,0,5);
        var selected=video.profile;
        var grid=Add(remote,new System.Windows.Controls.Primitives.UniformGrid{Columns=2});
        for(var i=0;i<Profiles.Length;i++){
            int index=i;
            var profile=Profiles[i];
            var label=new StackPanel();
            Add(label,Label(profile.Title,14));
            Add(label,Label($"{profile.Width*9/16}p · {profile.Rate} Mbps",12,Muted));
            var choice=Add(grid,new RadioButton{Content=label,IsChecked=i==selected,VerticalContentAlignment=VerticalAlignment.Center,
                Margin=new(4,3,0,3),ToolTip=$"Hasta {profile.Limit} FPS, según el Onn y el contenido"});
            choice.Checked+=(_,_)=>selected=index;
        }
        var audio=Add(remote,new CheckBox{Content="Duplicar audio en la PC",Foreground=Ink,IsChecked=video.audio,Margin=new(4,8,0,4)});
        var full=Add(remote,new CheckBox{Content="Pantalla completa · F11 en el vídeo",Foreground=Ink,IsChecked=video.full,Margin=new(4,3,0,7)});
        Add(remote,Btn("Aplicar y ver TV",async()=>{
            if(startingMirror)return;
            var next=(profile:selected,audio:audio.IsChecked==true,full:full.IsChecked==true);
            Directory.CreateDirectory(Path.GetDirectoryName(videoFile)!);
            File.WriteAllText(videoFile,$"{next.profile},{next.audio},{next.full}");
            video=next;
            await RestartMirror();
        },true));
    }
}
