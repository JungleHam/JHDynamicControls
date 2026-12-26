global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace JH;

internal sealed class Tail
{
    long offset;
    DateTime created;
    string rest="";
    public bool Update(string path,DateTime since,Signal state)
    {
        using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        var stamp=File.GetCreationTimeUtc(f.SafeFileHandle);
        if(stamp!=created||f.Length<offset) {offset=0;rest="";created=stamp;}
        if(f.Length==offset)return false;
        if(f.Length-offset>512*1024){offset=f.Length-512*1024;rest="";}
        f.Position=offset;
        var bytes=new byte[(int)Math.Clamp(f.Length-offset,0,512*1024)];
        int n=f.ReadAtLeast(bytes,bytes.Length,false);
        offset+=n;
        var lines=(rest+Encoding.UTF8.GetString(bytes,0,n)).Split('\n');
        rest=lines[^1].Length<=4096?lines[^1]:"";
        bool changed=false;
        foreach(var line in lines.AsSpan(0,lines.Length-1)){
            if(line.Length>4096||!line.Contains("larp_hle::"))continue;
            var start=line.StartsWith("[stderr] ")?9:0;
            int end=line.IndexOf(' ',start);
            if(end<=start || !DateTimeOffset.TryParse(line.AsSpan(start,end-start),null,
                System.Globalization.DateTimeStyles.AssumeUniversal,out var time)||time.UtcDateTime<since)continue;
            changed|=state.Accept(line);
        }
        return changed;
    }
}

