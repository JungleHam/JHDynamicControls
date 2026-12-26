using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Shell;
using System.Text.Json;
using System.Windows.Threading;

namespace JH;

internal record Layout(string Title,string Photo,string Family,string Clip,double Left,double Right,double[][]? Points=null,double? CameraY=null)
{
    public static readonly string Assets=Path.Combine(AppContext.BaseDirectory,"assets");
    public static Layout[] All()=>JsonSerializer.Deserialize<Layout[]>(File.ReadAllText(Path.Combine(Assets,"layouts.json")))!
        .Where(x=>Path.GetFileName(x.Photo)==x.Photo&&File.Exists(Path.Combine(Assets,x.Photo))).ToArray();
    public string Label(string id)=>id switch{
        "DpadUp"=>"↑","DpadDown"=>"↓","DpadLeft"=>"←","DpadRight"=>"→","Move"=>"L","Look"=>"R",
        _ when Family=="PS"=>id switch{"A"=>"×","B"=>"○","X"=>"□","Y"=>"△","LB"=>"L1","LT"=>"L2","LS"=>"L3","RB"=>"R1","RT"=>"R2","RS"=>"R3","View"=>"Share","Menu"=>"Opt",_=>id},
        _=>id};
}
internal sealed partial class Viewer:Window
{
    const string Ink="#F2F6FC", Muted="#ABB9CF", Teal="#64EDCD", Violet="#B5A7FF", Slate="#1A2333";
    static readonly Dictionary<string,SolidColorBrush> palette=[];
    static SolidColorBrush Paint(string color){
        if(!palette.TryGetValue(color,out var b)){b=new((Color)ColorConverter.ConvertFromString(color));b.Freeze();palette[color]=b;}
        return b;
    }
    readonly Prefs p;
    readonly Vodka feed;
    readonly Layout[] pads=Layout.All();
    Layout Current=>pads.FirstOrDefault(x=>x.Title==p.Pad)??pads[0];
    readonly Grid page=new();
    readonly Border shell=new(){CornerRadius=new(16),BorderThickness=new(1),BorderBrush=Paint("#344259"),ClipToBounds=true};
    readonly Popup popup=new(){AllowsTransparency=true,StaysOpen=false,Placement=PlacementMode.Bottom,VerticalOffset=5};
    readonly DispatcherTimer save=new(){Interval=TimeSpan.FromMilliseconds(400)};
    IntPtr hwnd;
    bool hotkey;
    Rect lastFloating=Rect.Empty;
    Point? pendingDrag;
    double dragFraction;
    double dragHeaderOffset;
    string? rendered;
    FrameworkElement? picture;
    string? photo;
    public Viewer(Vodka v,Prefs prefs)
    {
        feed=v;p=prefs;feed.Preferences=p;
        if(!Routing.Bases.Contains(p.Mode))p.Mode="Automatic";
        if(!Routing.Layers.Contains(p.Layer))p.Layer="Follow events";
        p.Scale=Math.Clamp(p.Scale,.8,1.4);p.Opacity=Math.Clamp(p.Opacity,.32,1);
        Title="JH Dynamic Controls";
        FontFamily=new FontFamily("Segoe UI");Foreground=Paint(Ink);
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
        ResizeMode=ResizeMode.CanResize; ShowActivated=false;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        MinWidth=660;MinHeight=405;Width=Math.Clamp(p.Width,MinWidth,3840);Height=Math.Clamp(p.Height,MinHeight,2160);
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,GlassFrameThickness=new Thickness(0),ResizeBorderThickness=new Thickness(7),CornerRadius=new CornerRadius(15)});
        page.Margin=new Thickness(18,10,18,10);
        shell.Child=page;Content=shell;
        save.Tick+=(_,_)=>{save.Stop();Save();};
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(Message);
            hotkey=Desktop.RegisterHotKey(hwnd,57,0x4003,0x7A);
            if(!hotkey)p.Pass=false;
            Desktop.Clicks(hwnd,p.Pass);
        };
        Loaded+=(_,_)=>{Desktop.Restore(hwnd,p);Redraw();};
        LocationChanged+=(_,_)=>QueueSave();
        SizeChanged+=(_,_)=>QueueSave();
        Closing+=(_,_)=>{Save();if(hotkey)Desktop.UnregisterHotKey(hwnd,57);};
        StateChanged+=(_,_)=>{pendingDrag=null;Redraw();QueueSave();};
        MouseLeftButtonDown+=BeginWindowDrag;
        MouseMove+=ContinueWindowDrag;
        MouseLeftButtonUp+=(_,_)=>EndWindowDrag();
        LostMouseCapture+=(_,_)=>pendingDrag=null;
        feed.Changed=()=>Redraw(true);
        Redraw();
    }
    IntPtr Message(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x312&&w.ToInt32()==57){handled=true;TogglePass();}
        return IntPtr.Zero;
    }
    void TogglePass(){
        if(!hotkey)return;
        p.Pass=!p.Pass;Desktop.Clicks(hwnd,p.Pass);Refresh();
    }
    bool FillsWorkArea(){
        if(hwnd==IntPtr.Zero||!Desktop.GetWindowRect(hwnd,out var r)||!Desktop.WorkArea(hwnd,out var w))return false;
        return r.Right-r.Left>=w.Right-w.Left-16&&r.Bottom-r.Top>=w.Bottom-w.Top-16;
    }
    bool IsExpanded()=>WindowState==WindowState.Maximized||FillsWorkArea();
    Rect WorkArea(){
        if(hwnd!=IntPtr.Zero&&Desktop.WorkArea(hwnd,out var w)&&PresentationSource.FromVisual(this)?.CompositionTarget is { } target){
            var a=target.TransformFromDevice.Transform(new Point(w.Left,w.Top));
            var b=target.TransformFromDevice.Transform(new Point(w.Right,w.Bottom));
            return new Rect(a,b);
        }
        return SystemParameters.WorkArea;
    }
    static bool RegularSize(Rect r,Rect work)=>!r.IsEmpty&&r.Width>=660&&r.Height>=405&&
        r.Width<work.Width-12&&r.Height<work.Height-12;
    void RememberFloating(){
        if(WindowState!=WindowState.Normal||FillsWorkArea()||!IsLoaded)return;
        var r=new Rect(Left,Top,ActualWidth,ActualHeight);
        // Preserve a genuinely floating size rather than a full-height snapped window.
        if(RegularSize(r,WorkArea()))lastFloating=r;
    }
    void RestoreFloating(Point? physicalCursor=null){
        var work=WorkArea();
        Rect target=RegularSize(lastFloating,work)?lastFloating:RegularSize(RestoreBounds,work)?RestoreBounds:
            new Rect(work.Left+(work.Width-Math.Min(1180,work.Width*.8))/2,
                work.Top+(work.Height-Math.Min(750,work.Height*.8))/2,
                Math.Max(MinWidth,Math.Min(1180,work.Width*.8)),Math.Max(MinHeight,Math.Min(750,work.Height*.8)));
        double width=Math.Max(MinWidth,Math.Min(target.Width,work.Width-16));
        double height=Math.Max(MinHeight,Math.Min(target.Height,work.Height-16));
        var position=target.TopLeft;
        if(physicalCursor is Point screen&&PresentationSource.FromVisual(this)?.CompositionTarget is { } ct){
            var cursor=ct.TransformFromDevice.Transform(screen);
            position=new Point(cursor.X-width*dragFraction,cursor.Y-dragHeaderOffset);
        }else{
            position.X=Math.Clamp(position.X,work.Left,Math.Max(work.Left,work.Right-width));
            position.Y=Math.Clamp(position.Y,work.Top,Math.Max(work.Top,work.Bottom-height));
        }
        WindowState=WindowState.Normal;
        Width=width;Height=height;Left=position.X;Top=position.Y;
        lastFloating=new Rect(Left,Top,width,height);
        Refresh();
    }
    internal void ToggleWindowSize(){
        if(IsExpanded())RestoreFloating();
        else{RememberFloating();WindowState=WindowState.Maximized;}
    }
    void BeginWindowDrag(object sender,MouseButtonEventArgs e){
        if(e.Handled||e.ButtonState!=MouseButtonState.Pressed)return;
        if(e.ClickCount==2){e.Handled=true;ToggleWindowSize();return;}
        if(!IsExpanded()){
            RememberFloating();
            try{DragMove();}catch(InvalidOperationException){}
            return;
        }
        var start=e.GetPosition(this);
        pendingDrag=start;
        dragFraction=Math.Clamp(start.X/Math.Max(1,ActualWidth),0,1);
        dragHeaderOffset=Math.Clamp(start.Y,12,40);
        CaptureMouse();e.Handled=true;
    }
    void ContinueWindowDrag(object sender,MouseEventArgs e){
        if(pendingDrag is not Point start)return;
        if(e.LeftButton!=MouseButtonState.Pressed){EndWindowDrag();return;}
        var now=e.GetPosition(this);
        if(Math.Abs(now.X-start.X)<SystemParameters.MinimumHorizontalDragDistance&&
            Math.Abs(now.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance)return;
        var screen=PointToScreen(now);
        EndWindowDrag();
        RestoreFloating(screen);
        try{DragMove();}catch(InvalidOperationException){}
    }
    void EndWindowDrag(){pendingDrag=null;if(IsMouseCaptured)ReleaseMouseCapture();}
    void QueueSave(){if(!IsLoaded)return;save.Stop();save.Start();}
    void Save(){
        if(hwnd==IntPtr.Zero)return;
        RememberFloating();
        if(WindowState==WindowState.Normal&&!FillsWorkArea()&&Desktop.GetWindowRect(hwnd,out var r)){
            p.X=r.Left;p.Y=r.Top;p.Width=ActualWidth;p.Height=ActualHeight;
        }
        p.Save();
    }
    static TextBlock Txt(string s,double size=14,string color=Ink,bool bold=false)=>new(){
        Text=s,FontSize=size,Foreground=Paint(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    static StackPanel Stack(bool horizontal=false)=>new(){Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical};
    static Border Box(UIElement child,string color,double radius=8)=>new(){Child=child,Background=Paint(color),CornerRadius=new(radius)};
    static Viewbox Fit(UIElement child)=>new(){Child=child,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left};
    static Grid Columns(params double[] widths){
        var grid=new Grid();
        foreach(var width in widths)grid.ColumnDefinitions.Add(new(){Width=width==0?new GridLength(1,GridUnitType.Star):new GridLength(width)});
        return grid;
    }
    static void Put(Grid g,UIElement item,int col,int row=0){Grid.SetColumn(item,col);Grid.SetRow(item,row);g.Children.Add(item);}
    static Border Link(string caption,Action<Border> click,bool on=false,string? tip=null){
        var b=Box(Txt(caption,14,on?Teal:Ink,true),on?"#203D42":Slate,8);
        b.Padding=new(13,8,13,8);b.Margin=new(3,0,3,0);b.Cursor=Cursors.Hand;b.Focusable=true;b.ToolTip=tip;
        b.MouseEnter+=(_,_)=>b.Background=Paint("#30445A");
        b.MouseLeave+=(_,_)=>b.Background=Paint(on?"#203D42":Slate);
        b.MouseLeftButtonDown+=(_,e)=>e.Handled=true;
        b.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;click(b);};
        b.KeyDown+=(_,e)=>{if(e.Key is Key.Enter or Key.Space){e.Handled=true;click(b);}};
        return b;
    }
    void Menu(Border anchor,IEnumerable<(string label,bool selected,Action action)> items)
    {
        var list=Stack();
        foreach(var (name,selected,action) in items){
            var b=Link((selected?"✓   ":"     ")+name,_=>{popup.IsOpen=false;action();},selected);
            b.Margin=new(1,1,1,1);list.Children.Add(b);
        }
        var tile=Box(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Min(580,SystemParameters.WorkArea.Height*.72)},"#111927");
        tile.Padding=new(6);tile.BorderBrush=Paint("#40536A");tile.BorderThickness=new(1);tile.MinWidth=194;
        popup.PlacementTarget=anchor;popup.Child=tile;popup.IsOpen=true;
    }
    void Pick(Border b,IEnumerable<string> choices,string current,Action<string> apply)=>Menu(b,choices.Select(x=>(x,x==current,(Action)(()=>{apply(x);Refresh();}))));
    void Options(Border b)=>Menu(b,[
        ("Half Throttle…",p.HalfThrottle,ThrottleSettings),
        ("Clear background",p.Clear,()=>{p.Clear=!p.Clear;Refresh();}),
        ("Opacity  "+p.Opacity.ToString("P0")+"   −",false,()=>{p.Opacity=Math.Max(.35,p.Opacity-.1);Refresh();}),
        ("Opacity  +",false,()=>{p.Opacity=Math.Min(1,p.Opacity+.1);Refresh();}),
        ("Text size  "+p.Scale.ToString("P0")+"   −",false,()=>{p.Scale=Math.Max(.8,p.Scale-.1);Refresh();}),
        ("Text size  +",false,()=>{p.Scale=Math.Min(1.4,p.Scale+.1);Refresh();}),
        (hotkey?"Click through   Ctrl+Alt+F11":"Click through unavailable",p.Pass,TogglePass),
        ("Reconnect / refresh",false,()=>{if(!feed.Connected)_=feed.Connect();else Redraw();}),
        ("Reset appearance",false,()=>{p.Clear=p.Pass=false;Desktop.Clicks(hwnd,false);p.Opacity=p.Scale=1;p.Pin=true;Refresh();})
    ]);
    void Refresh(){Redraw();QueueSave();}
    FrameworkElement Header(){
        var row=Stack(true);
        var logo=Box(Txt(" JH ",17,"#0A1922",true),Teal);logo.Padding=new(3,6,3,6);logo.Margin=new(0,0,11,0);
        row.Children.Add(logo); row.Children.Add(Txt("Dynamic Controls",20,Ink,true));
        var status=Txt(feed.Connected?"●  Connected":"○  Disconnected",14,feed.Connected?Teal:"#FFC587",true);
        status.Margin=new(23,0,20,0);status.ToolTip=feed.Source;row.Children.Add(status);
        row.Children.Add(Link(Current.Title+"  ▾",b=>Pick(b,pads.Select(x=>x.Title),Current.Title,x=>p.Pad=x)));
        row.Children.Add(Link(p.Mode+"  ▾",b=>Pick(b,Routing.Bases,p.Mode,x=>{p.Mode=x;p.Layer=x=="Automatic"?"Follow events":"None";}),true));
        row.Children.Add(Link((p.Layer=="None"?"+ State":p.Layer)+"  ▾",b=>Pick(b,Routing.Layers,p.Layer,x=>p.Layer=x),p.Layer!="None"&&p.Layer!="Follow events","Secondary state"));
        row.Children.Add(Link(p.ListView?"Gamepad":"List",_=>{p.ListView=!p.ListView;Refresh();},false,"Switch between keycaps and full action list"));
        row.Children.Add(Link(p.Compact?"Detail":"Compact",_=>{
            p.Compact=!p.Compact;
            if(WindowState==WindowState.Normal)Height=Math.Max(MinHeight,Height*(p.Compact?.72:1/.72));
            Refresh();
        },p.Compact));
        row.Children.Add(Link("Pin",_=>{p.Pin=!p.Pin;Refresh();},p.Pin,"Always on top"));
        row.Children.Add(Link("⚙",Options,false,"Window settings and Half Throttle"));
        row.Children.Add(Link("—",_=>WindowState=WindowState.Minimized,false,"Minimize"));
        row.Children.Add(Link(IsExpanded()?"❐":"□",_=>ToggleWindowSize(),false,IsExpanded()?"Restore floating window":"Maximize window"));
        row.Children.Add(Link("×",_=>Close(),false,"Close companion"));
        var header=new Viewbox{Child=row,Stretch=Stretch.Uniform,MaxHeight=42,Margin=new(0,3,0,10)};
        return header;
    }
    FrameworkElement Photo(){
        var d=Current;
        if(picture!=null&&photo==d.Photo)return picture;
        var bits=new BitmapImage();
        bits.BeginInit();bits.CacheOption=BitmapCacheOption.OnLoad;bits.DecodePixelWidth=1280;
        bits.UriSource=new Uri(Path.Combine(Layout.Assets,d.Photo));bits.EndInit();bits.Freeze();
        double h=500.0*bits.PixelHeight/bits.PixelWidth;
        var clip=Geometry.Parse(d.Clip);var bounds=clip.Bounds;
        var canvas=new Canvas{Width=bounds.Width+6,Height=bounds.Height+34};
        var img=new Image{Source=bits,Width=500,Height=h,Clip=clip,Stretch=Stretch.Fill};
        RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
        Canvas.SetLeft(img,3-bounds.Left);Canvas.SetTop(img,32-bounds.Top);canvas.Children.Add(img);
        foreach(bool left in new[]{true,false}){
            double x=(left?d.Left:d.Right)-bounds.Left+3;
            var label=Txt(d.Label(left?"LT":"RT")+"  /  "+d.Label(left?"LB":"RB"),bounds.Width/29,left?Teal:Violet,true);
            label.TextAlignment=TextAlignment.Center;label.Width=100;
            Canvas.SetLeft(label,x-50);canvas.Children.Add(label);
            canvas.Children.Add(new System.Windows.Shapes.Line{X1=x,X2=x,Y1=22,Y2=35,Stroke=label.Foreground,StrokeThickness=1.2});
        }
        photo=d.Photo;
        return picture=new Viewbox{Child=canvas,Stretch=Stretch.Uniform,Margin=new(18,5,18,0)};
    }
    FrameworkElement Side(Row[] rows,bool right)
    {
        var col=new UniformGrid{Columns=1,Rows=rows.Length};
        foreach(var r in rows){
            var grid=Columns(61,0);
            var label=Current.Label(r.Id);
            var hue=right?Violet:Teal;
            if(Current.Family=="Xbox")hue=r.Id switch{"A"=>"#8CEC97","X"=>"#83C7FF","Y"=>"#FFDA7B","B"=>"#FF968F",_=>hue};
            var tag=Txt(label,label.Length>3?12:label.Length==1?19:15,hue,true);
            tag.HorizontalAlignment=HorizontalAlignment.Center;
            var key=Box(tag,right?"#292944":"#163437",10);
            key.Height=p.Compact?30:37;key.Width=47;key.VerticalAlignment=VerticalAlignment.Center;
            Put(grid,key,0);
            var text=Stack();text.VerticalAlignment=VerticalAlignment.Center;
            if(!p.Compact)text.Children.Add(Txt(r.Action,13.5*p.Scale,Muted));
            var keys=Txt(r.Key==""?"—":r.Key,(p.Compact?17:17.5)*p.Scale,r.Key==""?Muted:Ink,true);
            text.Children.Add(keys);
            Put(grid,Fit(text),1);
            var tile=Box(grid,p.Clear?"#D80D1521":"#A0141E2D",9);
            tile.Margin=new(0,2,0,2);tile.Padding=new(1,0,8,0);
            tile.ToolTip=label+"   "+r.Action+"    "+r.Key;
            col.Children.Add(tile);
        }
        return col;
    }
    public void Redraw(bool animate=false){
        Topmost=p.Pin;Opacity=p.Opacity;
        shell.Background=p.Clear?Brushes.Transparent:Paint("#0C121E");
        shell.BorderBrush=p.Clear?Brushes.Transparent:Paint("#304057");
        var keys=feed.Bindings??new Keys();
        var card=Routing.Display(keys,feed.State,p.Mode,p.Layer,p.HalfThrottle?feed.LivePressure:(ushort)0);
        if(picture!=null && picture.Parent is Panel old)old.Children.Remove(picture);
        page.Children.Clear();page.RowDefinitions.Clear();
        page.RowDefinitions.Add(new(){Height=GridLength.Auto});page.RowDefinitions.Add(new());
        page.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var top=Stack();
        top.Children.Add(Header());
        top.Children.Add(ThrottleBand(keys));
        Put(page,Box(top,p.Clear?"#EB0D1521":"#00000000"),0,0);
        if(!p.ListView && Current.Points is {Length:9}){
            DrawPad(card,keys,animate);
            rendered=card.Context;
            return;
        }
        var body=Columns(292,560,292); body.Width=1144;body.Height=p.Compact?386: Math.Max(490,475*p.Scale);
        Put(body,Side(card.Left,false),0);Put(body,Side(card.Right,true),2);
        var middle=new Grid();
        middle.RowDefinitions.Add(new(){Height=GridLength.Auto});middle.RowDefinitions.Add(new());
        middle.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var title=Stack();title.HorizontalAlignment=HorizontalAlignment.Center;
        var context=Txt(card.Context,p.Compact?23:29,Ink,true);context.HorizontalAlignment=HorizontalAlignment.Center;title.Children.Add(context);
        string note=p.Pass?"Click through   ·   Ctrl+Alt+F11 to unlock":feed.Warning??(!feed.Gate||!keys.On("Enabled")?"Keyboard input off":card.Note);
        var detail=Txt(note,14,feed.Warning!=null?"#FFC587":Teal,true);detail.HorizontalAlignment=HorizontalAlignment.Center;
        title.Children.Add(detail);title.ToolTip="Automatic displays the last reported route. VODKA reports four pad sources and can omit transitions.";
        Put(middle,Box(title,p.Clear?"#D80D1521":"#00000000"),0);
        if(!p.Clear)Put(middle,new Border{Background=new RadialGradientBrush(Color.FromRgb(47,73,93),Color.FromArgb(0,23,38,56))},0,1);
        Put(middle,Photo(),0,1);
        if(!p.Compact){
            var caption=Txt(feed.Bindings==null?"Waiting for bindings.ini":!feed.Gate||!keys.On("Enabled")?"Configured bindings only":"KEYBOARD  /  MOUSE     •     "+Current.Title.ToUpperInvariant(),12,Muted,true);
            caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new(0,12,0,0);
            Put(middle,Box(caption,p.Clear?"#D80D1521":"#00000000"),0,2);
        }
        Put(body,middle,1);
        Put(page,new Viewbox{Child=body},0,1);
        if(!p.Compact&&feed.Bindings!=null&&card.Extra.Count>0){
            var deck=Stack();deck.Width=1144;
            var line=Txt("ADDITIONAL ACTIONS",12,Teal,true);line.Margin=new(2,10,0,5);deck.Children.Add(line);
            var chips=new UniformGrid{Columns=4};
            foreach(var r in card.Extra){
                var chip=Stack(true);chip.Children.Add(Txt(r.Action+"    ",13.5*p.Scale,Muted));chip.Children.Add(Txt(r.Key,15*p.Scale,Ink,true));
                var tile=Box(Fit(chip),Slate);tile.Padding=new(10,7,10,7);tile.Margin=new(2);
                tile.ToolTip=r.Action+"   "+r.Key;chips.Children.Add(tile);
            }
            deck.Children.Add(chips);Put(page,new Viewbox{Child=deck,MaxHeight=185},0,2);
        }
        if(animate&&rendered!=card.Context)body.BeginAnimation(OpacityProperty,new DoubleAnimation(.76,1,TimeSpan.FromMilliseconds(170)));
        rendered=card.Context;
    }
}
