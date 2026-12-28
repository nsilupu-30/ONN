using System.IO;
static class Checks {
    public static async Task Run(){
        if(Center.Fps("INFO: 15 fps")!="15" || Center.Fps("INFO: 0 fps")!="0" || Center.Fps("INFO: FPS counter started")!=null ||
            Center.Profiles[^1].Rate!=25)throw new Exception("Perfiles o lectura de FPS incorrectos");
        if(!Center.Fault(4)||!Center.Fault(5)||!Center.Fault(6)||Center.Fault(13)||
           !Center.Reason(13,"TOO MANY EMPTY PROCS").Contains("vacío"))throw new Exception("Diagnóstico incorrecto");
        if(!Device.Endpoint("192.168.1.2:5555") || Device.Endpoint("192.168.1.2:99999") || !Device.Endpoint("192.168.1.2:46305") ||
           Device.ForPackage("package: name='a.bc' versionCode='1'","a.b") ||
           Device.Matches("other") || Device.Compatible("native-code: 'arm64-v8a'",34,"armeabi-v7a") ||
           Device.Compatible("",34,"armeabi-v7a") ||
           !Device.Compatible("package: name='a.b'\nsdkVersion:'21'\nnative-code: 'armeabi-v7a'",34,"armeabi-v7a") ||
           Device.Compatible("package: name='a.b'\nsdkVersion:'21'\nnative-code: 'arm64-v8a'",34,"armeabi-v7a"))
            throw new Exception("Validación incorrecta");
        var d=new Device();
        await d.Load();
        if(d.Apps.Count==0 || d.Free<=0 || d.Apps.All(a=>a.Version=="—")) throw new Exception("Inventario vacío");
        Console.WriteLine($"{d.Apps.Count} apps | {d.Free} MiB disponibles | {d.Abi} | {d.Apps.First()}");
    }
}
