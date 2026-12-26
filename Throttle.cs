using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace JH;

internal static class Throttle
{
    // Same closed VK set as half_throttle.rs. Shift and Ctrl are vehicle lean.
    public static bool Valid(int vk)=>vk is 8 or 9 or 13 or 20 or >=32 and <=40 or 45 or 46
        or >=48 and <=57 or >=65 and <=90 or >=96 and <=105 or 164 or 165;
    public static string Name(int vk)=>vk switch {
        0=>"Unassigned",8=>"Backspace",13=>"Enter",20=>"CapsLock",33=>"PageUp",34=>"PageDown",
        164=>"LAlt",165=>"RAlt",18=>"Alt",>=48 and <=57=>((char)vk).ToString(),
        >=96 and <=105=>"Num"+(vk-96), _=>KeyInterop.KeyFromVirtualKey(vk).ToString()
    };
    public static int Code(string name){
        var k=name.Trim().Replace("_","").ToUpperInvariant();
        if(k.Length==1&&char.IsAsciiLetterOrDigit(k[0]))return k[0];
        if(k.StartsWith("0X")&&byte.TryParse(k.AsSpan(2),System.Globalization.NumberStyles.HexNumber,null,out byte code))return code;
        if(k.StartsWith("NUM")&&k.Length is 4 or 7&&char.IsAsciiDigit(k[^1]))return 96+k[^1]-'0';
        if(k.StartsWith('F')&&int.TryParse(k.AsSpan(1),out int f)&&f is >=1 and <=12)return 111+f;
        return k switch {
            "BACKSPACE" or "BKSP" or "BACK"=>8,"TAB"=>9,"ENTER" or "RETURN"=>13,
            "ALT" or "MENU"=>18,"LALT" or "LMENU" or "LEFTALT"=>164,"RALT" or "RMENU" or "RIGHTALT"=>165,
            "CAPSLOCK" or "CAPS"=>20,"ESC" or "ESCAPE"=>27,"SPACE" or "SPACEBAR"=>32,
            "PAGEUP" or "PGUP"=>33,"PAGEDOWN" or "PGDN"=>34,"END"=>35,"HOME"=>36,
            "LEFT" or "ARROWLEFT"=>37,"UP" or "ARROWUP"=>38,"RIGHT" or "ARROWRIGHT"=>39,"DOWN" or "ARROWDOWN"=>40,
            "INSERT" or "INS"=>45,"DELETE" or "DEL"=>46,_=>0
        };
    }
    public static string? Problem(Keys? keys,int vk){
        if(vk==0)return "Record a modifier to enable Half Throttle.";
        if(!Valid(vk))return "Use a free letter, number or navigation key.";
        if(keys==null)return "Waiting for VODKA bindings.";
        if(keys.Conflict(vk) is string action)return Name(vk)+" is assigned to "+action+". Choose another key.";
        if(keys.GasKeys().Length==0)return "No keyboard accelerator found.";
        return null;
    }
    public static uint Command(Prefs? p,Keys? keys,bool reversible=false){
        if(p is not {HalfThrottle:true,HalfPercent:>=10 and <=90}||keys==null||
            !keys.On("Enabled")||!keys.On("KeyboardDriving")||Problem(keys,p.HalfKey)!=null)return 0;
        if(p.FullThrottleModifier&&!reversible)return 0;
        return (p.FullThrottleModifier?0x48420000u:0x48410000u) | (uint)p.HalfPercent<<8 | (uint)p.HalfKey;
    }
    public static bool ResponseValid(ushort r)=>r is 0 or 3 ||
        (r>>8)<=100 && (r&255) is 0x91 or 0x92 or 0x95 or 0x96 or 0xc1 or 0xc2;

    public static string Accelerator(Keys? keys){
        var gas=keys?.GasKeys()??[];
        return gas.Length switch {0=>"Accelerate",1=>gas[0],_=>"("+string.Join(" / ",gas)+")"};
    }
    public static string Combo(Keys? keys,int vk)=>Accelerator(keys)+" + "+Name(vk);
    public static (int Alone,int WithKey) Targets(int reduced,bool fullModifier)=>
        fullModifier?(reduced,100):(100,reduced);
}

