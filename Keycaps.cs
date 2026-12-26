using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Input;

namespace JH;
internal sealed partial class Viewer
{
    BitmapSource? padImage;
    string? loadedPhoto;
    static string Glyph(string value)=>value.ToLowerInvariant() switch {
        "up"=>"↑","down"=>"↓","left"=>"←","right"=>"→","enter"=>"↵","backspace"=>"⌫",
        "mouse1"=>"LMB","mouse2"=>"RMB","mouse3"=>"MMB","mouse4"=>"M4","mouse5"=>"M5",
        "wheelup"=>"Wh ↑","wheeldown"=>"Wh ↓","capslock"=>"Caps","" => "–",_=>value
    };
    static string ShortKey(string raw)=>Glyph(raw.Split(" / ")[0]);
    void DrawPad(Card card,Keys keys,bool animate)
    {
        var d=Current;
        var points=d.Points!;
        var rows=card.Left.Concat(card.Right).ToDictionary(r=>r.Id);
        var geometry=Geometry.Parse(d.Clip);
        var clip=geometry.Bounds;
        const double width=1000,top=82;
        var zoom=width/clip.Width;
        double X(double v)=>(v-clip.Left)*zoom;
        double Y(double v)=>top+(v-clip.Top)*zoom;
        double height=clip.Height*zoom+top+6;
        var pad=new Canvas{Width=width,Height=height};
        var surface=new Grid();
        if(!p.Clear)surface.Background=new RadialGradientBrush(Color.FromRgb(47,74,98),Color.FromArgb(0,18,25,41));
        void At(FrameworkElement e,double x,double y,double w,double h){
            e.Width=w;e.Height=h;Canvas.SetLeft(e,x-w/2);Canvas.SetTop(e,y-h/2);
            pad.Children.Add(e);
        }
        if(padImage==null||loadedPhoto!=d.Photo){
            var photoBits=new BitmapImage();
            photoBits.BeginInit();photoBits.CacheOption=BitmapCacheOption.OnLoad;photoBits.DecodePixelWidth=1300;
            photoBits.UriSource=new Uri(Path.Combine(Layout.Assets,d.Photo));photoBits.EndInit();photoBits.Freeze();
            padImage=photoBits;loadedPhoto=d.Photo;
        }
        var photoHeight=500.0*padImage.PixelHeight/padImage.PixelWidth;
        var image=new Image{Source=padImage,Width=500,Height=photoHeight,Clip=geometry,Stretch=Stretch.Fill,
            RenderTransform=new ScaleTransform(zoom,zoom)};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        Canvas.SetLeft(image,X(0));Canvas.SetTop(image,Y(0));pad.Children.Add(image);

        var context=Txt(card.Context,32,Ink,true);context.HorizontalAlignment=HorizontalAlignment.Center;
        string evidence=p.Pass?"Ctrl+Alt+F11 to unlock":feed.Warning??(!feed.Gate||!keys.On("Enabled")?"Keyboard input off":card.Note);
        var note=Txt(evidence,17,Teal,true);note.HorizontalAlignment=HorizontalAlignment.Center;
        var tip=Txt("Hover a key for its action",16,Muted);
        tip.HorizontalAlignment=HorizontalAlignment.Center;
        var info=Stack();info.Children.Add(context);info.Children.Add(note);info.Children.Add(tip);
        foreach(var child in new[]{context,note,tip})child.TextAlignment=TextAlignment.Center;
        var panel=Box(info,p.Clear?"#EC0F1928":"#00000000",14);panel.Padding=new(4);
        At(panel,500,top+(height-top)*.806,415,112);
        if(card.Extra.Count!=0 && !p.Compact){
            var more=Link("Additional actions   +",b=>Menu(b,card.Extra.Select(r=>(r.Action+"      "+r.Key,false,(Action)(()=>{})))));
            more.HorizontalAlignment=HorizontalAlignment.Center;
            At(more,500,height-41,200,40);
        }
        string Button(string id)=>id switch{
            "Move"=>d.Family=="PS"?"L":"LS","Look"=>d.Family=="PS"?"R":"RS",
            "View" when d.Title=="DualSense"=>"Create",_=>d.Label(id)};
        void Interactive(FrameworkElement target,Row r,string? label=null){
            var badge=label??Button(r.Id);
            var desc=badge+"   ·   "+r.Action+"   ·   "+(r.Key==""?"Unbound":r.Key);
            target.ToolTip=desc;ToolTipService.SetInitialShowDelay(target,200);
            target.MouseEnter+=(_,_)=>{
                context.Text=badge+"   "+r.Action;context.FontSize=24;
                note.Text=r.Key.Length>0?r.Key:"Unbound";note.FontSize=21;
                tip.Text=card.Context;
            };
            target.MouseLeave+=(_,_)=>{
                context.Text=card.Context;context.FontSize=32;
                note.Text=evidence;note.FontSize=17;
                tip.Text="Hover a key for its action";
            };
        }
        Border Key(string value,double size,string fill="#F3F7FC",double corner=9){
            var text=Txt(value,size*p.Scale,"#0C1522",true);
            text.FontFamily=new FontFamily("Segoe UI Variable Display");text.FontWeight=FontWeights.Bold;
            var glyph=Fit(text);glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Center;
            var b=Box(glyph,fill,corner);
            b.BorderBrush=Paint("#9AAEC2");b.BorderThickness=new(1,1,1,4);
            b.Padding=new(4,0,4,1);
            var rim=Box(b,"#09131F",corner+1);
            rim.BorderBrush=Paint("#09131F");
            rim.BorderThickness=new(1.25);
            return rim;
        }
        void Cap(string id,double x,double y,double w,double h,string? key=null,string? marker=null,string accent=Teal,double size=26){
            var r=rows[id];
            var value=key??ShortKey(r.Key);
            var group=new Grid();
            var button=Key(value,size);
            group.Children.Add(button);
            if(marker!=null){
                var tag=Txt(marker,14,"#07121D",true);tag.HorizontalAlignment=HorizontalAlignment.Center;
                var badge=Box(tag,accent,10);badge.BorderThickness=new(1.5);badge.BorderBrush=Paint("#091421");
                badge.HorizontalAlignment=HorizontalAlignment.Left;badge.VerticalAlignment=VerticalAlignment.Top;
                badge.MinWidth=23;badge.Height=23;badge.Padding=new(3,0,3,0);badge.Margin=new(-13,-14,0,0);
                badge.IsHitTestVisible=false;group.Children.Add(badge);
            }
            Interactive(group,r);
            At(group,x,y,w,h);
        }
        // Shoulder pairs sit just above the portions hidden by a frontal photo.
        foreach(bool left in new[]{true,false}){
            var anchor=X(left?d.Left:d.Right);
            var x=Math.Clamp(anchor,144,width-144);
            var color=left?Teal:Violet;
            pad.Children.Add(new System.Windows.Shapes.Line{X1=x,Y1=57,X2=anchor,Y2=top+13,Stroke=Paint(color),StrokeThickness=2});
            foreach(int n in new[]{0,1}){
                string id=(left?"L":"R")+(n==0?"T":"B");
                var chip=Columns(49,0);
                var tag=Txt(Button(id),21,color,true);tag.HorizontalAlignment=HorizontalAlignment.Center;Put(chip,tag,0);
                var k=Key(ShortKey(rows[id].Key),24);k.Margin=new(0,3,4,3);Put(chip,k,1);
                var tile=Box(chip,"#192638",11);
                tile.BorderThickness=new(1);tile.BorderBrush=Paint("#46556C");
                Interactive(tile,rows[id]);
                At(tile,x+(left?1:-1)*(n==0?-73:73),34,139,58);
            }
        }
        double PX(int i)=>X(points[i][0]);
        double PY(int i)=>Y(points[i][1]);
        Cap("View",PX(0),PY(0),54,43,size:23);
        Cap("Menu",PX(1),PY(1),58,43,size:22);
        double dx=PX(4),dy=PY(4),delta=points[4][2]*zoom;
        foreach(var (id,col,row) in new[]{("DpadUp",0,-1),("DpadLeft",-1,0),("DpadRight",1,0),("DpadDown",0,1)}){
            Cap(id,dx+delta*col,dy+delta*row,Math.Min(52,delta-1),Math.Min(47,delta-3),size:29);
        }
        foreach(var (i,id,hue) in new[]{(5,"Y","#FFE27A"),(6,"X","#83C7FF"),(7,"B","#FFA297"),(8,"A","#80ECB6")}){
            var value=ShortKey(rows[id].Key);
            double w=value.Length>=4?78:60;
            Cap(id,PX(i),PY(i),w,47,marker:Button(id),accent:hue,size:value.Length>=4?22:27);
        }
        // A conventional WASD cluster represents the stick axis. Stick clicks
        // have their own keyboard key immediately below each physical stick.
        var move=rows["Move"];
        var parts=move.Key.Split("  ",StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        double mx=PX(2),my=PY(2);
        bool diamond=parts.Length==4 && (move.Action.StartsWith("Lean")||move.Action.StartsWith("Pitch"));
        if(parts.Length==4){
            foreach(var (i,x,y) in new[]{(0,0,-1),(1,-1,0),(2,0,0),(3,1,0)}){
                var key=Key(ShortKey(parts[i]),24,"#C8FFF2",8);
                Interactive(key,new Row("Move",new[]{"Up","Left","Down","Right"}[i],parts[i]),"Left stick");
                double keyWidth=x==0&&y==-1||diamond?Math.Max(43,Math.Min(95,ShortKey(parts[i]).Length*19)):43;
                if(diamond)At(key,mx+x*51,my+(i==0?-48:i==2?43:0),keyWidth,40);
                else At(key,mx+x*46,my+19+y*45,keyWidth,42);
            }
        }else if(parts.Length==2){
            for(int i=0;i<2;i++)Cap("Move",mx+(i==0?-28:28),my,52,46,ShortKey(parts[i]));
        }else Cap("Move",mx,my,97,48);
        Cap("LS",mx,my+(diamond?96:76),84,43,marker:Button("LS"),size:22);
        double rx=PX(3),ry=PY(3);
        var look=rows["Look"];
        if(look.Key.Contains("  ")){
            var directions=look.Key.Split("  ",StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            if(directions.Length==4){
                for(int i=0;i<4;i++){
                    var key=Key(ShortKey(directions[i]),24,"#E1DBFF",8);
                    Interactive(key,new Row("Look",new[]{"Up","Left","Down","Right"}[i],directions[i]),"Right stick");
                    At(key,rx+new[]{0,-46,0,46}[i],ry+(i==0?-25:19),43,42);
                }
            }else Cap("Look",rx,ry,112,46);
        }else{
            var mouse=Key(ShortKey(look.Key),24,"#E1DBFF");
            At(mouse,rx,ry,111,48);Interactive(mouse,look);
        }
        Cap("RS",rx,ry+76,76,43,marker:Button("RS"),size:23);
        if(card.Extra.Any(r=>r.Action.StartsWith("Camera"))){
            var text=Txt("Mouse   ·   Camera",17,Violet,true);
            text.HorizontalAlignment=HorizontalAlignment.Center;
            var mouse=Box(text,"#E4151E2E",9);
            var chord=keys.Get("RightStickMouse");
            Interactive(mouse,new Row("Look","Camera",chord==""?"Mouse":"Hold "+chord+" + Mouse for stick"),"Mouse");
            At(mouse,500,d.CameraY is double yPos ? Y(yPos) : top+(height-top)*.537,176,34);
        }
        surface.Children.Add(new Viewbox{Child=pad,Stretch=Stretch.Uniform,Margin=new(5,0,5,0)});
        Put(page,surface,0,1);
        if(animate&&rendered!=card.Context)surface.BeginAnimation(OpacityProperty,new DoubleAnimation(.8,1,TimeSpan.FromMilliseconds(155)));
    }
}
