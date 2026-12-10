using System.Text.Json.Nodes;
namespace OctoglowSender;

internal sealed class DuoNotificationProfile
{
    internal static readonly string[] Keys=["system","social","messages","media","other"];
    internal string Id="other",Color="#FFB4AB";internal bool Enabled=true;
    internal int FadeIn=300,Hold=700,FadeOut=600;
}
internal sealed class DuoOptions
{
    internal bool MonitorAdapt=true,MonitorIntensity=true;
    internal bool FocusSupported,FocusActive,FocusEnabled,FocusScheduled,FocusOverride,FocusClockKnown;
    internal int FocusFrom=1320,FocusTo=420;
    internal int MonitorAudioSensitivity=100,MonitorAudioBase,MonitorAudioMax=100,MonitorAudioSmoothing=65;
    internal List<DuoNotificationProfile> Profiles=DuoNotificationProfile.Keys.Select(k=>new DuoNotificationProfile{Id=k}).ToList();
    internal static DuoOptions Read(string json)
    {
        var n=JsonNode.Parse(json)!;var r=new DuoOptions{FocusSupported=n["focusSupported"]?.GetValue<bool>()??false,FocusActive=n["focusActive"]?.GetValue<bool>()??false,FocusEnabled=n["focusEnabled"]?.GetValue<bool>()??false,FocusScheduled=n["focusScheduled"]?.GetValue<bool>()??false,FocusOverride=n["focusOverride"]?.GetValue<bool>()??false,FocusClockKnown=n["focusClockKnown"]?.GetValue<bool>()??false,FocusFrom=n["focusFrom"]?.GetValue<int>()??1320,FocusTo=n["focusTo"]?.GetValue<int>()??420,MonitorAdapt=n["monitorAdapt"]?.GetValue<bool>()??true,MonitorIntensity=n["monitorIntensity"]?.GetValue<bool>()??true,MonitorAudioSensitivity=n["monitorAudioSensitivity"]?.GetValue<int>()??100,MonitorAudioBase=n["monitorAudioBase"]?.GetValue<int>()??0,MonitorAudioMax=n["monitorAudioMax"]?.GetValue<int>()??100,MonitorAudioSmoothing=n["monitorAudioSmoothing"]?.GetValue<int>()??65};
        if(n["profiles"] is JsonArray profiles)foreach(var p in profiles){var row=r.Profiles.FirstOrDefault(x=>x.Id==p?["id"]?.GetValue<string>());if(row is null)continue;row.Color=p?["color"]?.GetValue<string>()??row.Color;row.Enabled=p?["enabled"]?.GetValue<bool>()??true;row.FadeIn=p?["fadeIn"]?.GetValue<int>()??300;row.Hold=p?["hold"]?.GetValue<int>()??700;row.FadeOut=p?["fadeOut"]?.GetValue<int>()??600;}return r;
    }
}
internal static class DuoMonitorAudio
{
    internal static int Level(float rms,DuoOptions settings,long elapsed,ref double smooth)
    {
        double target=Math.Clamp((rms<.0008?0:Math.Sqrt(Math.Max(0,rms))*2.4)*Math.Clamp(settings.MonitorAudioSensitivity,10,300)/100d,0,1);
        double tau=20+Math.Clamp(settings.MonitorAudioSmoothing,0,100)*5;
        smooth+=(target-smooth)*(1-Math.Exp(-Math.Clamp(elapsed,1,1000)/tau));if(smooth<.0001)smooth=0;
        int min=Math.Clamp(settings.MonitorAudioBase,0,100),max=Math.Clamp(settings.MonitorAudioMax,min,100);
        return (int)Math.Round(min+(max-min)*Math.Clamp(smooth,0,1));
    }
}
internal static class DuoNotificationCategory
{
    internal static string For(string appId,string name,IReadOnlyDictionary<string,string>? overrides=null)
    {
        if(overrides is not null&&overrides.TryGetValue(appId,out var category)&&DuoNotificationProfile.Keys.Contains(category))return category;
        string app=(appId+" "+name).ToLowerInvariant();
        if(new[]{"discord","whatsapp","telegram","messenger","signal","slack","teams","instagram","facebook"}.Any(app.Contains))return "social";
        if(new[]{"outlook","mail","thunderbird","gmail","messages"}.Any(app.Contains))return "messages";
        if(new[]{"spotify","music","vlc","media","youtube"}.Any(app.Contains))return "media";
        if(new[]{"windows","microsoft.security","securityhealth","system","defender"}.Any(app.Contains))return "system";
        return "other";
    }
}

internal sealed class DuoTuning
{
    internal int MonitorSmoothing=24,NowBase,NowMax=100,InputAppearance,InputSmoothing;
    internal uint Bass=0xff0000,Mid=0x00ff00,High=0x0000ff;
    internal static DuoTuning Read(string json){var n=JsonNode.Parse(json)!;int N(string k,int fallback)=>n[k]?.GetValue<int>()??fallback;return new(){MonitorSmoothing=N("monitorSmoothing",24),NowBase=N("nowBase",0),NowMax=N("nowMax",100),InputAppearance=N("inputAppearance",0),InputSmoothing=N("inputSmoothing",0),Bass=(uint)N("bass",0xff0000),Mid=(uint)N("mid",0x00ff00),High=(uint)N("high",0x0000ff)};}
    internal int Number(string key)=>key switch{"monitorSmoothing"=>MonitorSmoothing,"nowBase"=>NowBase,"nowMax"=>NowMax,"inputAppearance"=>InputAppearance,"inputSmoothing"=>InputSmoothing,"bass"=>(int)Bass,"mid"=>(int)Mid,"high"=>(int)High,_=>0};
}
internal static class DuoAppearance
{
    internal static int Range(int level,int min,int max)=>(int)Math.Round(Math.Clamp(min,0,100)+(Math.Clamp(max,Math.Clamp(min,0,100),100)-Math.Clamp(min,0,100))*Math.Clamp(level,0,100)/100d);
    internal static double Smooth(double target,int setting,long elapsed,ref double value){target=Math.Clamp(target,0,1);value=setting<=0?target:value+(target-value)*(1-Math.Exp(-Math.Clamp(elapsed,1,1000)/(10+Math.Clamp(setting,0,100)*4d)));if(value<.0005)value=0;return value;}
    internal static uint Spectrum(double low,double mid,double high,DuoTuning palette)
    {
        double divisor=Math.Max(1,Math.Max(low,Math.Max(mid,high)));double r=0,g=0,b=0;
        foreach(var pair in new[]{(low,palette.Bass),(mid,palette.Mid),(high,palette.High)}){double strength=pair.Item1/divisor;r+=((pair.Item2>>16)&255)*strength;g+=((pair.Item2>>8)&255)*strength;b+=(pair.Item2&255)*strength;}
        double scale=255/Math.Max(255,Math.Max(r,Math.Max(g,b)));return (uint)Math.Round(r*scale)<<16|(uint)Math.Round(g*scale)<<8|(uint)Math.Round(b*scale);
    }
}
