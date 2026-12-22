using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
class Tests {
 static void Assert(bool yes,string name){if(!yes)throw new Exception(name);Console.WriteLine("PASS "+name);}
 [STAThread] static int Main(string[] args){
 try{
 var t=new Traffic();
 var rows=Usage.Group(new[]{Usage.Entry("","",1000000,0),Usage.Entry(@"C:\test\chrome.exe","",3000000,100),Usage.Entry("Chrome.EXE","",2000000,200),Usage.Entry("empty.exe","",0,0)});
 Assert(rows.Length==2&&rows[0].Name=="Google Chrome"&&rows[0].Rx==5000000&&rows[0].Tx==300,"group and rank by volume");
 Assert(rows[1].Name==Usage.Other,"unidentified usage");
 var packages=Usage.Group(new[]{Usage.Entry("MSTeams_example","",10,20),Usage.Entry("ms-teams.exe","",30,40),Usage.Entry("OpenAI.Codex_example","",5,5)});
 Assert(packages.Length==2&&packages[0].Name=="Microsoft Teams"&&packages[0].Total==100&&packages[1].Name=="OpenAI Codex","package labels and merging");
 Assert(Usage.Entry("System","",1,1).Name=="Windows System"&&Usage.Entry(@"C:\folder\ZSATunnel.exe","",1,1).Source=="ZSATunnel.exe","system and filename labels");
 Assert(Usage.Dominates(rows)&&!Usage.Dominates(new[]{Usage.Entry("","",9000000,1)})&&!Usage.Dominates(new[]{Usage.Entry("chrome.exe","",450000,0)}),"usage warning thresholds");
 if(args.Length>0){
 var end=DateTime.UtcNow;
 foreach(int minutes in new[]{1,5,60}){
 var data=System.Threading.Tasks.Task.Run(()=>Usage.Read(end.AddMinutes(-minutes),end)).Result;
 Console.WriteLine(minutes+" min groups "+(data==null?"no profile":data.Length.ToString()));
 }
 }
 Link a=new Link{Id="a",Rx=500,Tx=100};
 Assert(t.Sample(new[]{a},1)&&t.Down==0,"baseline");
 t.Sample(new[]{a},1);Assert(t.Down==0 && t.Up==0,"idle");
 t.Sample(new[]{new Link{Id="a",Rx=700,Tx=140}},2);
 Assert(t.Down==100&&t.Up==20&&t.Received==200,"rates");
 t.Sample(new[]{a},1);Assert(t.Down==0&&t.Sent==40,"counter reset");
 Assert(t.Sample(new[]{new Link{Id="b",Rx=999999}},1)&&t.Received==200,"switch");
 Assert(t.Sample(new Link[0],1)&&t.Down==0,"disconnect");
 var h=new Health();var now=DateTime.UtcNow;
 Action<bool,int> apply=(ok,ms)=>h.Apply(new Probe{Ok=ok,Ms=ms},now);
 for(int i=0;i<3;i++)apply(false,0);
 Assert(h.State=="Unverified","blocked checks");
 for(int i=0;i<4;i++)apply(true,50);
 Assert(h.State=="Online","recovery");apply(true,1300);Assert(h.State=="Slow","slow");
 apply(false,0);Assert(h.State=="Checking","single timeout");apply(false,0);apply(false,0);
 Assert(h.State=="No response","repeated failure");apply(true,50);Assert(h.State=="Unstable","intermittent");
 Console.WriteLine("Active adapters: "+Link.Read().Length);
 Console.WriteLine("Windows connection name available: "+(Link.InternetProfile().Length>0));
 if(args.Length>0){System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;var p=Probe.Run();Console.WriteLine(p.Detail+" "+p.Ms+"ms");}
 var w=new Widget(true);w.Preview();
 var b=(FrameworkElement)w.Content;w.Content=null;
 for(int m=0;m<3;m++){
 w.Mode(m);b.InvalidateMeasure();b.Measure(new Size(354,1000));b.Arrange(new Rect(0,0,354,b.DesiredSize.Height));b.UpdateLayout();
 for(int j=0;j<60;j++)w.Draw(1000+300*Math.Sin(j),200+100*Math.Cos(j));
 b.Measure(new Size(354,1000));b.Arrange(new Rect(0,0,354,b.DesiredSize.Height));b.UpdateLayout();
 var img=new RenderTargetBitmap(354,(int)Math.Ceiling(b.ActualHeight),96,96,PixelFormats.Pbgra32);img.Render(b);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using(var f=File.Create("view"+m+".png"))enc.Save(f);
 Console.WriteLine("Rendered "+m+" height "+b.ActualHeight);
 }
 if(args.Length>0){
 var folder=Path.GetFullPath("test-session");
 var app=new Application();
 var live=new Widget(false,folder){Opacity=0,Topmost=false};
 var clock=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 int seconds=0;
 clock.Tick+=(s,e)=>{
 seconds++;
 if(seconds==1){live.Mode(1);live.Close();Assert(!live.IsVisible,"close to tray");}
 if(seconds==2){live.Restore();Assert(live.IsVisible,"restore");live.Mode(2);}
 if(seconds==3)live.Mode(0);
 if(seconds>=4 && (!live.Title.Equals("Network Pulse") || seconds>=18 || !File.ReadAllLines(Path.Combine(folder,"events.txt"))[0].EndsWith("Checking"))){
 clock.Stop();live.ExitWidget();
 }
 };
 clock.Start();app.Run(live);
 Assert(File.Exists(Path.Combine(folder,"preferences.txt")),"widget lifecycle");
 Assert(File.ReadAllLines(Path.Combine(folder,"events.txt"))[0].Contains("tray exit"),"exit log");
 Console.WriteLine(File.ReadAllLines(Path.Combine(folder,"events.txt"))[0]);
 }
 return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
