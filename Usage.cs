using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly:System.Reflection.AssemblyVersion("1.2.0.0")]

class Usage {
    public string Name, Executable, Source;
    public double Rx,Tx;
    public double Total {get{return Rx+Tx;}}
    public ImageSource Icon;
    public const string Other="No app identified by Windows";
    static readonly Dictionary<string,string> Names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"chrome","Google Chrome"},{"msedge","Microsoft Edge"},{"onedrive","OneDrive"},
        {"ms-teams","Microsoft Teams"},{"teams","Microsoft Teams"},{"outlook","Outlook"},
        {"firefox","Firefox"},{"svchost","Windows services"},{"msedgewebview2","Edge WebView2"},
        {"networkpulse","Network Pulse"},{"olk","Outlook"},{"code","Visual Studio Code"},
        {"zsatunnel","Zscaler network tunnel"},{"sensece","Microsoft Defender (classification)"},
        {"gh","GitHub CLI"},{"ninjarmmagent","NinjaOne device management"},
        {"zscaler","Zscaler Client Connector"},{"codex","OpenAI Codex"},
        {"msmpeng","Microsoft Defender Antivirus"},{"winword","Microsoft Word"},
        {"excel","Microsoft Excel"},{"powerpnt","PowerPoint"},{"explorer","File Explorer"}
    };
    static readonly Dictionary<string,string> Packages=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"MSTeams","Microsoft Teams"},{"OpenAI.Codex","OpenAI Codex"},
        {"Microsoft.OutlookForWindows","Outlook"},{"Microsoft.WindowsStore","Microsoft Store"},
        {"Microsoft.OneDriveSync","OneDrive"},{"Microsoft.Windows.Photos","Windows Photos"}
    };
    public static Usage Entry(string id,string display,double rx,double tx){
        var file=(id??"").Split('\\','/').Last();
        var exe=file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?file.Substring(0,file.Length-4):"";
        string name=null,source=exe.Length>0?file:"";
        if(exe.Length>0)Names.TryGetValue(exe,out name);
        else if(file==id && string.Equals(id,"System",StringComparison.OrdinalIgnoreCase))
            name=source="Windows System";
        else if(file==id && file.IndexOf('_')>0){
            var package=file.Substring(0,file.IndexOf('_'));
            source=package+" (Windows app)";
            if(!Packages.TryGetValue(package,out name))
                name=package.Replace("."," ");
        }
        if(name==null && !string.IsNullOrWhiteSpace(display)&&!display.Contains("\\")&&!display.Contains("/"))name=display;
        if(name==null)name=exe.Length>0?exe:Other;
        if(source=="")source=name==Other?"Windows supplied no usable app identifier.":name;
        return new Usage{Name=name,Executable=exe,Source=source,Rx=rx,Tx=tx};
    }
    public static Usage[] Group(IEnumerable<Usage> items){
        return items.GroupBy(i=>i.Name,StringComparer.OrdinalIgnoreCase)
            .Select(g=>new Usage{Name=g.Key,Executable=g.Select(i=>i.Executable).FirstOrDefault(x=>!string.IsNullOrEmpty(x))??"",
                Source=string.Join(", ",g.Select(i=>i.Source).Distinct(StringComparer.OrdinalIgnoreCase)),Rx=g.Sum(i=>i.Rx),Tx=g.Sum(i=>i.Tx)})
            .Where(i=>i.Total>0).OrderByDescending(i=>i.Total).ThenBy(i=>i.Name).ToArray();
    }
    public static bool Dominates(Usage[] rows){
        return rows.Length>0 && rows[0].Name!=Other && rows[0].Total>=5000000 && rows[0].Total>=0.7*rows.Sum(i=>i.Total);
    }
    // Resolve icons from running local executables only. Attribution IDs can be device paths.
    static Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
    static ImageSource IconFor(string exe){
        if(string.IsNullOrEmpty(exe))return null;
        lock(icons){
            ImageSource icon;
            if(icons.TryGetValue(exe,out icon))return icon;
            try{
                var candidates=Process.GetProcessesByName(exe);
                try{
                    foreach(var proc in candidates){
                        try{
                            var path=proc.MainModule.FileName;
                            if(path.Length<3||path[1]!=':'||new System.IO.DriveInfo(path.Substring(0,1)).DriveType!=System.IO.DriveType.Fixed)continue;
                            using(var native=System.Drawing.Icon.ExtractAssociatedIcon(path)){
                                icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(native.Handle,System.Windows.Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(16,16));
                                icon.Freeze();break;
                            }
                        }catch(Exception){}
                    }
                }finally{foreach(var proc in candidates)proc.Dispose();}
            }catch(Exception){}
            if(icons.Count>=128)icons.Clear();
            return icons[exe]=icon;
        }
    }
    // The .NET Framework build uses the WinRT projection without a separate Windows SDK.
    public static Usage[] Read(DateTime from,DateTime to){
        var type=Type.GetType("Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType=WindowsRuntime",true);
        var profile=type.GetMethod("GetInternetConnectionProfile").Invoke(null,null);
        if(profile==null)return null;
        var method=profile.GetType().GetMethod("GetAttributedNetworkUsageAsync");
        var states=Activator.CreateInstance(method.GetParameters()[2].ParameterType);
        var op=method.Invoke(profile,new object[]{new DateTimeOffset(from),new DateTimeOffset(to),states});
        var info=method.ReturnType.GetInterfaces().First(i=>i.Name=="IAsyncInfo");
        var status=info.GetProperty("Status");
        var elapsed=Stopwatch.StartNew();
        while(status.GetValue(op).ToString()=="Started"){
            if(elapsed.ElapsedMilliseconds>8000){
                info.GetMethod("Cancel").Invoke(op,null);
                throw new TimeoutException();
            }
            Thread.Sleep(50);
        }
        var items=new List<Usage>();
        try{
            var list=(System.Collections.IEnumerable)method.ReturnType.GetMethod("GetResults").Invoke(op,null);
            foreach(var item in list){
                var k=item.GetType();
                items.Add(Entry((string)k.GetProperty("AttributionId").GetValue(item),
                    (string)k.GetProperty("AttributionName").GetValue(item),
                    (ulong)k.GetProperty("BytesReceived").GetValue(item),(ulong)k.GetProperty("BytesSent").GetValue(item)));
            }
        }finally{info.GetMethod("Close").Invoke(op,null);}
        var rows=Group(items);
        foreach(var row in rows)row.Icon=IconFor(row.Executable);
        return rows;
    }
}
