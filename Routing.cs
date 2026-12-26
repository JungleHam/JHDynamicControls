using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace JH;

internal sealed class Keys
{
    readonly Dictionary<string,string[]> entries = new(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> single = new(("Headlights QuickThrow SwitchShoulder Dive VehicleAim Horn Handbrake AircraftYawLeft AircraftYawRight AircraftFire AircraftGear RightStickMouse").Split(),StringComparer.OrdinalIgnoreCase);
    public static Keys Parse(string text)
    {
        var b = new Keys();
        foreach (var raw in text.TrimStart('\uFEFF').Split('\n'))
        {
            var line = raw.Split('#')[0].Trim();
            if (line.Length == 0 || line.StartsWith(';')) continue;
            int i = line.IndexOf('=');
            if (i < 1 || line.Length > 4096) throw new FormatException();
            var k = line[..i].Trim().Replace("_","");
            k = k.ToLowerInvariant() switch {
                "yawleft"=>"AircraftYawLeft", "yawright"=>"AircraftYawRight",
                "landinggear"=>"AircraftGear", "aircraftpitchdown"=>"AircraftPitchForward",
                "aircraftpitchup"=>"AircraftPitchBack", _=>k };
            var values = line[(i+1)..].Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            b.entries[k] = values.Take(single.Contains(k)?1:64)
                .Where(x=>!x.Equals("none",StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        if (!Routing.Buttons.Concat(new[]{"MoveUp","MoveDown","Sprint","LookUp"}).Any(b.entries.ContainsKey))
            throw new FormatException();
        return b;
    }
    public string[] List(string k) => entries.GetValueOrDefault(k) ?? [];
    public bool Has(string k) => List(k).Length>0;
    public string Get(string k) => string.Join(" / ",List(k));
    public bool On(string k, bool fallback=true) => !entries.ContainsKey(k)?fallback:Get(k).ToLowerInvariant() is "1" or "true" or "yes" or "on";
    public bool Free(string key)=>!entries.Values.Any(v=>v.Contains(key,StringComparer.OrdinalIgnoreCase));
    static readonly HashSet<string> actions=new(Routing.Buttons.Concat(single).Concat(
        "MoveUp MoveDown MoveLeft MoveRight LookUp LookDown LookLeft LookRight Sprint Walk Focus AircraftRollLeft AircraftRollRight AircraftPitchForward AircraftPitchBack".Split()),StringComparer.OrdinalIgnoreCase);
    public string? Conflict(int vk){
        foreach(var (action,keys) in entries)
            if(actions.Contains(action)&&keys.Any(name=>Throttle.Code(name)==vk||
                (vk is 0xa4 or 0xa5 && Throttle.Code(name)==18)))return action;
        if((Has("LT")&&vk is 'U' or '7' or '8')||(Has("RT")&&vk is 'O' or '9' or '0'))return "trigger pressure";
        if(!entries.ContainsKey("Horn")&&vk=='N')return "default horn";
        return null;
    }
    public string[] GasKeys()=>List("MoveUp").Concat(List("RT"))
        .Select(Throttle.Code).Where(v=>v>6&&v<255&&v is not (14 or 15 or 16 or 17 or 0xa0 or 0xa1 or 0xa2 or 0xa3)
            &&v!=Throttle.Code(Get("Horn"))&&v!=Throttle.Code(Get("Handbrake")))
        .Distinct().Select(Throttle.Name).ToArray();
}

// VODKA's stock info events are sparse. Layout events are observations,
// never proof that an unchanged seat is still occupied.
internal sealed class Signal
{
    public string Last="Reference", Stick="Idle", Trigger="Idle";
    public bool Forced;
    public Dictionary<string,int[]> Layouts = new();
    public string Base => Forced?"On foot":Last;
    public string Overlay => Trigger is "Digital" or "Drill" || Stick=="Minigame" ? "Minigame" :
        Stick=="Radio" ? "Radio" : "None";
    public string Evidence => Forced?"F5 override":Overlay!="None"?"Input route":
        Last=="Reference"?"No seat report":"Last seat report";
    static readonly Regex pad = new(@"active pad sources seat=(None|Driver|BoatDriver) sprint_or_handbrake=(\d{1,2}) jump=(\d{1,2}) crouch_or_horn=(\d{1,2}) reload=(\d{1,2})\s*$");
    public bool Accept(string line)
    {
        if(line.Contains("larp_hle::native_actions: ",StringComparison.Ordinal)) {
            if(line.Contains("keyboard controls: active pad sources")) {
                var m=pad.Match(line);
                if(!m.Success) return false;
                Last=m.Groups[1].Value switch {"Driver"=>"Driving","BoatDriver"=>"Boat",_=>"On foot"};
                Layouts[Last]=Enumerable.Range(2,4).Select(i=>int.Parse(m.Groups[i].Value)).ToArray();
                return true;
            }
            if(line.Contains("trigger minigame context switched triggers=")) {
                Trigger=line.Split("triggers=")[^1].Trim();
                return true;
            }
            if(line.Contains("right-stick minigame context switched active=") && line.Contains(" context=")) {
                Stick=line.Split(" context=")[^1].Split(' ')[0].Trim();
                return true;
            }
        }
        if(line.Contains("larp_hle::modules::gameinput::mnk: mouse and keyboard: force on-foot mode toggled (F5) active=")) {
            Forced=line.TrimEnd().EndsWith("active=true");
            return true;
        }
        return false;
    }
}

internal record Row(string Id,string Action,string Key);
internal record Card(string Context,string Note,Row[] Left,Row[] Right,List<Row> Extra);
internal static class Routing
{
    public static readonly string[] Bases=["Automatic","On foot","Driving","Passenger","Motorcycle","Boat","Airplane","Helicopter","Swimming","Diving","Phone","Map","Menus","Minigame","Interaction"];
    public static readonly string[] Layers=["Follow events","None","Running","Sprinting","Aiming","Shooting","Drive-by","Unarmed","Melee","Stealth","Cover","Weapon wheel","Minigame","Radio","Quick navigation"];
    public static readonly string[] Buttons=["LT","LB","View","LS","DpadUp","DpadDown","DpadLeft","DpadRight","RT","RB","Menu","RS","Y","X","B","A"];
    static bool Mouse(string s)=>s.StartsWith("Mouse",StringComparison.OrdinalIgnoreCase);
    static string Join(params string[] keys)=>string.Join(" / ",keys.Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase));
    public static Card Display(Keys k,Signal state,string basis,string layer,ushort pressure)
    {
        bool car=Throttle.ResponseValid(pressure)&&(pressure&255)>3;
        bool live=car&&basis=="Automatic";
        var card=Build(k,state,live?"Driving":basis,live&&layer=="Follow events"?"None":layer);
        if(!car||!card.Context.StartsWith("Driving",StringComparison.Ordinal))return card;
        if((pressure&4)!=0&&card.Right[0].Action=="Accelerate"){
            var brake=card.Left[0];
            card.Left[0]=card.Right[0] with {Id="LT"};
            card.Right[0]=brake with {Id="RT"};
        }
        return live?card with {Note="Live car input"}:card;
    }
    public static Card Build(Keys k,Signal state,string basis,string layer)
    {
        bool auto=basis=="Automatic";
        var mode=auto?state.Base:basis;
        var sub=layer=="Follow events"?state.Overlay:layer;
        bool pilot=mode is "Airplane" or "Helicopter", land=mode is "Driving" or "Motorcycle",
            boat=mode=="Boat", driving=land||boat, foot=mode=="On foot", swim=mode is "Swimming" or "Diving",
            menu=mode is "Menus" or "Map" or "Phone", native=k.On("NativeActions"),
            wheel=sub is "Weapon wheel" or "Radio", mini=mode=="Minigame"||sub=="Minigame",
            aim=sub is "Aiming" or "Shooting" or "Drive-by", vehicle=(driving||pilot)&&k.On("KeyboardDriving");
        var note=auto?state.Evidence:"Manual";
        var title=mode+(sub is "None"||sub==mode?"":"  +  "+sub);
        var rows=Buttons.ToDictionary(id=>id,id=>new Row(id,"Pad input",k.Get(id)));
        var extra=new List<Row>();
        void Set(string id,string action,string? key=null)=>rows[id]=new(id,action,key??rows[id].Key);
        void Add(string action,string key) { if(key.Length>0)extra.Add(new("",action,key)); }
        string Pair(string a,string b)=>string.Join("  ",new[]{k.Get(a),k.Get(b)}.Select(v=>v.Length>0?v:"–"));
        string Axes(string prefix)=>Pair(prefix+"Up",prefix+"Left")+"  "+Pair(prefix+"Down",prefix+"Right");
        Set("Move","Move  ↑ ← ↓ →",Axes("Move"));
        Set("Look","Right stick  ↑ ← ↓ →",Axes("Look"));
        if(!menu&&!mini&&!wheel)Add(k.On("NativeAim")?"Camera · native":"Camera","Mouse");
        Set("View","Map"); Set("Menu","Pause"); Set("RS","Look behind");
        Set("DpadUp","Phone");Set("DpadDown","Quick nav · hold");Set("DpadLeft","Vehicle menu");Set("DpadRight","Interact");
        Set("Y","Enter / exit");Set("LB","Wheel · hold");Set("RB","Cover");
        Set("A","Run / sprint");Set("B","Reload");Set("X","Jump / climb");Set("LS","Crouch");
        Set("LT","Aim · hold"); Set("RT","Fire");
        if (menu||mini||mode=="Interaction") {
            foreach(var id in Buttons)Set(id,"Prompt");
            Set("A","Confirm");Set("B","Back");Set("Menu","Pause / resume");Set("View","Map");
            foreach(var d in new[]{"Up","Down","Left","Right"}) Set("Dpad"+d,"Navigate");
            Set("Move","Navigate",Axes("Move")); Set("Look","Right stick",Axes("Look"));
            if (mode=="Map" && k.On("MenuMouse")) { Set("Look","Move cursor","Mouse"); Add("Zoom","Wheel ↑ / ↓");Add("Pan","Hold Mouse1 + drag"); }
            if (mode=="Menus" && k.On("MenuMouse"))Add("Select","Mouse1");
        } else if (vehicle && driving) {
            bool quick=sub=="Quick navigation";
            string horn=quick||wheel?"":k.Get("Horn"), brake=land&&!quick&&!wheel?k.Get("Handbrake"):"";
            bool Available(string x)=>!x.Equals(horn,StringComparison.OrdinalIgnoreCase)&&!x.Equals(brake,StringComparison.OrdinalIgnoreCase);
            bool Lean(string v)=>v.ToLowerInvariant() is "shift" or "ctrl" or "lctrl" or "rctrl" or "lshift" or "rshift";
            string Filter(string id,Func<string,bool> predicate)=>string.Join(" / ",k.List(id).Where(x=>Available(x)&&predicate(x)));
            // Literal bindings survive alongside dedicated vehicle actions,
            // except for consumed horn/handbrake keys and lean modifiers.
            foreach(var id in Buttons.Except(new[]{"RT","LT"}))
                Set(id,rows[id].Action,Filter(id,v=>wheel||!Lean(v)));
            Set("Move","Steer  ← →",Pair("MoveLeft","MoveRight"));
            Set("LT","Brake / reverse",Join(k.Get("MoveDown"),Filter("LT",v=>wheel||!Mouse(v)&&(!native||v!=k.Get("VehicleAim")))));
            Set("RT","Accelerate",Join(k.Get("MoveUp"),Filter("RT",v=>wheel||!Mouse(v))));
            Set("LS",horn==""?"Stick click":"Horn",Join(horn,rows["LS"].Key));
            Set("A",brake==""?"A prompt":"Handbrake",Join(brake,rows["A"].Key));
            Set("X",boat?"Boat jump":quick?"Cycle camera":"Change weapon");
            Set("B","B prompt");
            Set("Y","Exit");Set("LB","Left bumper");
            if(!wheel)Set("RB",aim?"Drive-by fire":"Vehicle fire",Join(Filter("RT",Mouse),rows["RB"].Key));
            if(native&&!wheel&&!quick) {Add("Drive-by aim · hold",k.Get("VehicleAim"));if(land)Add("Headlights",k.Get("Headlights"));}
            string Side(string key)=>!Available(key)?"":!Available("L"+key)?"R"+key:!Available("R"+key)?"L"+key:key;
            if(!wheel){
                static string Axis(string key)=>key==""?"–":key;
                Set("Move","Lean / steer  ↑ ← ↓ →",Axis(Side("Shift"))+"  "+Axis(k.Get("MoveLeft"))+"  "+Axis(Side("Ctrl"))+"  "+Axis(k.Get("MoveRight")));
                Add("Lean forward",Side("Shift"));Add("Lean back",Side("Ctrl"));
            }
        } else if(vehicle && pilot) {
            bool extras=k.On("AircraftBumperYaw",false), tkl=extras&&k.On("AircraftTenkeyless",false);
            bool pitch=tkl||k.Has("AircraftPitchForward")&&k.Has("AircraftPitchBack");
            string roll=tkl?Pair("LookLeft","LookRight"):extras&&k.Has("AircraftRollLeft")&&k.Has("AircraftRollRight")?Pair("AircraftRollLeft","AircraftRollRight"):Pair("MoveLeft","MoveRight");
            var pitchKeys=tkl?Pair("LookUp","LookDown"):pitch?Pair("AircraftPitchForward","AircraftPitchBack"):Pair("MoveUp","MoveDown");
            var pitchPair=pitchKeys.Split("  ");var rollPair=roll.Split("  ");
            Set("Move","Pitch / roll  ↑ ← ↓ →",pitchPair[0]+"  "+rollPair[0]+"  "+pitchPair[1]+"  "+rollPair[1]);
            Add("Pitch ↓ / ↑",pitchKeys);
            Set("LT","Throttle −",Join(pitch?k.Get("MoveDown"):"",k.Get("LT")));
            Set("RT","Throttle +",Join(pitch?k.Get("MoveUp"):"",k.Get("RT")));
            Set("LS","Landing gear",k.Get("AircraftGear"));
            Set("A","Confirm"); Set("B","Cancel");Set("X","X prompt");Set("Y","Exit");
            var yaw=new[]{k.Get("AircraftYawLeft"),k.Get("AircraftYawRight")};
            bool Reserved(string key)=>yaw.Contains(key,StringComparer.OrdinalIgnoreCase);
            bool space=k.List("RB").Any(Reserved)&&k.List("X").Contains("Space",StringComparer.OrdinalIgnoreCase)&&!Reserved("Space");
            bool fire=extras&&k.Has("AircraftFire");
            string Bumper()=>Join(k.List("RB").Where(v=>!Reserved(v)).ToArray());
            Set("LB","Left bumper");Set("RB","Aircraft fire",fire?k.Get("AircraftFire"):Join(Bumper(),space?"Space":""));
            Set("X","X prompt",Join(k.List("X").Where(v=>!Reserved(v)&&!(space&&!fire&&v.Equals("Space",StringComparison.OrdinalIgnoreCase))).ToArray()));
            Set("DpadRight","Interact",Join(k.List("DpadRight").Where(v=>!Reserved(v)).ToArray()));
            Add("Yaw left",k.Get("AircraftYawLeft")); Add("Yaw right",k.Get("AircraftYawRight"));
            note+=" · check flight conflicts";
        } else if (swim) {
            Set("Move","Swim");Set("A","Swim faster"); if(native)Add("Dive",k.Get("Dive"));
            foreach(var id in new[]{"LS","B","Y","X","RB"})Set(id,"Prompt");
        } else if (mode=="Passenger") {
            Set("Y","Exit");Set("X","Change weapon");Set("RT",aim?"Drive-by fire":"Fire");
            Set("Move","Left stick");foreach(var id in new[]{"A","LS","RB"})Set(id,"Prompt");
        } else {
            if (mode=="Reference") note+=" · foot guide";
            if (pilot||driving) note+=" · driving keys off";
            if (sub=="Running")Set("A","Run");
            if (sub=="Sprinting")Set("A","Sprint");
            if (sub is "Melee" or "Unarmed") {Set("X","Melee"); Set("RT","Attack");Set("LT","Target");}
            if (sub=="Stealth")Set("LS","Toggle crouch");
            if (sub=="Cover") Set("RB","Leave cover");
            if (aim) {Set("RT","Shoot");Set("LT","Aim · hold");}
            if(native){
                Add("Throw / detonate",k.Get("QuickThrow")); Add("Switch shoulder",k.Get("SwitchShoulder"));
                if(aim && k.Has("SwitchShoulder"))Set("X","Jump / climb",Join(k.List("X").Where(x=>!x.Equals(k.Get("SwitchShoulder"),StringComparison.OrdinalIgnoreCase)).ToArray()));
                if(k.On("WheelWeaponSwitch"))Add("Cycle weapon","Wheel ↑ / ↓");
            }
            Add("Slow walk · hold",k.Get("Walk"));Add("Auto sprint · "+k.Get("SprintMode"),k.Get("Sprint"));
        }
        if (wheel) { Set("Look","Select","Mouse");Set("LB",sub+" · hold"); }
        if (mini) {
            Set("LT","Left trigger"); Set("RT","Right trigger");
            var mod=k.Get("RightStickMouse");
            if(k.Free("U"))Add("Half LT · hold","U   7 / 8");
            if(k.Free("O"))Add("Half RT · hold","O   9 / 0");
            if(mod!="") Add("Manual pressure",mod+" + U / O");
        }
        if(!menu) {
            if(k.Has("RightStickMouse"))Add("Mouse stick · hold",k.Get("RightStickMouse")+" + Mouse");
            Add("Focus · LS + RS",k.Get("Focus"));
        }
        if((sub=="Quick navigation"||foot||mode=="Reference")&&k.Has("DpadDown")&&k.Has("X"))Add("Cycle camera",k.Get("DpadDown")+" + "+k.Get("X"));
        if(!menu&&!mini&&!wheel&&sub!="Quick navigation"&&!(auto&&state.Forced)&&
            ((foot&&k.On("AutoPadLayout",false))||(vehicle&&driving)) &&
            state.Layouts.TryGetValue(land?"Driving":mode,out var map)) {
            string[] src=["A","X","LS","B"];
            var codes=new Dictionary<int,string>{{6,"A"},{7,"X"},{10,"LS"},{5,"B"}};
            if (map.Distinct().Count()==4&&map.All(codes.ContainsKey)&&(!foot||src.All(k.Has))) {
                var copy=src.Select(x=>rows[x]).ToArray();
                for(int i=0;i<src.Length;i++) {
                    var id=codes[map[i]];
                    rows[id]=copy[i] with {Id=id};
                }
                note+=map.SequenceEqual(new[]{6,7,10,5})?(foot?" · Classic":" · direct"):
                    foot&&map.SequenceEqual(new[]{10,6,5,7})?" · Standard":" · remapped";
            } else note+=" · partial report";
        }
        Row[] SideRows(string ids)=>ids.Split().Select(id=>rows[id]).ToArray();
        return new(title,note,SideRows("LT LB View Move LS DpadUp DpadLeft DpadRight DpadDown"),
            SideRows("RT RB Menu Y X B A Look RS"),extra);
    }
}