internal sealed partial class Viewer
{
    const string ThrottleHelp="Switch between reduced and full throttle in cars. The modifier alone never accelerates. VODKA ramps still apply.";
    string ThrottleStatus(int key,bool fullModifier){
        if(feed.Warning!=null)return "Bindings unavailable";
        if(Throttle.Problem(feed.Bindings,key) is string issue)return issue;
        if(!feed.Connected)return "Disconnected";
        if(!feed.ThrottleRuntime)return "Patched runtime required";
        if(fullModifier&&!feed.ReversibleThrottle)return "Full throttle modifier requires the 0.3.1 core";
        if(!feed.Gate||!feed.Bindings!.On("Enabled")||!feed.Bindings.On("KeyboardDriving"))return "Keyboard driving off";
        if(key!=p.HalfKey||fullModifier!=p.FullThrottleModifier||!p.HalfThrottle)return "Ready to configure";
        ushort state=feed.LivePressure;
        if(state==3)return "Key reserved by VODKA";
        if(state==0)return "Waiting for car";
        string trigger=Current.Label(((state>>4)&15)==9?"LT":"RT");
        return ((state&3)==2?"Active":"Car ready")+"    ·    "+trigger+"  "+(state>>8)+"%";
    }
    static FrameworkElement ThrottlePair(Keys? keys,int vk,int reduced,bool fullModifier){
        var row=Stack(true);
        var (alone,withKey)=Throttle.Targets(reduced,fullModifier);
        void Add(string chord,int target){
            var cap=Box(Txt(chord,16,Ink,true),"#304159",6);
            cap.Padding=new(10,3,10,4);row.Children.Add(cap);
            row.Children.Add(Txt("  "+target+"%",16,target==100?Ink:Teal,true));
        }
        Add(Throttle.Accelerator(keys),alone);
        row.Children.Add(Txt("     /     ",14,Muted));
        Add(Throttle.Combo(keys,vk),withKey);
        return row;
    }
    // Always available: these are preferences, not a claim that a car is active.
    // The runtime alone decides whether live throttle input is safe to alter.
    void ChangeThrottlePreference(Action change){
        change();feed.ClearPressure();Save();Refresh();
    }
    void ToggleHalfThrottle(){
        if(!p.HalfThrottle && (feed.Warning!=null || Throttle.Problem(feed.Bindings,p.HalfKey)!=null || feed.LivePressure==3)){
            ThrottleSettings();return;
        }
        ChangeThrottlePreference(()=>p.HalfThrottle=!p.HalfThrottle);
    }
    FrameworkElement ThrottleBand(Keys keys){
        var row=Stack(true);
        row.Children.Add(Link(p.HalfThrottle?"Half Throttle: ON":"Half Throttle: OFF",
            _=>ToggleHalfThrottle(),p.HalfThrottle,"Enable or disable reduced throttle in ordinary cars."));
        row.Children.Add(Link(p.FullThrottleModifier?"Modifier: 100%":"Modifier: "+p.HalfPercent+"%",
            _=>ChangeThrottlePreference(()=>p.FullThrottleModifier=!p.FullThrottleModifier),
            p.FullThrottleModifier,"Switch between holding the modifier for full or reduced throttle."));
        if(p.HalfKey!=0){
            var pair=ThrottlePair(keys,p.HalfKey,p.HalfPercent,p.FullThrottleModifier);
            pair.Opacity=p.HalfThrottle?1:.55;
            pair.Margin=new(8,0,8,0);
            pair.VerticalAlignment=VerticalAlignment.Center;
            pair.ToolTip=p.HalfThrottle?"Configured targets; active only in eligible cars.":"Configured targets; Half Throttle is off.";
            row.Children.Add(pair);
        }
        row.Children.Add(Link("Configure",_=>ThrottleSettings(),false,"Choose the modifier key and reduced throttle percentage."));
        string status=p.HalfThrottle?ThrottleStatus(p.HalfKey,p.FullThrottleModifier):"Off";
        var info=Txt(status,13,(p.HalfThrottle&&(feed.LivePressure&3)==2)?Teal:Muted,true);
        info.Margin=new(8,0,2,0);info.MaxWidth=180;info.ToolTip=status;
        row.Children.Add(info);
        var badge=Box(row,"#182536",9);badge.Padding=new(5,3,5,3);
        return new Viewbox{Child=badge,MaxHeight=44,StretchDirection=StretchDirection.DownOnly,Margin=new(0,0,0,6)};
    }

