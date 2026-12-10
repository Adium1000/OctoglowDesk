using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media.Control;

namespace OctoglowSender;

internal sealed record DuoMedia(bool Playing,string Kind,string Title)
{
    internal static readonly DuoMedia Empty=new(false,"","");
}
internal static class DuoPcMedia
{
    internal static volatile DuoMedia Current=DuoMedia.Empty;
    internal static async Task Run(Func<bool> needed,CancellationToken token)
    {
        GlobalSystemMediaTransportControlsSessionManager? manager=null;long goodAt=0,nextMetadata=0;string source="";Task<string>? metadata=null;
        async Task<string> Title(GlobalSystemMediaTransportControlsSession session){try{return(await session.TryGetMediaPropertiesAsync())?.Title??"";}catch{return "";}}
        while(!token.IsCancellationRequested)
        {
            if(!needed()){Current=DuoMedia.Empty;manager=null;source="";metadata=null;await Task.Delay(250,token);continue;}
            try
            {
                manager??=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();var sessions=manager.GetSessions();
                var session=sessions.FirstOrDefault(x=>x.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)??manager.GetCurrentSession();
                if(session is null){Current=DuoMedia.Empty;source="";metadata=null;}
                else
                {
                    bool playing=session.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;var config=ConfigStore.Load();long now=Environment.TickCount64;
                    string id=session.SourceAppUserModelId;if(source!=id){source=id;metadata=null;nextMetadata=0;Current=DuoMedia.Empty;}
                    // Playback state must never wait for album/title metadata or inherit Clock's keep-on-pause preference.
                    Current=new(playing,MediaPlayerClassification.Classify(id,config.MusicPlayers,config.VideoPlayers),Current.Title);
                    if(metadata?.IsCompleted==true){try{Current=Current with{Title=await metadata};}catch{}metadata=null;nextMetadata=now+1200;}
                    if(metadata is null&&now>=nextMetadata)metadata=Title(session);
                }
                goodAt=Environment.TickCount64;
            }
            catch{if(Environment.TickCount64-goodAt>400)Current=DuoMedia.Empty;manager=null;}
            await Task.Delay(100,token);
        }
        Current=DuoMedia.Empty;
    }

}

internal readonly record struct DuoInputSample(int Keyboard,int Controller,double Analog,long At,int KeyboardPeak=0,int ControllerPeak=0,long PressSequence=0);
internal static class DuoPcInput
{
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(nint window,out uint process);
    [DllImport("xinput1_4.dll")]private static extern uint XInputGetState(uint index,out XState state);
    [StructLayout(LayoutKind.Sequential)]private struct XState{public uint Packet;public ushort Buttons;public byte LT,RT;public short LX,LY,RX,RY;}
    [DllImport("gdi32.dll")]private static extern int SetStretchBltMode(nint dc,int mode);
    [DllImport("gdi32.dll")]private static extern bool SetBrushOrgEx(nint dc,int x,int y,nint old);
    private static readonly object Gate=new();
    private static DuoInputSample _sample;
    internal static DuoInputSample Current{get{lock(Gate)return _sample;}}
    internal static bool AppAllowed(LightDuoIntegrationSettings config,string foreground,IReadOnlySet<string> running)
    {
        if(!config.InputOnlyApps)return true;
        var apps=config.InputApps.Select(x=>Path.GetFileNameWithoutExtension(x.Trim())).Where(x=>x.Length>0);
        return config.InputForegroundOnly?apps.Contains(foreground,StringComparer.OrdinalIgnoreCase):apps.Any(running.Contains);
    }
    internal static async Task Run(Func<bool> needed,CancellationToken token)
    {
        int previousKeyboard=0,previousController=0,peakKeys=0,peakButtons=0;long sequence=0,pressedAt=0;
        while(!token.IsCancellationRequested)
        {
            var result=new DuoInputSample(0,0,0,Environment.TickCount64);
            if(needed())
            {
                // Counts/strength only. No text, key codes, window titles or history are retained or sent.
                int keys=0,buttons=0;double analog=0;
                for(int key=8;key<=254;key++)if(key is not(16 or 17 or 18)&&((ushort)GetAsyncKeyState(key)&0x8000)!=0)keys++;
                for(uint i=0;i<4;i++)if(XInputGetState(i,out var x)==0)
                {
                    buttons+=System.Numerics.BitOperations.PopCount((uint)x.Buttons);
                    var stick=Math.Max(Math.Max(Math.Abs((int)x.LX),Math.Abs((int)x.LY)),Math.Max(Math.Abs((int)x.RX),Math.Abs((int)x.RY)))/32768d;
                    analog=Math.Max(analog,Math.Max(Math.Max(x.LT,x.RT)/255d,Math.Max(0,(stick-.24)/.76)));
                }
                long stamp=Environment.TickCount64;if(keys>previousKeyboard||buttons>previousController){++sequence;pressedAt=stamp;peakKeys=keys;peakButtons=buttons;}previousKeyboard=keys;previousController=buttons;result=new(keys,buttons,analog,stamp,stamp-pressedAt<80?peakKeys:0,stamp-pressedAt<80?peakButtons:0,sequence);
            }
            lock(Gate)_sample=result;
            try{await Task.Delay(8,token);}catch(OperationCanceledException){break;}
        }
    }
    internal static (string Foreground,HashSet<string> Running) Applications()
    {
        string foreground="";GetWindowThreadProcessId(GetForegroundWindow(),out var pid);
        var running=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var process in Process.GetProcesses())using(process)try{var name=process.ProcessName;running.Add(name);if(process.Id==pid)foreground=name;}catch{}
        return(foreground,running);
    }
    internal static double Strength(DuoInputSample sample,DuoTelemetry config,ref int previous,ref double intensity,ref long lastAt,bool allowed)
    {
        long now=Environment.TickCount64;double dt=Math.Clamp(now-lastAt,0,1000);lastAt=now;
        if(!allowed||now-sample.At>150){previous=0;intensity=0;return 0;}
        int devices=config.Number("inputDevices",3),keys=((devices&1)!=0?sample.Keyboard:0)+((devices&2)!=0?sample.Controller:0);
        double analog=(devices&2)!=0?sample.Analog:0;
        int minimum=config.Number("inputKeys",1),mode=config.Number("inputMode");
        double wanted=(keys>=minimum?Math.Min(1,keys/(double)minimum):0)+analog;
        bool strike=keys>previous||analog>.1;previous=keys;
        wanted=Math.Clamp(wanted*config.Number("inputSensitivity",100)/100d,0,1);
        double decay=Math.Max(50,config.Number("inputDecay",500));
        if(mode==0)intensity=strike&&wanted>0?Math.Max(intensity,wanted):Math.Max(0,intensity-dt/decay);
        else if(mode==1)intensity=wanted;
        else intensity=wanted>0?Math.Min(1,intensity+dt/120*wanted):Math.Max(0,intensity-dt/decay);
        return intensity;
    }
}

