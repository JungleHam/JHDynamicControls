using System.Windows;
using System.Windows.Interop;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;

namespace JH;

internal sealed class Prefs
{
    public string Pad {get;set;}="Xbox Series";
    public string Mode {get;set;}="Automatic";
    public string Layer {get;set;}="Follow events";
    public bool Pin {get;set;}=true;
    public bool Clear {get;set;}
    public bool Compact {get;set;}
    public bool ListView {get;set;}
    public bool Pass {get;set;}
    public bool HalfThrottle {get;set;}
    public bool FullThrottleModifier {get;set;}
    public int HalfKey {get;set;}
    public int HalfPercent {get;set;}=50;
    public int X {get;set;}=int.MinValue;
    public int Y {get;set;}
    public double Width {get;set;}=1180;
    public double Height {get;set;}=750;
    public double Scale {get;set;}=1;
    public double Opacity {get;set;}=1;
    internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JHDynamicControls");
    static string FileName=>Path.Combine(Folder,"settings.json");
    public static Prefs Load(){
        try{
            var p=JsonSerializer.Deserialize<Prefs>(File.ReadAllText(FileName))??new();
            if(!Throttle.Valid(p.HalfKey)){p.HalfThrottle=false;p.HalfKey=0;}
            if(p.HalfPercent is <10 or >90){p.HalfThrottle=false;p.HalfPercent=50;}
            return p;
        }
        catch(Exception){return new();}
    }
    public void Save(){
        try{Directory.CreateDirectory(Folder);File.WriteAllText(FileName+".new",JsonSerializer.Serialize(this));File.Move(FileName+".new",FileName,true);}
        catch(Exception){}
    }
}

internal static class Desktop
{
    [StructLayout(LayoutKind.Sequential)] internal struct Box{public int Left,Top,Right,Bottom;}
    [DllImport("user32")]internal static extern bool GetWindowRect(IntPtr h,out Box r);
    [DllImport("user32")]static extern IntPtr MonitorFromRect(ref Box rect,uint flags);
    [DllImport("user32")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo {public int Size;public Box Screen,Work;public uint Flags;}
    [DllImport("user32",CharSet=CharSet.Auto)]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
    public static bool WorkArea(IntPtr hwnd,out Box work){
        var monitor=MonitorFromWindow(hwnd,2);
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        bool ok=monitor!=IntPtr.Zero&&GetMonitorInfo(monitor,ref info);work=info.Work;return ok;
    }
    [DllImport("user32")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32")]static extern int GetWindowLongW(IntPtr h,int index);
    [DllImport("user32")]static extern int SetWindowLongW(IntPtr h,int index,int style);
    [DllImport("user32")]internal static extern bool RegisterHotKey(IntPtr h,int id,int mods,int vk);
    [DllImport("user32")]internal static extern bool UnregisterHotKey(IntPtr h,int id);
    public static bool Restore(IntPtr h,Prefs p){
        if(p.X==int.MinValue)return false;
        var r=new Box{Left=p.X+10,Top=p.Y+10,Right=p.X+140,Bottom=p.Y+38};
        return MonitorFromRect(ref r,0)!=IntPtr.Zero&&SetWindowPos(h,IntPtr.Zero,p.X,p.Y,0,0,0x15);
    }
    public static void Clicks(IntPtr h,bool pass){
        const int bits=0x20|0x08000000;
        int style=GetWindowLongW(h,-20);
        SetWindowLongW(h,-20,pass?style|bits:style&~bits);
    }
}

internal static class Program
{
    [STAThread] static int Main(string[] args)
    {
#if CHECKS
        if(args.Contains("--test"))return Checks.Run(args);
#endif
        bool test=File.Exists(Path.Combine(AppContext.BaseDirectory,"..","..","jh-test.flag"));
        if(test)Prefs.Folder=Path.Combine(AppContext.BaseDirectory,"..","..","test-profile");
        string id="Local\\JH.Controls."+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            AppContext.BaseDirectory.ToUpperInvariant()+Environment.UserName)))[..20];
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,id,out bool first);
        if(!first){signal.Set();return 0;}
        var app=new Application();
        using var adapter=new Vodka(test);
        int pid=args.Length==2 && args[0]=="--host"&&int.TryParse(args[1],out int n)?n:0;
        var window=new Viewer(adapter,Prefs.Load());
        var handle=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>app.Dispatcher.BeginInvoke(()=>{
            if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
            _=adapter.Connect();
        }),null,-1,false);
        window.Loaded+=(_,_)=>{_=adapter.Connect(pid);};
        var result=app.Run(window);
        handle.Unregister(null);
        return result;
    }
}
