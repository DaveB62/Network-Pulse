using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

class Link {
    public static string InternetProfile(){
        try {
            var type=Type.GetType("Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType=WindowsRuntime",true);
            var profile=type.GetMethod("GetInternetConnectionProfile").Invoke(null,null);
            if(profile==null)return "";
            return ((string)profile.GetType().GetProperty("ProfileName").GetValue(profile)??"").Trim();
        } catch(Exception){return "";}
    }
    public string Id, Name;
    public long Rx, Tx;
    public bool Physical, Gateway;
    public static Link[] Read() {
        var links = new List<Link>();
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces()) {
            try {
                if(n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var p=n.GetIPProperties();
                if(!p.UnicastAddresses.Any(a=>!a.Address.IsIPv6LinkLocal && !a.Address.ToString().StartsWith("169.254."))) continue;
                var s=n.GetIPStatistics();
                bool physical=(n.NetworkInterfaceType==NetworkInterfaceType.Ethernet || n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 ||
                    n.NetworkInterfaceType.ToString().StartsWith("Wwan")) &&
                    !Regex.IsMatch(n.Description+" "+n.Name,@"virtual|vpn|hyper-v|tunnel|wireguard|tap-windows|wi-fi direct|anyconnect|globalprotect|zscaler",RegexOptions.IgnoreCase);
                links.Add(new Link {Id=n.Id+"|"+string.Join(",",p.UnicastAddresses.Select(a=>a.Address.ToString()).OrderBy(x=>x)),
                    Name=n.Name,Rx=s.BytesReceived,Tx=s.BytesSent,Physical=physical,Gateway=p.GatewayAddresses.Count>0});
            } catch(NetworkInformationException) { }
        }
        var chosen=links.Where(x=>x.Physical).ToArray();
        return chosen.Length>0 ? chosen : links.Where(x=>x.Gateway).Take(1).ToArray();
    }
}
class Traffic {
    public long Received, Sent;
    public double Down, Up;
    public Link[] Last=new Link[0];
    public bool Sample(Link[] now,double seconds) {
        bool changed=!Last.Select(x=>x.Id).OrderBy(x=>x).SequenceEqual(now.Select(x=>x.Id).OrderBy(x=>x));
        Down=Up=0;
        foreach(var n in now) {
            var old=Last.FirstOrDefault(x=>x.Id==n.Id);
            if(old==null || seconds<=0) continue;
            long d=Math.Max(0,n.Rx-old.Rx),u=Math.Max(0,n.Tx-old.Tx);
            Received+=d; Sent+=u; Down+=d/seconds; Up+=u/seconds;
        }
        Last=now;
        return changed;
    }
    public static string Format(double bytes) {
        string[] units={"B","KB","MB","GB","TB"};
        int i=0;
        while(bytes>=1000 && i<4){bytes/=1000;i++;}
        return bytes.ToString(i==0||bytes>=100?"0":"0.#")+" "+units[i];
    }
}
class Probe {
    public int Ms;
    public string Detail;
    public bool Ok, Portal;
    public static Probe Try(string url,bool microsoft) {
        var timer=Stopwatch.StartNew();
        try {
            var r=(HttpWebRequest)WebRequest.Create(url);
            r.Method="HEAD";
            r.AllowAutoRedirect=false; r.Timeout=5500; r.ReadWriteTimeout=2500;
            r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var response=(HttpWebResponse)r.GetResponse()) {
                int code=(int)response.StatusCode;
                bool ok=code==(microsoft?200:204);
                return new Probe{Ok=ok,Portal=!ok && (code==200 || code/100==3),Ms=(int)timer.ElapsedMilliseconds,
                    Detail=ok?(microsoft?"Microsoft":"Google")+" responded":"Unexpected HTTP "+code};
            }
        } catch(WebException e) {
            var h=e.Response as HttpWebResponse;
            if(h!=null) {using(h) return new Probe{Detail="HTTP "+(int)h.StatusCode,Portal=(int)h.StatusCode==511};}
            return new Probe{Detail=e.Status.ToString()};
        } catch(Exception e) {return new Probe{Detail=e.GetType().Name};}
    }
    static bool preferMicrosoft=true;
    static Probe Request(bool microsoft){
        return Try(microsoft?"https://www.microsoft.com/":"https://www.google.com/generate_204",microsoft);
    }
    public static Probe Run() {
        var a=Request(preferMicrosoft);
        if(a.Ok) return a;
        var b=Request(!preferMicrosoft);
        if(b.Ok) preferMicrosoft=!preferMicrosoft;
        if(!b.Ok) {b.Portal|=a.Portal;b.Detail=a.Detail+" / "+b.Detail;}
        return b;
    }
}
class Health {
    public string State="Checking", Detail="Waiting for first check";
    public DateTime? Good;
    public int Failures, Ms;
    public Queue<bool> Recent=new Queue<bool>();
    public void Apply(Probe p,DateTime now) {
        Recent.Enqueue(p.Ok); if(Recent.Count>12) Recent.Dequeue();
        Detail=p.Detail;
        if(p.Ok) {
            Good=now; Ms=p.Ms; Failures=0;
            State=Recent.Reverse().Take(4).Count(x=>!x)>=2?"Unstable":Ms>=1000?"Slow":"Online";
        } else {
            Failures++;
            State=Failures<3?"Checking":p.Portal?"Check sign-in":Good.HasValue?"No response":"Unverified";
        }
    }
}
