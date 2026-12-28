using System.IO;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;

partial class Center {
    readonly Dictionary<string,BitmapImage> images=new();
    async Task LoadIcons(){
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OnnControlCenter","icons");
        Directory.CreateDirectory(folder);
        string PathFor(Installed app)=>Path.Combine(folder,app.Id+"-"+string.Concat(app.Date.Where(char.IsDigit))+".txt");
        var missing=tv.Apps.Where(a=>!File.Exists(PathFor(a))).ToDictionary(a=>a.Id);
        if(missing.Count>0){
            var output=await tv.ReadIcons(missing.Keys.ToArray());
            foreach(var row in output.Split('\n')){
                var parts=row.Trim().Split('|');
                if(parts.Length==3 && missing.TryGetValue(parts[0],out var app))
                    File.WriteAllText(PathFor(app),row.Trim());
            }
        }
        images.Clear();
        for(int i=0;i<tv.Apps.Count;i++){
            var app=tv.Apps[i];
            var path=PathFor(app);
            if(!File.Exists(path))continue;
            try{
                var parts=File.ReadAllText(path).Split('|');
                using var data=new MemoryStream(Convert.FromBase64String(parts[2]));
                var icon=new BitmapImage();
                icon.BeginInit();icon.CacheOption=BitmapCacheOption.OnLoad;icon.StreamSource=data;icon.EndInit();icon.Freeze();
                images[app.Id]=icon;
                if(parts[1].Length>0 && app.Id is not ("org.smarttube.stable" or "com.liskovsoft.smarttubetv.beta"))
                    tv.Apps[i]=app with{Name=parts[1]};
            }catch(Exception){File.Delete(path);}
        }
        tv.Apps=tv.Apps.OrderBy(a=>a.Name).ToList();
    }
    Border AppTile(Installed app,int size)=>images.TryGetValue(app.Id,out var image)
        ?new Border{Width=size,Height=size,Child=new Image{Source=image,Stretch=Stretch.Uniform}}
        :Tile(app.Name,size);
}
