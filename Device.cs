using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

record Installed(string Name,string Id,string Version,string Date,string Source);
class Device {
    static readonly string sdk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Android","Sdk");
    static readonly string adb=Path.Combine(sdk,"platform-tools","adb.exe");
    const string serial="GUSA2445056096";
    public static bool Matches(string s)=>s.Trim()==serial;
    public static bool Endpoint(string address)=>Regex.IsMatch(address,@"^192\.168\.1\.\d{1,3}:\d{4,5}\z") &&
        System.Net.IPEndPoint.TryParse(address,out var ep) && ep.Port>=1024;
    public static bool ForPackage(string info,string id)=>info.StartsWith($"package: name='{id}' ",StringComparison.Ordinal);
    public string Address="", Abi="",Transport="";
    public int Free,Total,Ram,Api;
    public List<Installed> Apps=[];
    static async Task<string> Run(string tool,params string[] args){
        var info=new ProcessStartInfo(tool){
            WorkingDirectory=Path.GetDirectoryName(tool)??AppContext.BaseDirectory,
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        foreach(var arg in args) info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEndAsync();
        var stderr=p.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(args.Contains("install")?180:18));
        try{await p.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){p.Kill(true);throw new Exception("Tiempo agotado. Comprueba la TV y vuelve a sincronizar.");}
        var text=(await stdout).Trim();
        if(p.ExitCode!=0)throw new Exception((await stderr)+" "+text);
        return text;
    }
    public Task<string> Shell(params string[] args)=>Run(adb,["-t",Transport,"shell",..args]);
    public async Task<string> MirrorTarget(){
        await Verify();
        var target=(await Run(adb,"-t",Transport,"get-serialno")).Trim();
        if(!Matches(await Run(adb,"-s",target,"shell","getprop","ro.serialno")))
            throw new Exception("Verifica la conexión con el Onn.");
        return target;
    }
    public static string AdbPath=>adb;
    public async Task Verify(){
        if(Transport=="" || !Matches(await Shell("getprop","ro.serialno")))throw new Exception("Sin conexión con el Onn autorizado. Sincroniza primero.");
    }
    async Task<bool> Find(){
        foreach(var row in (await Run(adb,"devices","-l")).Split('\n')){
            var m=Regex.Match(row,@"^(\S+)\s+device .*device:YOC .*transport_id:(\d+)");
            if(!m.Success)continue;
            var endpoint=m.Groups[1].Value;
            if(!Endpoint(endpoint) && !(endpoint.StartsWith("adb-"+serial+"-") && endpoint.Contains("_adb-tls-connect")))continue;
            var t=m.Groups[2].Value;
            if(!Matches(await Run(adb,"-t",t,"shell","getprop","ro.serialno")))continue;
            Transport=t;
            if(m.Groups[1].Value.Contains(':')) Address=m.Groups[1].Value;
            return true;
        }
        return false;
    }
    // El servidor ADB puede omitir la interfaz WiFi cuando hay adaptadores virtuales.
    static async Task<string?> DiscoverOnn(){
        try{
            var local=NetworkInterface.GetAllNetworkInterfaces()
                .Where(n=>n.OperationalStatus==OperationalStatus.Up)
                .OrderByDescending(n=>n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses)
                .FirstOrDefault(a=>a.Address.ToString().StartsWith("192.168.1."))?.Address;
            if(local==null)return null;
            using var udp=new UdpClient(new IPEndPoint(local,0));
            using var limit=new CancellationTokenSource(1500);
            var name="adb-"+serial;
            // Pregunta SRV unicast para adb-<serie>._adb._tcp.local.
            byte[] query=[0,1,0,0,0,1,0,0,0,0,0,0,(byte)name.Length,
                ..System.Text.Encoding.ASCII.GetBytes(name+"\u0004_adb\u0004_tcp\u0005local"),0,0,33,0,1];
            await udp.SendAsync(query,query.Length,"224.0.0.251",5353);
            while(!limit.IsCancellationRequested){
                var reply=await udp.ReceiveAsync(limit.Token);
                var b=reply.Buffer;
                int i=query.Length;
                // Android repite la pregunta y comprime el nombre de la respuesta a C00C.
                if(reply.RemoteEndPoint.Port!=5353 || b.Length<i+18 || b[0]!=0 || b[1]!=1 ||
                   (b[2]&128)==0 || !b.AsSpan(12,i-12).SequenceEqual(query.AsSpan(12)) ||
                   b[i]!=192 || b[i+1]!=12 || b[i+2]!=0 || b[i+3]!=33)continue;
                string endpoint=$"{reply.RemoteEndPoint.Address}:{b[i+16]*256+b[i+17]}";
                if(Endpoint(endpoint))return endpoint;
            }
        }catch(Exception ex) when(ex is SocketException or OperationCanceledException or NetworkInformationException){}
        return null;
    }
    public async Task Load(){
        Transport="";
        if(!await Find()){
            var service=Regex.Match(await Run(adb,"mdns","services"),@"adb-"+serial+@"-\S+\s+_adb-tls-connect\._tcp\.?\s+([\d.]+:\d+)");
            var detected=service.Success?service.Groups[1].Value:await DiscoverOnn();
            foreach(var candidate in new[]{detected,Address}.OfType<string>().Where(Endpoint).Distinct()){
                await Run(adb,"connect",candidate);
                if(await Find())break;
            }
            if(Transport=="")throw new Exception("No se encontró el Onn autorizado. Comprueba que esté en la misma red y que la depuración esté activa. En Depuración inalámbrica, copia la dirección IP y el puerto de conexión en Windows y pulsa Sincronizar.");
        }
        var data=(await Shell("getprop ro.product.cpu.abilist; getprop ro.build.version.sdk; head -1 /proc/meminfo; df -k /data | tail -1")).Replace("\r","").Split('\n');
        Abi=data[0]; Api=int.Parse(data[1]); Ram=int.Parse(Regex.Match(data[2],@"\d+").Value)/1024;
        var disk=Regex.Split(data[3].Trim(),@"\s+");
        Free=int.Parse(disk[3])/1024; Total=int.Parse(disk[1])/1024;
        var list=await Shell("pm list packages -3 -i --user current");
        var details=Regex.Split(await Shell("dumpsys package packages | grep -E '^  Package |versionName=|lastUpdateTime='"),@"(?m)^\s*Package \[");
        var found=new List<Installed>();
        foreach(Match m in Regex.Matches(list,@"package:([\w.]+)\s+installer=(\S+)")){
            var id=m.Groups[1].Value;
            var block=details.FirstOrDefault(x=>x.StartsWith(id+"]"))??"";
            string Get(string field)=>Regex.Match(block,field+@"=(\S+)") is {Success:true} match?match.Groups[1].Value:"—";
            var origin=m.Groups[2].Value switch{"null"=>"Sin registro","com.android.vending"=>"Google Play","com.google.android.packageinstaller"=>"Instalador local",var x=>x};
            found.Add(new(Names.GetValueOrDefault(id,id),id,Get("versionName"),Get("lastUpdateTime"),origin));
        }
        if(found.Count==0 && list.Length>0)throw new Exception("No se pudo leer el inventario.");
        Apps=found.OrderBy(a=>a.Name).ToList();
    }
    public async Task<string> ReadIcons(string[] ids){
        await Verify();
        if(ids.Any(id=>!Regex.IsMatch(id,@"^[a-zA-Z0-9_.]+$")))throw new Exception("Paquete inválido");
        var path="/data/local/tmp/occ-"+Guid.NewGuid().ToString("N")+".dex";
        var transport=Transport;
        try{
            await Run(adb,"-t",transport,"push",Path.Combine(AppContext.BaseDirectory,"icons.dex"),path);
            return await Run(adb,"-t",transport,"shell",$"chmod 400 {path} && CLASSPATH={path} app_process /system/bin Icons "+string.Join(" ",ids));
        }finally{await Run(adb,"-t",transport,"shell","rm","-f",path);}
    }
    public static bool Compatible(string info,int api,string abi){
        var min=Regex.Match(info,@"(?m)^sdkVersion:'(\d+)'");
        var native=Regex.Match(info,@"(?m)^native-code:.*");
        return Regex.IsMatch(info,@"^package: name='[a-zA-Z0-9_.]+'") && min.Success && int.Parse(min.Groups[1].Value)<=api &&
            (!native.Success || abi.Split(',').Any(x=>native.Value.Contains("'"+x+"'")));
    }
    public async Task<string> Inspect(string file){
        var tool=Path.Combine(sdk,"build-tools","36.0.0","aapt.exe");
        var info=await Run(tool,"dump","badging",file);
        if(!Compatible(info,Api,Abi) || info.Split('\n')[0].Contains(" split="))throw new Exception("APK incompatible, incompleto o sin datos suficientes para validar Android y arquitectura.");
        if(new FileInfo(file).Length>Free*1048576L)throw new Exception("Falta espacio para el archivo.");
        return info.Split('\n')[0];
    }
    public async Task Install(string file){
        await Verify();
        var result=await Run(adb,"-t",Transport,"install","-r",file);
        if(!result.Contains("Success"))throw new Exception(result);
    }
    static readonly Dictionary<string,string> Names=new(){
        ["com.android.mgstv"]="MGSTV (posible Xuper TV)",["com.crunchyroll.crunchyroid"]="Crunchyroll",
        ["com.apple.atve.androidtv.appletv"]="Apple TV",["com.esaba.downloader"]="Downloader",["com.uptodown"]="Uptodown",
        ["com.wbd.stream"]="Max",["com.bubblesoft.android.bubbleupnp"]="BubbleUPnP",["com.iqiyi.i18n.tv"]="iQIYI",
        ["com.spocky.projengmenu"]="Projectivy Launcher",["app.revanced.android.gms"]="GmsCore",["cm.aptoidetv.pt"]="Aptoide TV",
        ["cm.aptoide.pt"]="Aptoide",["com.android.chrome"]="Chrome",["ch.protonvpn.android"]="Proton VPN",["tv.pluto.android"]="Pluto TV",
        ["com.appgeneration.itunerfree"]="myTuner Radio",["com.hulu.livingroomplus"]="Hulu",["com.amazon.amazonvideo.livingroom"]="Prime Video",
        ["app.netmirror.newtv"]="NetMirror",["com.disney.disneyplus"]="Disney+",["live.playerpro"]="Player Pro",
        ["com.mercadolibre.android.mplay_tv"]="Mercado Play",["com.google.android.youtube.tvunplugged"]="YouTube TV",
        ["com.liskovsoft.smarttubetv.beta"]="SmartTube Beta",["org.smarttube.stable"]="SmartTube estable"
    };
}