internal static class DuoMonitor
{
    [StructLayout(LayoutKind.Sequential)]private struct Rect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct Info{public uint Size;public Rect Monitor,Work;public uint Flags;}
    [StructLayout(LayoutKind.Sequential)]private struct BitmapHeader{public uint Size;public int Width,Height;public ushort Planes,BitCount;public uint Compression,ImageSize;public int XPels,YPels;public uint Used,Important;}
    private delegate bool MonitorCallback(nint monitor,nint dc,ref Rect rect,nint data);
    [DllImport("user32.dll")]private static extern bool EnumDisplayMonitors(nint dc,nint clip,MonitorCallback callback,nint data);
    [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")]private static extern bool GetMonitorInfo(nint monitor,ref Info info);
    [DllImport("user32.dll")]private static extern nint GetDC(nint window);
    [DllImport("user32.dll")]private static extern int ReleaseDC(nint window,nint dc);
    [DllImport("gdi32.dll")]private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")]private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(nint handle);
    [DllImport("gdi32.dll")]private static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32.dll")]private static extern nint CreateDIBSection(nint dc,ref BitmapHeader info,uint usage,out nint pixels,nint section,uint offset);
    [DllImport("gdi32.dll")]private static extern bool StretchBlt(nint dest,int x,int y,int width,int height,nint src,int sx,int sy,int sw,int sh,uint op);
    [DllImport("gdi32.dll")]private static extern int SetStretchBltMode(nint dc,int mode);
    [DllImport("gdi32.dll")]private static extern bool SetBrushOrgEx(nint dc,int x,int y,nint old);
    private static readonly object Gate=new();
    private static readonly Dictionary<int,(long At,DuoMonitorAnalysis Frame,bool Ok)> Cache=[];
    internal static int Count()
    {
        int count=0;EnumDisplayMonitors(0,0,(nint monitor,nint dc,ref Rect rect,nint data)=>{count++;return true;},0);return Math.Clamp(count,0,16);
    }
    internal static uint Dominant(ReadOnlySpan<byte> pixels)=>DuoMonitorColor.Analyze(pixels).Detected;
    internal static (bool Ok,DuoMonitorAnalysis Frame) Sample(int index)
    {
        lock(Gate)
        {
            long now=Environment.TickCount64;if(Cache.TryGetValue(index,out var cached)&&now-cached.At<33)return(cached.Ok,cached.Frame);
            var displays=new List<Info>();
            EnumDisplayMonitors(0,0,(nint monitor,nint dc,ref Rect rect,nint data)=>{var info=new Info{Size=(uint)Marshal.SizeOf<Info>()};if(GetMonitorInfo(monitor,ref info))displays.Add(info);return true;},0);
            displays=displays.OrderByDescending(x=>(x.Flags&1)!=0).ThenBy(x=>x.Monitor.Left).ThenBy(x=>x.Monitor.Top).ToList();
            // 0 = primary; 1..n = physical monitor, primary first.
            int at=index==0?0:index-1;if(at>=displays.Count){Cache[index]=(now,default,false);return(false,default);}
            var area=displays[at].Monitor;const int width=96,height=54;var source=GetDC(0);var target=CreateCompatibleDC(source);nint bitmap=0,old=0;
            DuoMonitorAnalysis frame=default;bool ok=false;
            try
            {
                var info=new BitmapHeader{Size=40,Width=width,Height=-height,Planes=1,BitCount=32};
                bitmap=CreateDIBSection(source,ref info,0,out var ptr,0,0);if(bitmap==0||ptr==0||target==0)return(false,default);
                old=SelectObject(target,bitmap);SetStretchBltMode(target,4);SetBrushOrgEx(target,0,0,0);ok=StretchBlt(target,0,0,width,height,source,area.Left,area.Top,area.Right-area.Left,area.Bottom-area.Top,0x00CC0020);
                if(ok){var bytes=new byte[width*height*4];Marshal.Copy(ptr,bytes,0,bytes.Length);frame=DuoMonitorColor.Analyze(bytes);}
            }
            finally{if(old!=0)SelectObject(target,old);if(bitmap!=0)DeleteObject(bitmap);if(target!=0)DeleteDC(target);if(source!=0)ReleaseDC(0,source);}
            Cache[index]=(now,frame,ok);return(ok,frame);
        }
    }
}
