using System.Diagnostics;
using System.IO;
using System.Windows;

partial class Center {
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr handle);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr handle,int command);
    Process? mirror;
    bool startingMirror;
    Task exitTask=Task.CompletedTask;
    async Task RestartMirror(){
        if(mirror is {HasExited:false} current){
            startingMirror=true;
            try{
                current.Refresh();
                if(!current.CloseMainWindow())throw new Exception("Espera a que se abra el vídeo y vuelve a aplicar.");
                await exitTask.WaitAsync(TimeSpan.FromSeconds(6));
            }finally{startingMirror=false;}
        }
        await Mirror();
    }
    async Task Mirror(){
        if(startingMirror)return;
        startingMirror=true;
        try{
            if(mirror is {HasExited:false}){
                mirror.Refresh();
                if(mirror.MainWindowHandle!=IntPtr.Zero){
                    ShowWindowAsync(mirror.MainWindowHandle,9);
                    SetForegroundWindow(mirror.MainWindowHandle);
                }
                await ShowRemote();
                PositionRemote();
                return;
            }
            var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs","OnnControlCenter","scrcpy-win64-v5.2","scrcpy.exe");
            if(!File.Exists(exe))throw new Exception("Falta scrcpy 5.2 en la carpeta de Onn Control Center.");
            var target=await tv.MirrorTarget();
            var bounds=SystemParameters.WorkArea;
            var dpi=System.Windows.Media.VisualTreeHelper.GetDpi(this);
            int width=(int)(Math.Min(1280,Math.Max(420,bounds.Width-404))*dpi.DpiScaleX);
            var start=new ProcessStartInfo(exe){
                WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardError=true,RedirectStandardOutput=true
            };
            start.Environment["ADB"]=Device.AdbPath;
            var settings=video;
            var profile=Profiles[settings.profile];
            foreach(var arg in new[]{"-s",target,"--no-clipboard-autosync","--no-power-on","--print-fps",
                $"--max-size={profile.Width}",$"--max-fps={profile.Limit}",$"--video-bit-rate={profile.Rate}M","--window-title=Onn 4K · En directo",
                $"--window-width={width}",$"--window-x={(int)((bounds.Left+18)*dpi.DpiScaleX)}",
                $"--window-y={(int)Math.Max(48,(bounds.Top+bounds.Height/2)*dpi.DpiScaleY-width*9/32)}"})
                start.ArgumentList.Add(arg);
            if(settings.audio){
                start.ArgumentList.Add("--audio-source=playback");start.ArgumentList.Add("--audio-dup");
            }else start.ArgumentList.Add("--no-audio");
            if(settings.full)start.ArgumentList.Add("--fullscreen");
            if(PreviewMode)start.ArgumentList.Add("--time-limit=6");
            using var process=Process.Start(start)!;
            mirror=process;
            Live("Conectando…");
            string size="",failure="",sound="";
            async Task Read(StreamReader stream){
                while(await stream.ReadLineAsync() is string line){
                    if(line.Contains("ERROR"))failure=line;
                    if(line.Contains("audio",StringComparison.OrdinalIgnoreCase) && (line.Contains("ERROR")||line.Contains("WARN")))sound=" · sin audio";
                    if(line.Contains("Texture"))size=System.Text.RegularExpressions.Regex.Match(line,@"\d+x\d+").Value;
                    if(Fps(line) is string fps){
                        Live($"{size}  ·  {fps} FPS  ·  {profile.Rate} Mbps{sound}");
                        if(telemetry!=null)telemetry.ToolTip="FPS recibidos; en imágenes estáticas pueden bajar a cero. Mbps configurados.";
                        if(PreviewMode)Console.WriteLine(liveText);
                    }
                }
            }
            var ended=exitTask=Task.WhenAll(process.WaitForExitAsync(),Read(process.StandardOutput),Read(process.StandardError));
            await ShowRemote();
            PositionRemote();
            startingMirror=false;
            await ended;
            if(mirror==process){
                mirror=null;
                if(!PreviewMode)Live("Sin transmisión");
            }
            if(process.ExitCode!=0 && IsVisible)throw new Exception("Se interrumpió la imagen. Prueba el modo Fluido o sincroniza el Onn.\n"+failure);
        }finally{startingMirror=false;}
    }
    void PositionRemote(){
        if(remoteWindow==null)return;
        var bounds=SystemParameters.WorkArea;
        remoteWindow.Left=bounds.Right-remoteWindow.Width-12;
        remoteWindow.Top=bounds.Top+Math.Max(0,(bounds.Height-remoteWindow.ActualHeight)/2);
        remoteWindow.Activate();
    }
}
