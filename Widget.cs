using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Timer=System.Windows.Threading.DispatcherTimer;

partial class Widget:Window {
    static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString("#"+hex);}
    static Brush mint=Paint("58E1C0"),blue=Paint("83B9FF"),muted=Paint("A9BBD0"),paper=Paint("F1F6FF"),panel=Paint("1A2B40");
    StackPanel body=new StackPanel(), normal=new StackPanel(), more=new StackPanel();
    Canvas chart=new Canvas{Height=65,ClipToBounds=true,Margin=new Thickness(0,10,0,4)};
    TextBlock state,adapter,down,up,age,latency,detail,volume,score,mini;
    ListBox log=new ListBox{Height=122,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=muted,FontSize=12,Focusable=false};
    Button expand,check;
    CheckBox saver,pin,alerts;
    Forms.NotifyIcon tray;
    System.Drawing.Icon pulseIcon;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    static System.Drawing.Icon MakeIcon(){
        using(var bitmap=new System.Drawing.Bitmap(32,32))
        using(var g=System.Drawing.Graphics.FromImage(bitmap))
        using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(14,27,43),3.7f)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(System.Drawing.Brushes.Turquoise,0,0,31,31);
            pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
            g.DrawLines(pen,new[]{new System.Drawing.Point(3,17),new System.Drawing.Point(9,17),new System.Drawing.Point(13,7),new System.Drawing.Point(18,24),new System.Drawing.Point(22,14),new System.Drawing.Point(28,14)});
            var handle=bitmap.GetHicon();
            try{return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone();}
            finally{DestroyIcon(handle);}
        }
    }
    Timer timer=new Timer{Interval=TimeSpan.FromSeconds(1)};
    Traffic traffic=new Traffic();
    Health health=new Health();
    Queue<double[]> points=new Queue<double[]>();
    Stopwatch watch=Stopwatch.StartNew();
    DateTime next,started=DateTime.UtcNow;
    DateTime? lost;
    bool busy,warned,closed;
    volatile bool refresh;
    int mode,version;
    string status="",linkName="";
    string profile="";
    DateTime profileDue;
    bool readingProfile;
    async void UpdateProfile(){
        if(readingProfile || DateTime.UtcNow<profileDue)return;
        int generation=version;
        readingProfile=true;
        var name=await Task.Run(()=>Link.InternetProfile());
        readingProfile=false;
        if(closed||generation!=version||refresh)return;
        if(profile!=name)ClearUsage();
        profile=name;
        profileDue=DateTime.UtcNow.AddSeconds(5);
        ShowConnection();
    }
    void ShowConnection(){
        string label=linkName==""?"Network Pulse":linkName;
        if(profile!="" && !profile.Equals(linkName,StringComparison.OrdinalIgnoreCase))
            label=profile+"   ·   "+linkName;
        adapter.Text=label;adapter.ToolTip=label;
    }
    string folder=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NetworkPulse");
    string settings {get{return System.IO.Path.Combine(folder,"preferences.txt");}}
    string history {get{return System.IO.Path.Combine(folder,"events.txt");}}
    static TextBlock Label(Panel parent,string value,double size,Brush color,bool bold=false){
        var t=new TextBlock{Text=value,FontSize=size,Foreground=color,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        parent.Children.Add(t);return t;
    }
    static Button ActionButton(Panel parent,string title,string tip,Action action){
        var b=new Button{Content=title,ToolTip=tip,Foreground=paper,Background=panel,BorderThickness=new Thickness(0),
            Padding=new Thickness(9,4,9,4),Margin=new Thickness(3,0,0,0),Cursor=Cursors.Hand,FontSize=12};
        var template=new ControlTemplate(typeof(Button));
        var edge=new FrameworkElementFactory(typeof(Border));
        edge.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
        edge.SetValue(Border.BackgroundProperty,panel);
        var cp=new FrameworkElementFactory(typeof(ContentPresenter));cp.SetValue(FrameworkElement.MarginProperty,new Thickness(9,5,9,5));
        edge.AppendChild(cp);template.VisualTree=edge;b.Template=template;
        b.MouseEnter+=(s,e)=>b.Foreground=mint;b.MouseLeave+=(s,e)=>b.Foreground=b.Tag as Brush??paper;
        b.Click+=(s,e)=>action();parent.Children.Add(b);DockPanel.SetDock(b,Dock.Right);return b;
    }
    static DockPanel Row(Panel parent,int gap){
        var row=new DockPanel{Margin=new Thickness(0,gap,0,0)};parent.Children.Add(row);return row;
    }
    static void Right(UIElement child){DockPanel.SetDock(child,Dock.Right);}
    static CheckBox Option(Panel parent,string title,string tip,bool value){
        var c=new CheckBox{Content=title,IsChecked=value,ToolTip=tip,Foreground=muted,Margin=new Thickness(0,0,13,0),FontSize=12};
        parent.Children.Add(c);return c;
    }
    public Widget(bool test=false,string testFolder=null){
        if(testFolder!=null)folder=testFolder;
        Title="Network Pulse";Width=354;SizeToContent=SizeToContent.Height;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;FontFamily=new FontFamily("Segoe UI");ShowInTaskbar=false;
        Content=new Border{CornerRadius=new CornerRadius(14),Background=Paint("0E1B2B"),BorderBrush=Paint("32465D"),BorderThickness=new Thickness(1),Padding=new Thickness(15,12,15,13),Child=body};
        var top=Row(body,0);
        ActionButton(top,"×","Close to tray · right-click the tray icon to exit",Minimise);
        ActionButton(top,"–","Minimise to tray · click the turquoise pulse to restore",Minimise);
        ActionButton(top,"↕","Toggle slim view",()=>Mode(mode==2?0:2));
        state=Label(top,"Checking",16,mint,true);
        adapter=Label(body,"",12,muted);
        mini=Label(body,"",13,paper);mini.Margin=new Thickness(0,6,0,0);
        body.Children.Add(normal);
        var rates=Row(normal,10);
        up=Label(rates,"",18,blue,true);Right(up);
        down=Label(rates,"",18,mint,true);
        normal.Children.Add(chart);
        var footer=Row(normal,2);
        expand=ActionButton(footer,"Details","Show or hide session details",()=>Mode(mode==1?0:1));
        age=Label(footer,"",12,muted);
        body.Children.Add(more);
        var stats=Row(more,14);
        score=Label(stats,"",12,muted);Right(score);
        latency=Label(stats,"",13,paper,true);
        detail=Label(more,"",12,muted);detail.TextWrapping=TextWrapping.Wrap;
        volume=Label(Row(more,12),"",13,paper);
        SetupUsage();
        var options=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,14)};more.Children.Add(options);
        pin=Option(options,"On top","Keep above other windows",true);
        saver=Option(options,"Data saver","Check every 60 seconds",false);
        alerts=Option(options,"Alerts","Notify after 30 seconds of trouble and on recovery",true);
        pin.Click+=(s,e)=>Topmost=pin.IsChecked==true;
        saver.Click+=(s,e)=>next=DateTime.UtcNow.AddSeconds(saver.IsChecked==true?60:15);
        var controls=Row(more,0);
        check=ActionButton(controls,"Check now","Run an HTTPS check",()=>{next=DateTime.MinValue;Tick();});
        ActionButton(controls,"Network settings","Open Windows network settings",()=>{try{Process.Start("ms-settings:network-status");}catch{detail.Text="Windows settings unavailable";}});
        Label(controls,"",12,muted);
        var area=SystemParameters.WorkArea;Left=area.Right-Width-18;Top=area.Top+24;
        if(!test) LoadPrefs();
        if(!test && Environment.GetCommandLineArgs().Contains("--details"))mode=1;
        Topmost=pin.IsChecked==true;Mode(mode);
        SizeChanged+=(s,e)=>Fit();
        MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed){DragMove();Fit();}};
        KeyDown+=(s,e)=>{if(e.Key==Key.Escape)Minimise();};
        if(test)return;
        pulseIcon=MakeIcon();
        Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(pulseIcon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        tray=new Forms.NotifyIcon{Icon=pulseIcon,Text=Title,Visible=true};
        StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized)Minimise();};
        tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Restore();};
        tray.ContextMenu=new Forms.ContextMenu(new[]{new Forms.MenuItem("Show Network Pulse",(s,e)=>Restore()),new Forms.MenuItem("Exit Network Pulse",(s,e)=>ExitWidget())});
        Closing+=(s,e)=>{
            if(exitReason==null&&!Dispatcher.HasShutdownStarted){e.Cancel=true;Minimise();}
        };
        if(Application.Current!=null)Application.Current.SessionEnding+=(s,e)=>exitReason="Windows "+e.ReasonSessionEnding;
        NetworkChange.NetworkAddressChanged+=Changed;
        timer.Tick+=(s,e)=>Tick();Loaded+=(s,e)=>{
            var args=Environment.GetCommandLineArgs();
            Record("Session started · "+(args.Contains("--recover")?"unlock or resume":args.Contains("--signin")?"sign-in":"manual"));
            Tick();timer.Start();
        };
        Closed+=(s,e)=>{
            closed=true;timer.Stop();NetworkChange.NetworkAddressChanged-=Changed;
            tray.Dispose();pulseIcon.Dispose();Save();
            Record("Session ended · "+(exitReason??"shutdown"));
        };
    }
    string exitReason;
    public void ExitWidget(){exitReason="tray exit";Close();}
    void Changed(object s,EventArgs e){refresh=true;}
    bool explained;
    public void Minimise(){
        if(!IsVisible)return;
        Save();
        tray.Visible=true;
        Hide();
        if(!explained){
            explained=true;
            tray.ShowBalloonTip(5000,Title,"Still monitoring. Click the turquoise pulse near the clock or under the hidden icons arrow to reopen.",Forms.ToolTipIcon.Info);
        }
    }
    public void Restore(){WindowState=WindowState.Normal;Show();Activate();Fit();}
    void Fit(){
        var a=SystemParameters.WorkArea;
        Left=Math.Max(a.Left,Math.Min(Left,a.Right-Width));Top=Math.Max(a.Top,Math.Min(Top,a.Bottom-ActualHeight));
    }
    public void Mode(int m){
        mode=m;mini.Visibility=m==2?Visibility.Visible:Visibility.Collapsed;
        normal.Visibility=m==2?Visibility.Collapsed:Visibility.Visible;
        more.Visibility=m==1?Visibility.Visible:Visibility.Collapsed;expand.Content=m==1?"Less":"Details";
    }
    void LoadPrefs(){
        try {
            Directory.CreateDirectory(folder);
            if(File.Exists(history))foreach(var line in File.ReadAllLines(history).Take(200))log.Items.Add(line);
            if(!File.Exists(settings))return;
            var p=File.ReadAllLines(settings);if(p.Length<6)return;
            usageAlerts.IsChecked=p.Length>6&&p[6]=="True";
            Left=int.Parse(p[0]);Top=int.Parse(p[1]);mode=int.Parse(p[2]);pin.IsChecked=p[3]=="True";saver.IsChecked=p[4]=="True";alerts.IsChecked=p[5]=="True";
        }catch(Exception){log.Items.Insert(0,"Could not load local preferences");}
    }
    void Save(){
        try{File.WriteAllLines(settings,new[]{((int)Left).ToString(),((int)Top).ToString(),mode.ToString(),pin.IsChecked.ToString(),saver.IsChecked.ToString(),alerts.IsChecked.ToString(),usageAlerts.IsChecked.ToString()});}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void Record(string text){
        log.Items.Insert(0,DateTime.Now.ToString("dd MMM HH:mm:ss")+"   "+text);
        while(log.Items.Count>200)log.Items.RemoveAt(200);
        log.ScrollIntoView(log.Items[0]);
        try{File.WriteAllLines(history,log.Items.Cast<string>());}catch(IOException){log.ToolTip="History in memory only";}catch(UnauthorizedAccessException){log.ToolTip="History in memory only";}
    }
    void Notify(string message){
        if(alerts.IsChecked==true)tray.ShowBalloonTip(5000,Title,message,Forms.ToolTipIcon.Info);
    }
    async void Tick(){
        var now=DateTime.UtcNow;double dt=watch.Elapsed.TotalSeconds;watch.Restart();
        bool reset=refresh || dt>10;refresh=false;
        Link[] links;
        try{links=Link.Read();}catch(NetworkInformationException){links=null;}
        bool error=links==null;
        if(error)links=new Link[0];
        if(traffic.Sample(links,dt)||reset||status==""||error!=(health.State=="Unavailable")){
            version++;health=new Health();next=DateTime.MinValue;
            linkName=string.Join(" + ",links.Select(x=>x.Name));
            profile="";profileDue=DateTime.MinValue;
            ClearUsage();
            if(links.Length==0)health.State=error?"Unavailable":"Disconnected";
            health.Detail=error?"Could not read Windows counters":links.Length==0?"No active adapter detected":"Waiting for first check";
            if(links.Length>0)Record("Checking "+linkName);
            if(dt>10)points.Clear();
        }
        if(links.Length>0)UpdateProfile();
        PollUsage(now);
        Draw(traffic.Down,traffic.Up);
        Render(now);
        if(links.Length==0||busy||now<next)return;
        busy=true;check.Content="Checking…";check.IsEnabled=false;
        int v=version;
        var result=await Task.Run(()=>Probe.Run());
        if(closed)return;
        busy=false;check.Content="Check now";check.IsEnabled=true;
        if(v!=version||refresh)return;
        now=DateTime.UtcNow;health.Apply(result,now);
        next=now.AddSeconds(saver.IsChecked==true?60:result.Ok?15:health.Failures<3?5:10);
        Render(now);
    }
#if TEST
    public void Preview(){
        health.Apply(new Probe{Ok=true,Ms=84,Detail="Microsoft responded"},DateTime.UtcNow);
        linkName="Wi-Fi";profile="Train Wi-Fi";status="Online";traffic.Down=126000;traffic.Up=18000;
        DisplayUsage(Usage.Group(new[]{Usage.Entry("onedrive.exe","",42600000,8400000),Usage.Entry("ms-teams.exe","",14200000,3100000),Usage.Entry("chrome.exe","",9400000,500000),Usage.Entry("","",3800000,300000)}));
        Render(DateTime.UtcNow);
    }
#endif
    void Render(DateTime now){
        string s=health.State;
        bool bad=health.Failures>=3||s=="Disconnected";
        if(s!=status){status=s;Record(s);}
        if(bad&&!lost.HasValue)lost=now;
        if(lost.HasValue){
            int elapsed=(int)(now-lost.Value).TotalSeconds;
            if(health.Failures==0 && health.Good.HasValue){
                Record("Responding after "+elapsed+"s");if(warned)Notify("Internet responding again");lost=null;warned=false;
            }else if(elapsed>=30&&!warned){Notify("No confirmed internet response for 30 seconds");warned=true;}
        }
        state.Text="●  "+s;state.Foreground=s=="Online"?mint:bad&&s!="Unverified"?Paint("FF898B"):Paint("FFD182");
        ShowConnection();
        down.Text="↓ "+Traffic.Format(traffic.Down)+"/s";up.Text="↑ "+Traffic.Format(traffic.Up)+"/s";
        string ago=health.Good.HasValue?"Last OK "+Math.Max(0,(int)(now-health.Good.Value).TotalSeconds)+"s ago":"No success yet";
        age.Text=(health.Good.HasValue?health.Ms+" ms   ·   ":"")+ago;
        mini.Text=down.Text+"    "+up.Text+"    "+ago;
        latency.Text="HTTPS checks";score.Text=health.Recent.Count(x=>x)+" of "+health.Recent.Count+" passed";
        detail.Text=health.Detail+(bad&&health.Failures>0?"  ·  Checks may be blocked.":"");
        volume.Text="Session "+(now-started).ToString(@"hh\:mm\:ss")+"     ↓ "+Traffic.Format(traffic.Received)+"     ↑ "+Traffic.Format(traffic.Sent);
        volume.ToolTip="Total "+Traffic.Format(traffic.Received+traffic.Sent);
        if(tray!=null)tray.Text="Network Pulse | "+s+" | "+down.Text+" "+up.Text;
    }
    public void Draw(double rx,double tx){
        points.Enqueue(new[]{rx,tx});if(points.Count>60)points.Dequeue();
        chart.Children.Clear();double w=chart.ActualWidth;
        double peak=Math.Max(1000,points.Max(p=>Math.Max(p[0],p[1])));
        chart.ToolTip="Last minute   ·   Scale "+Traffic.Format(peak)+"/s";
        for(int i=0;i<3;i++)chart.Children.Add(new Line{X2=w,Y1=2+i*30,Y2=2+i*30,Stroke=Paint("263B53")});
        for(int j=0;j<2;j++){
            Brush ink=j==0?mint:blue;
            var line=new Polyline{Stroke=ink,StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round};
            var fill=new Polygon{Fill=ink,Opacity=0.09};
            int x=60-points.Count;fill.Points.Add(new Point(x*w/59,62));
            foreach(var p in points){var a=new Point(x++*w/59,62-60*p[j]/peak);line.Points.Add(a);fill.Points.Add(a);}
            fill.Points.Add(new Point(w,62));chart.Children.Add(fill);chart.Children.Add(line);
        }
    }
    [STAThread] static void Main(){
        bool first;
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\NetworkPulseShow"))
        using(var mutex=new Mutex(true,"Local\\NetworkPulseWidget",out first)){
            if(!first){
                var args=Environment.GetCommandLineArgs();
                if(!args.Contains("--recover")&&!args.Contains("--signin"))signal.Set();
                return;
            }
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var app=new Application();
            var widget=new Widget();
            var registration=ThreadPool.RegisterWaitForSingleObject(signal,(o,t)=>widget.Dispatcher.BeginInvoke(new Action(widget.Restore)),null,Timeout.Infinite,false);
            app.Run(widget);
            registration.Unregister(null);
        }
    }
}
