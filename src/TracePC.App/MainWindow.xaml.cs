using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.Storage.Pickers;
using TracePC.Core;
using TracePC.Windows;
using System.Diagnostics;
using System.Collections.ObjectModel;

namespace TracePC.App;
public sealed partial class MainWindow : Window
{
    private readonly Collector collector=new();
    private readonly CancellationTokenSource stop=new();
    private History? history;
    private Snapshot? sample;
    private readonly List<Snapshot> recent=new();
    private readonly List<HistoryPoint> live=new();
    private IReadOnlyList<Finding> findings=[];
    private string page="Overview",sort="CPU";
    private string filter="";
    private bool recording=true, closed=false;
    private int request=0;
    private DateTimeOffset lastSaved=DateTimeOffset.MinValue;
    private readonly SolidColorBrush accent=new(ColorHelper.FromArgb(255,70,216,180));
    private readonly SolidColorBrush blue=new(ColorHelper.FromArgb(255,108,157,255));
    private readonly SolidColorBrush amber=new(ColorHelper.FromArgb(255,244,181,99));
    public MainWindow()
    {
        InitializeComponent(); Title="TracePC — System diagnostics";
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1280,850));
        Closed+=(_,_)=>{closed=true;stop.Cancel();};
        Nav.SelectedItem=Nav.MenuItems[0];
        _=Monitor();
    }
    private async Task Monitor()
    {
        string? historyError=null;
        try { history=await Task.Run(()=>new History()); } catch { historyError=" • History unavailable"; }
        while(!stop.IsCancellationRequested)
        {
            try
            {
                var next=await Task.Run(collector.Sample);
                if(closed)return;
                sample=next; recent.Add(next);
                recent.RemoveAll(x=>x.Time<next.Time.AddMinutes(-15));
                var shortWindow=recent.Where(x=>x.Time>=next.Time.AddSeconds(-60)).ToArray();
                var slowWindow=recent.Where(x=>x.Time>=next.Time.AddMinutes(-10)).ToArray();
                findings=Diagnostics.Evaluate(next,shortWindow).Concat(Diagnostics.Evaluate(next,slowWindow).Where(x=>x.Title=="Potential sustained memory growth")).Distinct().ToArray();
                if(findings.Count>1) findings=findings.Where(x=>x.Title!="No active threshold findings").ToArray();
                live.Add(new(next.Time,next.Cpu,next.Memory?.Percent,next.Gpu,next.DiskBusy,next.NetworkBytesPerSecond,next.ThermalCelsius));
                live.RemoveAll(x=>x.Time<next.Time.AddMinutes(-10));
                if(recording && history!=null && next.Time-lastSaved>=TimeSpan.FromSeconds(15))
                { try {await Task.Run(()=>history.Save(next));lastSaved=next.Time;historyError=null;} catch {historyError=" • History write failed";} }
                if(closed)return;
                Status.Text=$"Updated {next.Time.ToLocalTime():HH:mm:ss}  •  {next.Processes.Count} processes  •  {(recording?"Recording":"Paused")}{historyError}";
                if((page is "Overview" or "Memory" or "Diagnostics") && request==0) Render();
            }
            catch(Exception ex) { if(!closed)Status.Text="Collection failed: "+ex.GetType().Name+" • Retry scheduled"; }
            try { await Task.Delay(TimeSpan.FromSeconds(5),stop.Token); } catch(OperationCanceledException){break;}
        }
    }
    private void ToggleTheme(object sender,RoutedEventArgs e){if(Root!=null){Root.RequestedTheme=sender is ToggleSwitch {IsOn:true}?ElementTheme.Light:ElementTheme.Dark;if(ContentPanel!=null)Render();}}
    private void Navigate(NavigationView sender,NavigationViewSelectionChangedEventArgs e)
    {
        if(e.SelectedItem is not NavigationViewItem item || ContentPanel==null)return;
        page=(string)item.Tag;filter="";request=0;Render();
    }
    private TextBlock Text(string value,double size=14,bool muted=false)
        =>new(){Text=value,FontSize=size,Opacity=muted ? .68 : 1,TextWrapping=TextWrapping.Wrap};
    private TextBlock TitleText(string value,double size=28)=>new(){Text=value,FontSize=size,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
    private StackPanel Stack(double spacing=8)=>new(){Spacing=spacing};
    private Border Panel(UIElement child)=>new(){Child=child,CornerRadius=new CornerRadius(8),Padding=new Thickness(16),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Root.RequestedTheme==ElementTheme.Light?ColorHelper.FromArgb(255,221,226,232):ColorHelper.FromArgb(255,53,62,74)),Background=new SolidColorBrush(Root.RequestedTheme==ElementTheme.Light?ColorHelper.FromArgb(255,250,251,253):ColorHelper.FromArgb(255,29,35,45))};
    private void Add(UIElement element)=>ContentPanel.Children.Add(element);
    private Button Action(string title,Action handler){var b=new Button{Content=title};b.Click+=(_,_)=>handler();return b;}
    private void Header(string title,string desc){Add(TitleText(title));Add(Text(desc,14,true));}
    private void Render()
    {
        ContentPanel.Children.Clear();
        switch(page)
        {
            case "Overview": Overview();break;
            case "Processes": Processes();break;
            case "Memory": Memory();break;
            case "Diagnostics": Findings();break;
            case "Network": Network();break;
            case "Startup": InventoryPage(false);break;
            case "Hardware": InventoryPage(true);break;
            case "History": HistoryPage();break;
            case "Reports": ReportsPage();break;
        }
    }
    private void Overview()
    {
        Header("System overview","Live performance across your PC. Measurements appear as Windows makes them available.");
        if(sample is not {} s){Add(Text("Collecting initial sample…"));return;}
        var grid=new Grid{ColumnSpacing=12,RowSpacing=12};
        for(int i=0;i<3;i++)grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        for(int i=0;i<2;i++)grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        void Tile(int i,string name,string value,string detail,double? percent=null)
        {
            var panel=Stack(8);panel.Children.Add(Text(name,13,true));panel.Children.Add(TitleText(value,27));panel.Children.Add(Text(detail,12,true));
            if(percent is double v)panel.Children.Add(new ProgressBar{Value=Math.Clamp(v,0,100),Height=4,Foreground=accent});
            else panel.Children.Add(new Border{Height=4});
            var b=Panel(panel);Grid.SetColumn(b,i%3);Grid.SetRow(b,i/3);grid.Children.Add(b);
        }
        Tile(0,"CPU",Format.Percent(s.Cpu),Environment.ProcessorCount+" logical processors",s.Cpu);
        Tile(1,"PHYSICAL MEMORY",Format.Percent(s.Memory?.Percent),s.Memory is {} m?$"{Format.Bytes(m.Used)} / {Format.Bytes(m.Total)}":"Unavailable",s.Memory?.Percent);
        Tile(2,"GPU ENGINE",Format.Percent(s.Gpu),"Busiest engine • "+Format.Bytes(s.Vram)+" dedicated use",s.Gpu);
        Tile(3,"DISK",Format.Percent(s.DiskBusy),Format.Rate(s.DiskBytesPerSecond)+" combined I/O",s.DiskBusy);
        Tile(4,"NETWORK",Format.Rate(s.NetworkBytesPerSecond),"Active interfaces • combined traffic");
        Tile(5,"THERMAL ZONE",s.ThermalCelsius is double t?$"{t:0} °C":"—","ACPI firmware zone, not CPU temperature");
        Add(grid);
        Add(Chart("Performance • last 10 minutes",live,TimeSpan.FromMinutes(10)));
        var note=Stack();note.Children.Add(TitleText("Diagnostic summary",18));foreach(var f in findings.Take(3))note.Children.Add(Text(f.Severity+"  ·  "+f.Title));note.Children.Add(Action("Open diagnostics",()=>Select("Diagnostics")));Add(Panel(note));
        Add(Text(s.Unavailable.Count>0?"Unavailable: "+string.Join(" • ",s.Unavailable):"All primary collectors returned data.",12,true));
        Add(Text("System uptime: "+TimeSpan.FromMilliseconds(Environment.TickCount64).ToString(@"d\.hh\:mm\:ss"),12,true));
    }
    private void Select(string tag){Nav.SelectedItem=Nav.MenuItems.OfType<NavigationViewItem>().First(x=>(string)x.Tag==tag);}
    private Border Chart(string caption,IReadOnlyList<HistoryPoint> points,TimeSpan span)
    {
        var p=Stack();p.Children.Add(TitleText(caption,18));
        var legend=new StackPanel{Orientation=Orientation.Horizontal,Spacing=18};
        foreach(var (label,brush) in new[]{("CPU",accent),("Memory",blue),("GPU",amber)}){var t=Text("● "+label,12);t.Foreground=brush;legend.Children.Add(t);}p.Children.Add(legend);
        var canvas=new Canvas{Height=180,MinWidth=200};
        void Draw()
        {
            canvas.Children.Clear();double w=canvas.ActualWidth,h=canvas.Height;if(w<100)return;
            for(int i=0;i<=4;i++)
            {
                double y=7+i*(h-25)/4;var line=new Line{X1=38,X2=w-4,Y1=y,Y2=y,Stroke=new SolidColorBrush(ColorHelper.FromArgb(55,128,144,160)),StrokeThickness=1};canvas.Children.Add(line);
                var t=Text((100-i*25)+"%",10,true);Canvas.SetTop(t,y-6);canvas.Children.Add(t);
            }
            var end=DateTimeOffset.UtcNow;var start=end-span;
            void Plot(Func<HistoryPoint,double?> get,Brush brush)
            {
                Point? prev=null;DateTimeOffset? prevTime=null;
                var visible=points.Where(x=>x.Time>=start && x.Time<=end).ToArray();
                var plotted=visible.Length>1200?visible.Chunk((int)Math.Ceiling(visible.Length/600d)).SelectMany(bucket=>{var present=bucket.Where(x=>get(x)!=null).ToArray();if(present.Length==0)return new[]{bucket[0]};return new[]{present.MinBy(x=>get(x))!,present.MaxBy(x=>get(x))!}.Concat(bucket.Where(x=>get(x)==null).Take(1)).Distinct().OrderBy(x=>x.Time).ToArray();}):visible;
                foreach(var point in plotted)
                {
                    var v=get(point);if(v is null){prev=null;prevTime=null;continue;}
                    var current=new Point(38+(w-42)*(point.Time-start).TotalSeconds/span.TotalSeconds,7+(h-25)*(1-Math.Clamp(v.Value,0,100)/100));
                    if(prev is Point a && prevTime is DateTimeOffset pt && point.Time-pt<=TimeSpan.FromSeconds(Math.Max(45, span.TotalSeconds/300)))canvas.Children.Add(new Line{X1=a.X,Y1=a.Y,X2=current.X,Y2=current.Y,Stroke=brush,StrokeThickness=2});
                    else {var dot=new Ellipse{Width=4,Height=4,Fill=brush};Canvas.SetLeft(dot,current.X-2);Canvas.SetTop(dot,current.Y-2);canvas.Children.Add(dot);}
                    prev=current;prevTime=point.Time;
                }
            }
            Plot(x=>x.Cpu,accent);Plot(x=>x.Ram,blue);Plot(x=>x.Gpu,amber);
            var startLabel=Text(start.ToLocalTime().ToString("HH:mm"),11,true);Canvas.SetLeft(startLabel,38);Canvas.SetTop(startLabel,h-15);canvas.Children.Add(startLabel);
            var endLabel=Text("Now",11,true);Canvas.SetLeft(endLabel,w-30);Canvas.SetTop(endLabel,h-15);canvas.Children.Add(endLabel);
        }
        canvas.SizeChanged+=(_,_)=>Draw();canvas.Loaded+=(_,_)=>Draw();p.Children.Add(canvas);return Panel(p);
    }
    private void Memory()
    {
        Header("Memory analysis","Physical and committed memory measures overlap. They should not be added together.");
        if(sample?.Memory is not {} m){Add(Text("Memory counters unavailable."));return;}
        var p=Stack();p.Children.Add(TitleText(Format.Bytes(m.Used)+" used",28));p.Children.Add(new ProgressBar{Value=m.Percent??0,Foreground=blue,Height=10});p.Children.Add(Text(Format.Bytes(m.Available)+" available • "+Format.Bytes(m.Total)+" usable"));
        Add(Panel(p));
        foreach(var (name,value,desc) in new (string,long?,string)[]{("Available",m.Available,"Free and reclaimable standby memory"),("Commit",m.Commit,"Virtual memory committed by the system"),("Commit limit",m.CommitLimit,"Capacity supported by RAM and page files"),("System cache",m.Cache,"Windows cache counter; overlaps other memory categories"),("Standby cache",m.Standby,"Reclaimable standby pages"),("Compressed",m.Compressed,"Only shown if the Windows provider exposes this counter"),("Hardware reserved (estimate)",m.HardwareReserved,"Installed minus usable physical RAM")})
        {var row=Stack(4);row.Children.Add(Text(name+"  ·  "+Format.Bytes(value)));row.Children.Add(Text(desc,12,true));Add(Panel(row));}
    }
    private void Findings()
    {
        Header("Diagnostics","Evidence-based local rules. Findings are not malware verdicts or definitive hardware diagnoses.");
        if(sample==null){Add(Text("Collecting sample…"));return;}
        foreach(var f in findings)
        {
            var p=Stack();var severity=Text(f.Severity.ToUpperInvariant()+"  •  "+f.Confidence+" confidence",12);severity.Foreground=f.Severity=="Warning"?amber:accent;p.Children.Add(severity);p.Children.Add(TitleText(f.Title,18));p.Children.Add(Text(f.Evidence));p.Children.Add(Text(f.Recommendation,13,true));Add(Panel(p));
        }
    }
    private ListView Rows(IEnumerable<DetailRow> rows,Action<DetailRow>? selected=null)
    {
        var view=new ListView{MaxHeight=560,SelectionMode=selected==null?ListViewSelectionMode.None:ListViewSelectionMode.Single};
        foreach(var r in rows.Take(2000))
        {
            var grid=new Grid{ColumnSpacing=12,Padding=new Thickness(8,6,8,6)};
            grid.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(4,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});
            var a=Text(r.Name,13);var b=Text(r.Detail,12,true);var c=Text(r.Status,12);Grid.SetColumn(b,1);Grid.SetColumn(c,2);grid.Children.Add(a);grid.Children.Add(b);grid.Children.Add(c);
            view.Items.Add(new ListViewItem{Content=grid,Tag=r,HorizontalContentAlignment=HorizontalAlignment.Stretch});
        }
        if(selected!=null)view.SelectionChanged+=(_,_)=>{if(view.SelectedItem is ListViewItem {Tag:DetailRow row})selected(row);};
        return view;
    }
    private TextBox Search(Action<string> changed)
    {var search=new TextBox{PlaceholderText="Search by name or detail",Text=filter};search.TextChanged+=(_,_)=>{filter=search.Text;changed(filter);};return search;}
    private bool Match(DetailRow r,string s)=>string.IsNullOrWhiteSpace(s)||($"{r.Name} {r.Detail} {r.Status}").Contains(s,StringComparison.OrdinalIgnoreCase);
    private void Processes()
    {
        Header("Process inspector","CPU is normalized to all logical processors. Select a process to inspect its executable and offline trust status.");
        if(sample==null){Add(Action("Refresh",Render));return;}
        var toolbar=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10};var sortBox=new ComboBox{ItemsSource=new[]{"CPU","Working set","Private memory","Name"},SelectedItem=sort};toolbar.Children.Add(sortBox);toolbar.Children.Add(Action("Refresh snapshot",Render));Add(toolbar);
        var listHost=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};var detail=Stack();
        void Populate(string term)
        {
            var values=sample!.Processes;
            IEnumerable<ProcessInfo> ordered=sort switch{"Name"=>values.OrderBy(x=>x.Name),"Working set"=>values.OrderByDescending(x=>x.WorkingSet),"Private memory"=>values.OrderByDescending(x=>x.PrivateBytes),_=>values.OrderByDescending(x=>x.Cpu)};
            var filtered=ordered.Where(x=>Match(new(x.Name,x.Path??"",x.Pid.ToString()),term)).ToArray();
            listHost.Content=Rows(filtered.Select(x=>new DetailRow(x.Name,$"CPU {Format.Percent(x.Cpu)}  •  WS {Format.Bytes(x.WorkingSet)}  •  Private {Format.Bytes(x.PrivateBytes)}",$"PID {x.Pid}")),async row=>
            {
                var proc=filtered.FirstOrDefault(x=>"PID "+x.Pid==row.Status);if(proc==null)return;detail.Children.Clear();
                detail.Children.Add(TitleText(proc.Name+" • "+proc.Pid,18));detail.Children.Add(Text(proc.Description??"No executable description available."));detail.Children.Add(Text(proc.Path??"Executable location inaccessible.",12,true));
                var sigText=Text("Checking embedded signature…");detail.Children.Add(sigText);
                var inspected=await Task.Run(()=>(Signature:Inventory.Signature(proc.Path),Parent:Inventory.ParentPid(proc.Pid)));
                sigText.Text=inspected.Signature.Status+" • Publisher: "+(inspected.Signature.Publisher??"Unavailable")+" • Parent PID: "+(inspected.Parent?.ToString()??"Unavailable");
                if(proc.Path!=null && proc.Path.Contains(@"\AppData\Local\Temp\",StringComparison.OrdinalIgnoreCase))detail.Children.Add(Text("Location context: temporary-folder executable. Common for installers; investigate only if unexpected.",12,true));
            });
        }
        sortBox.SelectionChanged+=(_,_)=>{sort=(string?)sortBox.SelectedItem??"CPU";Populate(filter);};Add(Search(Populate));Add(listHost);Add(Panel(detail));Populate(filter);
    }
    private async void Network()
    {
        Header("Network activity","PID-owned IPv4/IPv6 TCP connections and UDP endpoints. UDP shows bound endpoints, not remote peers. Per-process throughput is not measured.");
        Add(Action("Refresh connections",Render));var id=++request;var host=new ContentControl{Content=Text("Reading Windows connection tables…"),HorizontalContentAlignment=HorizontalAlignment.Stretch};Add(host);
        try
        {
            var entries=await Task.Run(Connections.Capture);if(page!="Network"||request!=id||closed)return;
            var names=sample?.Processes.ToDictionary(x=>x.Pid,x=>x.Name)??new Dictionary<int,string>();
            var rows=entries.Select(x=>new DetailRow((names.GetValueOrDefault(x.Pid)??"Unknown")+" • "+x.Pid,$"{x.Local}  →  {x.Remote}",x.Protocol+" • "+x.State)).ToArray();
            host.Content=MakeFilter(rows);
        }catch{host.Content=Text("Connection tables unavailable.");}
    }
    private StackPanel MakeFilter(IReadOnlyList<DetailRow> rows)
    {
        var p=Stack();var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};var label=Text("",12,true);
        void Update(string term){var matches=rows.Where(r=>Match(r,term)).ToArray();label.Text=$"{matches.Length} matches • showing up to 2,000";host.Content=Rows(matches);}
        p.Children.Add(Search(Update));p.Children.Add(label);p.Children.Add(host);Update(filter);return p;
    }
    private async void InventoryPage(bool hardware)
    {
        string expected=hardware?"Hardware":"Startup";
        Header(hardware?"Hardware & drivers":"Startup & services",hardware?"Installed hardware and driver versions as reported by Windows. Latest-version or update availability is not inferred.":"Read-only registry startup entries, Startup folders, visible services and boot/logon scheduled tasks. No startup impact score is inferred.");
        Add(Action("Refresh inventory",Render));var id=++request;var host=new ContentControl{Content=Text("Collecting inventory…"),HorizontalContentAlignment=HorizontalAlignment.Stretch};Add(host);
        try {var rows=await Task.Run(() => hardware ? Inventory.Hardware() : Inventory.Startup());if(closed||page!=expected||request!=id)return;host.Content=MakeFilter(rows);}
        catch {host.Content=Text("Inventory unavailable.");}
    }
    private async void HistoryPage()
    {
        Header("Performance history","Local SQLite storage • aggregate readings every 15 seconds when available • seven-day retention.");
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10};var range=new ComboBox{ItemsSource=new[]{"Last hour","Last 24 hours","Last 7 days"},SelectedIndex=0};bar.Children.Add(range);
        var toggle=new ToggleSwitch{IsOn=recording,OnContent="Recording",OffContent="Paused"};toggle.Toggled+=(_,_)=>recording=toggle.IsOn;bar.Children.Add(toggle);Add(bar);
        var host=Stack();Add(host);int generation=0;
        async Task Load(){var token=++generation;var span=range.SelectedIndex switch{1=>TimeSpan.FromDays(1),2=>TimeSpan.FromDays(7),_=>TimeSpan.FromHours(1)};host.Children.Clear();host.Children.Add(Text("Reading history…"));try{var values=history==null?new List<HistoryPoint>():await Task.Run(()=>history.Read(span));if(token!=generation||closed)return;host.Children.Clear();host.Children.Add(Chart("CPU / memory / GPU",values,span));host.Children.Add(Text($"{values.Count:N0} recorded samples. Breaks indicate missing data."));if(values.Count>0){var last=values[^1];host.Children.Add(Text($"Latest stored disk: {Format.Percent(last.Disk)} • network: {Format.Rate(last.Network)} • ACPI: {last.Thermal?.ToString("0.0")??"—"} °C"));}}catch{host.Children.Clear();host.Children.Add(Text("History unavailable."));}}
        range.SelectionChanged+=async(_,_)=>await Load();bar.Children.Add(Action("Reload",()=>_=Load()));
        bar.Children.Add(Action("Clear history",async()=>{var confirm=new ContentDialog{XamlRoot=Root.XamlRoot,Title="Clear saved history?",Content="This deletes locally stored performance samples, not system files.",PrimaryButtonText="Clear",CloseButtonText="Cancel",DefaultButton=ContentDialogButton.Close};if(await confirm.ShowAsync()==ContentDialogResult.Primary&&history!=null){try{await Task.Run(history.Clear);await Load();}catch{Status.Text="Could not clear history.";}}}));
        await Load();
    }
    private void ReportsPage()
    {
        Header("Diagnostic reports","Export a redacted snapshot. The export includes aggregate readings and finding categories, but no process names, paths, usernames, IP addresses, or raw diagnostic evidence.");
        Add(Action("Export JSON",()=>_=Export(false)));Add(Action("Export HTML",()=>_=Export(true)));
        Add(Text("Review any report before sharing. Hardware capacity and timestamps remain visible.",12,true));
    }
    private async Task Export(bool html)
    {
        if(sample==null){Status.Text="Wait for initial sample before exporting.";return;}
        try
        {
            var output=Reports.Create(sample,findings);var picker=new FileSavePicker{SuggestedFileName="TracePC-report-"+DateTime.Now.ToString("yyyyMMdd-HHmm")};picker.FileTypeChoices.Add(html?"HTML report":"JSON report",new List<string>{html?".html":".json"});
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file=await picker.PickSaveFileAsync();if(file==null)return;await global::Windows.Storage.FileIO.WriteTextAsync(file,html?output.Html:output.Json);Status.Text="Report saved • "+file.Name;
        }catch(Exception ex){Status.Text="Export failed: "+ex.GetType().Name;}
    }
}
