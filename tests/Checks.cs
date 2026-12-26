using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;

namespace JH;
internal static class Checks {
    public static int Run(string[] args){
        var folder=Path.GetFullPath(args[1]);Directory.CreateDirectory(folder);
        Prefs.Folder=folder;
        using var report=new StreamWriter(Path.Combine(folder,"tests.txt")){AutoFlush=true};
        void Check(bool ok,string name){if(!ok)throw new Exception(name);report.WriteLine("PASS  "+name);}
        try{
            var raw=File.ReadAllText(args[2]);
            var k=Keys.Parse(raw);var s=new Signal();
            var cfg=new Prefs{Mode="Driving"};
            Check(!cfg.HalfThrottle&&cfg.HalfPercent==50&&cfg.HalfKey==0&&Throttle.Command(cfg,k)==0,"defaults off, no key assigned");
            cfg.HalfThrottle=true;cfg.HalfKey='P';
            Check(Throttle.Combo(k,'P')=="W + P"&&Throttle.Command(cfg,k)==0x48413250,"configured accelerator and valid v1 frame");
            Check(k.Conflict('W')=="MoveUp"&&k.Conflict(164)=="RightStickMouse"&&k.Conflict(165)=="RightStickMouse"&&
                k.Conflict('O')!=null&&!Throttle.Valid(160)&&!Throttle.Valid(17),"accelerator, lean, trigger and sided Alt conflicts");
            var rightOnly=Keys.Parse("MoveUp=W\nRightStickMouse=RAlt\n");
            var alt=new Prefs{HalfThrottle=true,HalfKey=164};
            Check(Throttle.Command(alt,k)==0&&Throttle.Command(alt,rightOnly)==0x484132a4&&
                Throttle.Combo(rightOnly,164)=="W + LAlt"&&rightOnly.Conflict(165)=="RightStickMouse","single-sided Alt reservation");
            Check(!alt.FullThrottleModifier&&Throttle.Targets(50,false)==(100,50),"default modifier reduces");
            alt.FullThrottleModifier=true;
            Check(Throttle.Targets(35,true)==(35,100)&&Throttle.Command(alt,rightOnly,true)==0x484232a4,"full modifier frame and adjustable base");
            Check(Throttle.Command(alt,rightOnly,false)==0&&Throttle.Command(alt,k,true)==0,"unsupported runtime and conflicting Alt fail closed");
            var custom=Keys.Parse("MoveUp=T,Mouse4\nRT=Mouse1,G\nY=0x50\nA=NumPad3\nLookDown=Arrow_Down\nFocus=Caps");
            Check(Throttle.Command(cfg,custom)==0&&custom.Conflict(99)=="A"&&custom.Conflict(40)=="LookDown"&&custom.Conflict(20)=="Focus","live remap aliases block conflict");
            cfg.HalfKey='Z';cfg.HalfPercent=90;cfg.ListView=true;cfg.Save();cfg=Prefs.Load();
            Check(Throttle.Combo(custom,cfg.HalfKey)=="(T / G) + Z"&&Throttle.Command(cfg,custom)==0x48415a5a&&cfg.ListView,"rebind and preference round trip");
            cfg.HalfPercent=91;cfg.Save();
            Check(!Prefs.Load().HalfThrottle&&Throttle.Command(cfg,k)==0&&Throttle.Command(cfg,null)==0,"invalid and missing settings fail closed");
            Check(Throttle.ResponseValid(0x32c2)&&Throttle.ResponseValid(0x6491)&&!Throttle.ResponseValid(0xffff),"bounded runtime status");
            var swapped=Routing.Display(k,s,"Automatic","Follow events",0x3296);
            Check(swapped.Context=="Driving"&&swapped.Left[0].Key=="W"&&swapped.Right[0].Key=="S"&&s.Last=="Reference","live swapped triggers without mutating observed seat");
            Check(Routing.Display(k,s,"On foot","None",0x32c2).Context=="On foot","manual selector remains display-only");
            const string prefix="larp_hle::native_actions: ";
            string Seat(string seat,string data="6 7 10 5"){
                var v=data.Split();
                return prefix+"keyboard controls: active pad sources seat="+seat+" sprint_or_handbrake="+v[0]+" jump="+v[1]+" crouch_or_horn="+v[2]+" reload="+v[3];
            }
            Card Build(string mode="Automatic",string layer="Follow events")=>Routing.Build(k,s,mode,layer);
            Row Find(Card c,string id)=>c.Left.Concat(c.Right).Single(x=>x.Id==id);
            Check(Build().Context=="Reference","neutral initial state");
            Check(!s.Accept("irrelevant")&&!s.Accept(Seat("Passenger")),"unknown signal ignored");
            Check(s.Accept(Seat("None","10 6 5 7"))&&Find(Build(),"LS").Key==k.Get("A"),"four-button remap");
            // Destination order from PAD_SOURCES, independent of the UI's storage order.
            // Each expected item identifies the source before the permutation.
            string[] ids="DpadUp DpadRight DpadDown DpadLeft Y B A X LB LT LS RB RT RS View Menu".Split();
            void VerifyDestinations(Card card,string sources,string label){
                var want=sources.Split();
                var output=ids.Select(x=>Find(card,x).Key).ToArray();
                Check(output.SequenceEqual(want.Select(k.Get)),label+" all 16 digital / trigger slots");
            }
            VerifyDestinations(Build(),"DpadUp DpadRight DpadDown DpadLeft Y LS X B LB LT A RB RT RS View Menu","Standard");
            foreach(string mode in new[]{"Menus","Phone","Map","Minigame"})
                VerifyDestinations(Build(mode,"None"),string.Join(" ",ids),mode);
            foreach(string layer in new[]{"Weapon wheel","Quick navigation"})
                VerifyDestinations(Build("On foot",layer),string.Join(" ",ids),layer);
            var labels=Layout.All().Single(x=>x.Title=="DualSense");
            Check(labels.Label("A")=="×"&&labels.Label("B")=="○"&&labels.Label("X")=="□"&&labels.Label("Y")=="△"&&labels.Label("LS")=="L3","DualSense glyph destinations");
            if(k.Get("A")=="Shift / Enter"&&k.Get("X")=="Space / X"&&k.Get("LS")=="Ctrl"&&k.Get("B")=="R / Backspace"){
                Check(Find(Build(),"A").Key=="Space / X"&&Find(Build(),"X").Key=="R / Backspace"&&
                    Find(Build(),"B").Key=="Ctrl"&&Find(Build(),"LS").Key=="Shift / Enter","observed Standard face buttons and L3");
                Check(Find(Build("On foot","Aiming"),"A").Key=="Space","aim suppresses dedicated shoulder key");
            }
            s.Accept(Seat("None"));
            VerifyDestinations(Build(),string.Join(" ",ids),"Classic");
            s.Accept(Seat("None","10 6 5 7"));
            Check(s.Accept(Seat("Driver"))&&Find(Build(),"LS").Key==k.Get("Horn")&&Find(Build(),"RT").Key.Contains(k.Get("MoveUp")),"driver overrides");
            var drive=Build();var aim=Build("Driving","Drive-by");
            Check(Find(aim,"RT")==Find(drive,"RT")&&Find(aim,"RB").Action=="Drive-by fire","overlap preserves acceleration");
            if(k.Get("Horn")=="LCtrl"&&k.Get("Handbrake")=="Space"&&k.Get("A")=="Shift / Enter"){
                Check(Find(drive,"Move").Key=="Shift  A  RCtrl  D"&&Find(Build("On foot","None"),"Move").Key=="W  A  S  D"&&
                    Find(drive,"Look").Key=="I  J  K  L","left and right stick axis directions");
                Check(Find(drive,"LS").Key=="LCtrl" && Find(drive,"A").Key=="Space / Enter" &&
                    Find(drive,"X").Key=="X" && Find(drive,"LT").Key=="S"&&Find(drive,"RT").Key=="W" &&
                    Find(drive,"RB").Key=="Mouse1 / Q / Mouse5","vehicle literal keys plus dedicated actions");
                Check(Find(Build("Driving","Weapon wheel"),"A").Key==k.Get("A")&&
                    Find(Build("Driving","Quick navigation"),"X").Key==k.Get("X"),"wheel and quick navigation release dedicated actions");
            }
            Check(s.Accept(prefix+"native actions: trigger minigame context switched triggers=Digital")&&Build().Context=="Driving  +  Minigame","trigger entry");
            s.Accept(prefix+"native actions: right-stick minigame context switched active=true context=Minigame control_hash=0x0");
            s.Accept(prefix+"native actions: trigger minigame context switched triggers=Idle");
            Check(s.Overlay=="Minigame","concurrent stick survives trigger exit");
            s.Accept(prefix+"native actions: right-stick minigame context switched active=false context=Idle control_hash=0x0");
            Check(s.Overlay=="None"&&s.Base=="Driving","exit restores last report");
            Check(s.Accept(Seat("BoatDriver"))&&Find(Build(),"X").Action=="Boat jump","boat");
            s.Accept("larp_hle::modules::gameinput::mnk: mouse and keyboard: force on-foot mode toggled (F5) active=true");
            Check(s.Forced&&Build().Context=="On foot"&&Find(Build(),"A").Key==k.Get("A"),"F5 override uses literal pad bindings");
            var edit=Keys.Parse("A = P, Mouse4, WheelDown # ok\nHorn=F9,F10\nRT=none\nYawLeft=K\nNativeActions=0");
            Check(edit.Get("A")=="P / Mouse4 / WheelDown"&&edit.Get("Horn")=="F9"&&!edit.Has("RT")&&edit.Get("AircraftYawLeft")=="K","custom keys, aliases, alternatives, disabled");
            Check(!Routing.Build(edit,s,"Driving","None").Extra.Any(a=>a.Action=="Headlights"),"native gate");
            try{Keys.Parse("not a binding");throw new Exception("Invalid input accepted");}catch(FormatException){Check(true,"invalid read rejected");}
            var path=Path.Combine(folder,"events.log");
            var now=DateTime.UtcNow;
            File.WriteAllText(path,"[stderr] "+now.AddMinutes(-1).ToString("o")+"  INFO "+Seat("Driver")+"\n[stderr] "+now.ToString("o")+"  INFO "+Seat("BoatDriver"));
            var tail=new Tail();var result=new Signal();
            Check(!tail.Update(path,now,result),"older session and incomplete line excluded");
            File.AppendAllText(path,"\n");
            Check(tail.Update(path,now,result)&&result.Last=="Boat","complete appended line");
            File.WriteAllText(path,now.ToString("o")+"  INFO "+Seat("None")+"\n");
            Check(tail.Update(path,now,result)&&result.Last=="On foot","log truncation");
            if(args.Length>3&&!args[3].StartsWith("--")){
                var real=new Signal();int accepted=0;
                using var reader=new StreamReader(new FileStream(args[3],FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete));
                while(reader.ReadLine() is string line)if(real.Accept(line))accepted++;
                report.WriteLine("Replay accepted "+accepted+" historical reports. Last seat = "+real.Last);
            }
            var time=Stopwatch.StartNew();int cases=0;
            foreach(var b in Routing.Bases)foreach(var l in Routing.Layers){
                var c=Build(b,l);
                if(c.Left.Length!=9||c.Right.Length!=9)throw new Exception("missing controls");
                cases++;
            }
            report.WriteLine(cases+" route pairs built in "+time.Elapsed.TotalMilliseconds+" ms");
            if(args.Contains("--headless"))return 0;
            var app=new Application();
            var prefs=new Prefs{Pin=false,Mode="Driving",Layer="Drive-by"};
            using var input=new Vodka(true){Bindings=k,State=new Signal()};
            var w=new Viewer(input,prefs);
            w.ShowInTaskbar=false;
            w.Left=-20000;w.Top=-20000;w.WindowStartupLocation=WindowStartupLocation.Manual;
            w.Show();
            Exception? failure=null;
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,() =>{
                var dialog=w.OwnedWindows.Cast<Window>().Single();
                try{
                    var panel=(StackPanel)dialog.Content;
                    var toggle=(CheckBox)panel.Children[0];
                    var capture=(Border)((Grid)panel.Children[2]).Children[1];
                    var full=(CheckBox)panel.Children[4];
                    var apply=(Border)((StackPanel)panel.Children[7]).Children[1];
                    void KeyPress(UIElement target,Key key,RoutedEvent kind){
                        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(dialog),0,key){RoutedEvent=kind});
                    }
                    void Capture(Key key){
                        KeyPress(capture,Key.Enter,Keyboard.KeyDownEvent);
                        KeyPress(dialog,key,Keyboard.PreviewKeyDownEvent);
                    }
                    toggle.IsChecked=true; Capture(Key.W);
                    Check(!apply.IsEnabled&&((TextBlock)panel.Children[6]).Text.Contains("MoveUp"),"recording accelerator refused");
                    Capture(Key.Z);Capture(Key.Escape);Capture(Key.P);
                    Check(apply.IsEnabled,"modifier can be changed");
                    ((Slider)((Grid)panel.Children[3]).Children[0]).Value=45;
                    full.IsChecked=true;
                    var preview=(StackPanel)((Viewbox)((Border)panel.Children[5]).Child).Child;
                    Check(((TextBlock)preview.Children[1]).Text.Trim()=="45%"&&
                          ((TextBlock)preview.Children[4]).Text.Trim()=="100%","toggle updates both targets before Save");
                    KeyPress(apply,Key.Enter,Keyboard.KeyDownEvent);
                }catch(Exception ex){failure=ex;}
                finally{if(dialog.IsVisible)dialog.Close();}
            });
            w.ThrottleSettings();
            if(failure!=null)throw failure;
            Check(Prefs.Load() is {HalfThrottle:true,HalfKey:80,HalfPercent:45,FullThrottleModifier:true},"focused capture, slider and direction saved");
            // The main toolbar must remain usable even without a live seat report.
            IEnumerable<DependencyObject> Descendants(DependencyObject root){
                yield return root;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                    foreach(var item in Descendants(VisualTreeHelper.GetChild(root,i)))yield return item;
            }
            Border MainLink(string text)=>Descendants(w).OfType<Border>()
                .Single(b=>b.Child is TextBlock t&&t.Text==text);
            void Activate(string text){
                var link=MainLink(text);
                link.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(w),0,Key.Enter){RoutedEvent=Keyboard.KeyDownEvent});
                w.UpdateLayout();
            }
            prefs.Mode="On foot";prefs.Layer="None";prefs.Compact=false;prefs.ListView=false;
            w.Redraw();w.UpdateLayout();
            Check(MainLink("Half Throttle: ON")!=null&&MainLink("Modifier: 100%")!=null&&MainLink("Configure")!=null,
                  "main screen controls visible on foot, without a live connection");
            Activate("Modifier: 100%");
            Check(!prefs.FullThrottleModifier&&Throttle.Targets(prefs.HalfPercent,false)==(100,45)&&
                !Prefs.Load().FullThrottleModifier&&MainLink("Modifier: 45%")!=null,"main screen reverses and persists modifier direction");
            Activate("Half Throttle: ON");
            Check(!prefs.HalfThrottle&&Throttle.Command(prefs,k,true)==0&&MainLink("Half Throttle: OFF")!=null,
                  "main screen disables and revokes command");
            Activate("Half Throttle: OFF");
            Check(prefs.HalfThrottle&&Prefs.Load().HalfThrottle&&MainLink("Half Throttle: ON")!=null,"main screen enables a configured valid modifier");
            prefs.ListView=true;prefs.Compact=true;w.Width=660;w.Height=405;w.Redraw();w.UpdateLayout();
            Check(MainLink("Half Throttle: ON").ActualHeight>0&&MainLink("Configure").ActualWidth>0,
                  "main controls visible at minimum size in compact list");
            prefs.HalfThrottle=false;prefs.HalfKey=0;
            w.Redraw();w.UpdateLayout();
            bool configured=false;
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,()=>{
                var dialog=w.OwnedWindows.Cast<Window>().Single();
                configured=dialog.Title=="Half Throttle";
                dialog.Close();
            });
            Activate("Half Throttle: OFF");
            Check(configured&&!prefs.HalfThrottle,"unassigned modifier opens settings rather than turning on");
            prefs.HalfKey='P';prefs.Compact=false;prefs.ListView=false;
            prefs.HalfThrottle=false;prefs.HalfPercent=50;prefs.FullThrottleModifier=false;
            void Draw(string filename,int width,int height){
                w.Width=width;w.Height=height;w.Redraw();w.UpdateLayout();
                var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                target.Render((Visual)w.Content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(target));
                using var output=File.Create(Path.Combine(folder,filename+".png"));png.Save(output);
            }
            foreach(var pad in Layout.All()){
                prefs.Pad=pad.Title;Draw(pad.Title,1180,750);
                prefs.Mode="On foot";prefs.Layer="None";
            }
            prefs.HalfThrottle=true;prefs.HalfKey='P';prefs.Mode="Driving";
            Check(input.LivePressure==0,"manual Driving has no live authority");
            foreach(var pad in Layout.All()){
                prefs.Pad=pad.Title;Draw("half-"+pad.Title,1000,640);
            }
            prefs.ListView=true;Draw("half-list",1000,640);
            prefs.FullThrottleModifier=true;prefs.HalfKey=164;
            input.Bindings=Keys.Parse(raw.Replace("RightStickMouse = Alt","RightStickMouse = RAlt"));
            Draw("reverse-list",1000,640);
            prefs.ListView=false;Draw("reverse",960,720);
            prefs.FullThrottleModifier=false;input.Bindings=k;
            prefs.ListView=false;prefs.HalfThrottle=false;prefs.Mode="On foot";
            prefs.Pad="DualSense";
            input.State.Accept(Seat("None","10 6 5 7"));
            Draw("DualSense-foot",1180,750);
            prefs.ListView=true;
            Draw("list",1180,750);
            prefs.ListView=false;
            prefs.Compact=true;prefs.Clear=true;prefs.Scale=1.2;
            Draw("compact",740,425);
            prefs.Compact=false;prefs.Clear=false;prefs.Scale=1.4;
            Draw("large",850,610);
            w.Width=820;w.Height=550;w.UpdateLayout();
            w.ToggleWindowSize();w.UpdateLayout();
            Check(w.WindowState==WindowState.Maximized,"explicit maximize command");
            w.ToggleWindowSize();w.UpdateLayout();
            Check(w.WindowState==WindowState.Normal&&w.Width>=660&&w.Height>=405&&w.Width<=1200&&w.Height<=800,
                  "explicit restore recovers regular floating size");
            w.Close();
            Check(Prefs.Load().Scale==1.4,"settings roundtrip");
            Check(Layout.All().Length>=4,"controller layouts and offscreen renders");
            return 0;
        }catch(Exception ex){report.WriteLine(ex);return 1;}
    }
}
