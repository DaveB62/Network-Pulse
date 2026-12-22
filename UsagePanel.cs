using System;
using System.Linq;
using Forms=System.Windows.Forms;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Widget {
    StackPanel apps=new StackPanel(),entries=new StackPanel();
    Button appsTab,historyTab;
    Button[] periods=new Button[4];
    CheckBox usageAlerts;
    TextBlock freshness,sectionTitle;
    ScrollViewer list;
    int period=1,requestId;
    bool showApps=true,loadingUsage;
    DateTime due,alertDue,lastWarning;
    string previous;
    static readonly int[] minutes={1,5,60,0};

    void SetupUsage(){
        var tabs=Row(more,10);
        historyTab=ActionButton(tabs,"History","Connection history",()=>ChangeTab(false));
        appsTab=ActionButton(tabs,"Apps","Traffic on the current Windows profile",()=>ChangeTab(true));
        sectionTitle=Label(tabs,"App usage",14,paper,true);
        more.Children.Add(apps);
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-3,7,0,2)};
        apps.Children.Add(bar);
        string[] titles={"1 min","5 min","1 hour","Session"};
        for(int i=0;i<4;i++){
            int key=i;
            periods[i]=ActionButton(bar,titles[i],i==3?"Current network since launch":"Recent usage on this network",()=>SelectPeriod(key));
        }
        list=new ScrollViewer{Content=entries,Height=Math.Max(90,Math.Min(202,SystemParameters.WorkArea.Height-480)),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        apps.Children.Add(list);
        freshness=Label(Row(apps,5),"",11,muted);
        freshness.ToolTip="Windows reports in batches. Shares use reported bytes on this network only.";
        usageAlerts=Option(Row(apps,6),"Warn when one app uses 70% or more","At least 5 MB over five minutes. At most once every 15 minutes.",false);
        usageAlerts.Click+=(s,e)=>alertDue=DateTime.MinValue;
        more.Children.Add(log);
        ChangeTab(true);SelectPeriod(1);
    }
    static void Highlight(Button b,bool selected){
        b.FontWeight=selected?FontWeights.Bold:FontWeights.Normal;
        b.Foreground=selected?mint:muted;
        b.Tag=selected?mint:muted;
    }
    void ChangeTab(bool value){
        showApps=value;
        apps.Visibility=value?Visibility.Visible:Visibility.Collapsed;
        log.Visibility=value?Visibility.Collapsed:Visibility.Visible;
        Highlight(appsTab,value);Highlight(historyTab,!value);
        sectionTitle.Text=value?"App usage":"Connection history";
        if(value)due=DateTime.MinValue;
    }
    void SelectPeriod(int index){
        period=index;
        for(int i=0;i<4;i++)Highlight(periods[i],period==i);
        ClearUsage();
        if(IsLoaded)PollUsage(DateTime.UtcNow);
    }
    void ClearUsage(){
        requestId++;previous=null;due=DateTime.MinValue;
        entries.Children.Clear();list.ScrollToTop();
        freshness.Text="Reading Windows usage…";
    }
    void DisplayUsage(Usage[] rows){
        if(rows==null){
            previous=null;entries.Children.Clear();
            freshness.Text="No active Windows internet profile";return;
        }
        string signature=string.Join("|",rows.Select(x=>x.Name+":"+x.Rx+","+x.Tx));
        if(signature==previous)return;
        var stamp=DateTime.Now.ToString("HH:mm:ss");
        freshness.Text="Windows batches · "+(previous==null?"First read ":"Totals changed ")+stamp;
        previous=signature;
        entries.Children.Clear();
        if(rows.Length==0){
            Label(Row(entries,12),"No usage reported yet. Try a longer period.",12,muted);
            return;
        }
        double total=rows.Sum(x=>x.Total);
        foreach(var item in rows){
            var row=Row(entries,7);row.Margin=new Thickness(0,7,6,0);
            double share=item.Total/total;
            var pct=Label(row,share<0.005?"<1%":share.ToString("0%"),12,paper,true);Right(pct);
            if(item.Icon!=null)row.Children.Add(new Image{Source=item.Icon,Width=16,Height=16,Margin=new Thickness(0,0,6,0)});
            row.ToolTip=item.Name+"\n"+item.Source;
            Label(row,item.Name,13,paper,true);
            var numbers=Row(entries,0);numbers.Margin=new Thickness(0,0,6,3);
            Right(Label(numbers,"↑ "+Traffic.Format(item.Tx),12,blue));
            Label(numbers,"↓ "+Traffic.Format(item.Rx),12,mint);
            var bar=new Grid{Height=3,Background=panel,Margin=new Thickness(0,0,6,0)};
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(share,GridUnitType.Star)});
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-share,GridUnitType.Star)});
            bar.Children.Add(new Border{Background=mint});
            entries.Children.Add(bar);
        }
    }
    async void PollUsage(DateTime now){
        if(loadingUsage||closed)return;
        bool visible=IsVisible&&mode==1&&showApps;
        bool warn=usageAlerts.IsChecked==true && now>=alertDue;
        if((!visible||now<due)&&!warn)return;
        int key=visible?period:1,seq=requestId;
        if(warn&&key!=1&&now<due)key=1;
        loadingUsage=true;
        var from=key==3?started:now.AddMinutes(-minutes[key]);
        try{
            var rows=await Task.Run(()=>Usage.Read(from,now));
            if(closed||seq!=requestId||refresh)return;
            if(key==1&&warn&&usageAlerts.IsChecked==true){
                alertDue=now.AddMinutes(1);
                if(rows!=null&&Usage.Dominates(rows)&&now-lastWarning>=TimeSpan.FromMinutes(15)){
                    lastWarning=now;
                    tray.ShowBalloonTip(5000,Title,rows[0].Name+" used "+(rows[0].Total/rows.Sum(x=>x.Total)).ToString("0%")+" of reported traffic in the last five minutes.",Forms.ToolTipIcon.Info);
                }
            }
            if(key==period&&visible){DisplayUsage(rows);due=now.AddSeconds(10);}
        }catch(Exception){
            if(closed||seq!=requestId)return;
            if(key==period&&visible){
                previous=null;entries.Children.Clear();
                freshness.Text="App data unavailable · retrying in 30 seconds";
                due=now.AddSeconds(30);
            }
            if(key==1)alertDue=now.AddMinutes(1);
        }finally{loadingUsage=false;}
    }
}