    internal void ThrottleSettings(){
        var dialog=new Window{Owner=this,Title="Half Throttle",Background=Paint("#0C121E"),Foreground=Paint(Ink),
            Width=460,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,FontFamily=FontFamily,
            ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=Stack();panel.Margin=new(24,20,24,22);dialog.Content=panel;
        var toggle=new CheckBox{Content="Enable Half Throttle",IsChecked=p.HalfThrottle,
            Foreground=Paint(Teal),FontSize=19,FontWeight=FontWeights.SemiBold,ToolTip=ThrottleHelp,
            VerticalContentAlignment=VerticalAlignment.Center};
        panel.Children.Add(toggle);
        var hint=Txt(ThrottleHelp,14,Muted);hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(0,8,0,16);
        panel.Children.Add(hint);
        int vk=p.HalfKey;
        bool capture=false;
        Action refresh=delegate{};
        var binding=Columns(0,145);var current=Txt("",17,Ink,true);
        var record=Link("Record key",b=>{b.Focus();capture=true;refresh();},true,"Press one free key. Escape cancels recording.");
        Put(binding,current,0);Put(binding,record,1);panel.Children.Add(binding);
        var slider=new Slider{Minimum=10,Maximum=90,TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,
            Value=p.HalfPercent,Margin=new(0,10,15,10),ToolTip="Target keyboard pressure from 10% to 90%"};
        var percent=Txt("",17,Teal,true);var pressure=Columns(0,55);pressure.Margin=new(0,12,0,0);
        Put(pressure,slider,0);Put(pressure,percent,1);panel.Children.Add(pressure);
        var full=new CheckBox{Content="Hold modifier for 100% throttle",IsChecked=p.FullThrottleModifier,
            Foreground=Paint(Ink),FontSize=16,VerticalContentAlignment=VerticalAlignment.Center,Margin=new(0,6,0,12),
            ToolTip="When checked, acceleration starts at the slider value. Hold your modifier for full throttle."};
        panel.Children.Add(full);
        var preview=new Viewbox{StretchDirection=StretchDirection.DownOnly,MaxHeight=34};
        var example=Box(preview,Slate);example.Padding=new(10);panel.Children.Add(example);
        var message=Txt("",14,Muted);message.TextWrapping=TextWrapping.Wrap;message.MinHeight=44;message.Margin=new(0,8,0,12);
        panel.Children.Add(message);
        var controls=Stack(true);controls.HorizontalAlignment=HorizontalAlignment.Right;
        var apply=Link("Save",_=>{
            refresh(); if(capture||toggle.IsChecked==true&&!CanEnable())return;
            p.HalfThrottle=toggle.IsChecked==true;p.HalfKey=vk;p.HalfPercent=(int)slider.Value;
            p.FullThrottleModifier=full.IsChecked==true;
            feed.ClearPressure();Save();dialog.Close();Refresh();
        },true);
        controls.Children.Add(Link("Cancel",_=>dialog.Close()));controls.Children.Add(apply);panel.Children.Add(controls);
        bool CanEnable()=>feed.Warning==null&&Throttle.Problem(feed.Bindings,vk)==null&&
            !(vk==p.HalfKey&&feed.LivePressure==3);
        void Update(){
            current.Text=Throttle.Combo(feed.Bindings,vk);current.ToolTip=current.Text;
            ((TextBlock)record.Child).Text=capture?"Press a key…":vk==0?"Record key":"Change key";
            percent.Text=(int)slider.Value+"%";
            preview.Child=ThrottlePair(feed.Bindings,vk,(int)slider.Value,full.IsChecked==true);
            message.Text=capture?"Press a free key, or Escape to cancel.":ThrottleStatus(vk,full.IsChecked==true);
            message.Foreground=Paint(!capture&&!CanEnable()?"#FFC587":Muted);
            apply.IsEnabled=!capture&&(toggle.IsChecked!=true||CanEnable());apply.Opacity=apply.IsEnabled?1:.4;
        }
        slider.ValueChanged+=(_,_)=>Update();toggle.Click+=(_,_)=>Update();
        full.Checked+=(_,_)=>Update();full.Unchecked+=(_,_)=>Update();
        record.LostKeyboardFocus+=(_,_)=>{capture=false;Update();};
        dialog.Deactivated+=(_,_)=>{capture=false;Update();};
        dialog.PreviewKeyDown+=(_,e)=>{
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if(!capture){if(key==Key.Escape)dialog.Close();return;}
            e.Handled=true;if(e.IsRepeat)return;
            capture=false;
            if(key!=Key.Escape){
                int candidate=KeyInterop.VirtualKeyFromKey(key);
                if(!Throttle.Valid(candidate)){
                    Update();message.Foreground=Paint("#FFC587");
                    message.Text=candidate is 16 or 17 or >=160 and <=163?"Shift and Ctrl are used for vehicle lean.":"Choose a letter, number or navigation key.";
                    return;
                }
                vk=candidate;
            }
            Update();
        };
        refresh=Update;
        var previous=feed.Changed;
        feed.Changed+=Update;
        try{Update();dialog.ShowDialog();}
        finally{feed.Changed=previous;}
    }
}