internal sealed class Vodka : IDisposable
{
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle h,out int pid);
    readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
    readonly DispatcherTimer keyTimer=new(), logTimer=new(), logGuard=new();
    readonly List<FileSystemWatcher> watches=[];
    readonly string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..",".."));
    readonly bool test;
    string log="", file="";
    int host, retries;
    DateTime since;
    Tail tail=new();
    NamedPipeClientStream? link;
    public Signal State=new();
    public Keys? Bindings;
    public bool Connected=>link!=null;
    public bool Gate=true;
    public Prefs? Preferences;
    public bool ThrottleRuntime {get;private set;}
    public bool ReversibleThrottle {get;private set;}
    public ushort Pressure {get;private set;}
    long received;
    public ushort LivePressure=>Connected&&ThrottleRuntime&&Environment.TickCount64-received<450?Pressure:(ushort)0;
    public void ClearPressure(){Pressure=0;received=0;}
    async Task Exchange(NamedPipeClientStream pipe)
    {
        byte[] reply=new byte[2];
        while(link==pipe){
            uint Command()=>Gate&&Warning==null?Throttle.Command(Preferences,Bindings,ReversibleThrottle):0;
            uint command=Command();
            using var timeout=new CancellationTokenSource(500);
            long sent=Environment.TickCount64;
            await pipe.WriteAsync(BitConverter.GetBytes(command),timeout.Token);
            await pipe.ReadExactlyAsync(reply,timeout.Token);
            if(link!=pipe)return;
            ushort next=BitConverter.ToUInt16(reply);
            if(!Throttle.ResponseValid(next))throw new IOException("Unknown Half Throttle response");
            if(Environment.TickCount64-sent>300||command==0||command!=Command())next=0;
            received=sent;
            if(Pressure!=next){Pressure=next;Changed();}
            await Task.Delay(120);
        }
    }
    public string? Warning;
    public string Source=>file;
    public Action Changed=delegate{};
    public Vodka(bool testing=false) {
        test=testing;
        keyTimer.Interval=TimeSpan.FromMilliseconds(180);
        keyTimer.Tick+=(_,_)=>{keyTimer.Stop();ReadKeys();};
        logTimer.Interval=TimeSpan.FromMilliseconds(130);
        logTimer.Tick+=(_,_)=>{logTimer.Stop();ReadLog();};
        // NTFS can defer LastWrite and Size until the launcher closes its
        // append handle. Check the actual file length, never game memory.
        logGuard.Interval=TimeSpan.FromMilliseconds(500);
        logGuard.Tick+=(_,_)=>ReadLog();
    }
    static bool Local(string? path)=>!string.IsNullOrWhiteSpace(path)&&Path.IsPathFullyQualified(path)&&
        path.Length<2048&&path[1]==':'&&new DriveInfo(path[..3]).DriveType==DriveType.Fixed;
    static string Read(string path) {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        if(stream.Length>262144)throw new FormatException();
        using var reader=new StreamReader(stream);
        return reader.ReadToEnd();
    }
    void Paths(bool inherited)
    {
        string profile=File.Exists(Path.Combine(root,"vodka-portable.txt"))||File.Exists(Path.Combine(root,"launcher-config.json"))
            ? root : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"app.skuza.vodka");
        string? input=inherited?Environment.GetEnvironmentVariable("LARP_MNK_BINDINGS"):null;
        var logOverride=inherited?Environment.GetEnvironmentVariable("LARP_LOG_FILE"):null;
        log=Local(logOverride)?logOverride!:Path.Combine(profile,"logs","launcher.log");
        if(string.IsNullOrEmpty(input))try{
            using var cfg=JsonDocument.Parse(Read(Path.Combine(profile,"launcher-config.json")));
            input=cfg.RootElement.GetProperty("paths").GetProperty("bindings").GetString();
        }catch(Exception){}
        file=Local(input)&&string.Equals(Path.GetExtension(input),".ini",StringComparison.OrdinalIgnoreCase)?input!:"";
    }
    void Watch(string path,DispatcherTimer timer)
    {
        if(path=="")return;
        try {
            var watcher=new FileSystemWatcher(Path.GetDirectoryName(path)!,Path.GetFileName(path));
            watcher.NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.FileName;
            void Schedule()=>ui.BeginInvoke(()=>{if(Connected&&!timer.IsEnabled)timer.Start();});
            watcher.Created+=(_,_)=>Schedule(); watcher.Changed+=(_,_)=>Schedule();
            watcher.Deleted+=(_,_)=>Schedule(); watcher.Renamed+=(_,_)=>Schedule();
            watcher.Error+=(_,_)=>Schedule();
            watches.Add(watcher);watcher.EnableRaisingEvents=true;
        } catch(Exception){Warning="Watcher unavailable";}
    }
    void ReadKeys()
    {
        try {
            Bindings=Keys.Parse(Read(file));retries=0;Warning=null;
        } catch(Exception){
            Warning=Bindings==null?"No bindings":"Using last bindings";
            if(Connected&&++retries<=5)keyTimer.Start();
        }
        ClearPressure();Changed();
    }
    void ReadLog()
    {
        try{ if(tail.Update(log,since,State))Changed(); }
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public async Task Connect(int requested=0)
    {
        if(Connected)return;
        var name=test?"vodka-test":"vodka";
        bool own=requested!=0;
        if(!own){
            Paths(false);
            if(Bindings==null){
                // Recreate the last reported seat and permutation when the UI
                // is reopened without a runtime. Never replay old modal flags.
                try {
                    var previous=new Signal();
                    new Tail().Update(log,DateTime.MinValue,previous);
                    State=new Signal{Last=previous.Last,Layouts=previous.Layouts};
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            ReadKeys();
        }
        foreach(var process in Process.GetProcessesByName(name))using(process){
            if(own&&process.Id!=requested)continue;
            var pipe=new NamedPipeClientStream(".","JH.DC.1."+process.Id,PipeDirection.InOut,
                PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,System.Security.Principal.TokenImpersonationLevel.Identification);
            try{
                if(!string.Equals(process.MainModule?.FileName,Path.Combine(root,name+".exe"),StringComparison.OrdinalIgnoreCase)) continue;
                using var timeout=new CancellationTokenSource(1800);
                await pipe.ConnectAsync(1200,timeout.Token);
                if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out int pid)||pid!=process.Id)continue;
                byte[] flag=new byte[1];
                if(await pipe.ReadAsync(flag,timeout.Token)!=1||Connected)continue;
                if((flag[0]&~1) is not (0 or 0x40 or 0x60))continue;
                since=process.StartTime.ToUniversalTime();host=pid;link=pipe;Gate=(flag[0]&1)!=0;
                ThrottleRuntime=(flag[0]&0x40)!=0;
                ReversibleThrottle=(flag[0]&0x20)!=0;
                Paths(own);
                tail=new();State=new();retries=0;
                Watch(file,keyTimer);Watch(log,logTimer);ReadKeys();ReadLog();logGuard.Start();
                if(ThrottleRuntime)await Exchange(pipe);
                else await pipe.ReadAsync(flag);
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or OperationCanceledException or TimeoutException or InvalidOperationException or System.ComponentModel.Win32Exception){}
            finally {
                if(link==pipe){Dispose();Changed();}
                pipe.Dispose();
            }
        }
        if(own&&host==0){Paths(true);ReadKeys();}
    }
    public void Dispose(){
        keyTimer.Stop();logTimer.Stop();logGuard.Stop();
        foreach(var w in watches)w.Dispose();watches.Clear();
        var old=link;link=null;ReversibleThrottle=ThrottleRuntime=false;ClearPressure();old?.Dispose();
    }
}
