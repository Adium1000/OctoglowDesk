using System.Globalization;
using System.Text.Json.Nodes;
namespace OctoglowSender;

internal sealed class DuoTelemetry
{
    internal static readonly string[] Keys=["nowplaying","notifications","input","monitor"];
    internal List<string> Order=[..Keys];
    internal HashSet<string> Present=new(Keys.Take(4));
    internal HashSet<string> Enabled=["notifications"], Errors=[], Active=[], Displayed=[];
    internal Dictionary<string,string> Targets=Keys.ToDictionary(k=>k,_=>"both");
    internal JsonObject Settings=new();
    internal DuoOptions Options=new();
    internal DuoTuning Tuning=new();
    internal bool Bridge, HighlightActive=true;
    internal bool IsHighlighted(string key)=>HighlightActive&&Present.Contains(key)&&Enabled.Contains(key)&&Displayed.Contains(key);
    internal string MediaTitle="";
    internal int SeparateMask;internal DuoTelemetry? Secondary;
    internal DuoTelemetry ForOutput(string source,int output)=>output==1&&(SeparateMask&(source=="nowplaying"?1:source=="input"?2:4))!=0?Secondary??this:this;
    internal static async Task<DuoTelemetry> LoadAsync(DeviceDescriptor device,CancellationToken token){
        try{var n=JsonNode.Parse(await LightDuoDeviceApi.GetAsync(device,"/telemetry/plan",token))!;var c=Read(n["primary"]!.ToJsonString());c.Tuning=DuoTuning.Read(n["tuning"]!.ToJsonString());c.Options=DuoOptions.Read(n["options"]!.ToJsonString());c.Secondary=Read(n["secondary"]!.ToJsonString());c.Secondary.Tuning=DuoTuning.Read(n["secondaryTuning"]!.ToJsonString());c.Secondary.Options=DuoOptions.Read(n["secondaryOptions"]!.ToJsonString());return c;}
        catch(HttpRequestException e)when(e.StatusCode==System.Net.HttpStatusCode.NotFound){var c=Read(await LightDuoDeviceApi.GetAsync(device,"/telemetry/state",token));c.Tuning=DuoTuning.Read(await LightDuoDeviceApi.GetAsync(device,"/telemetry/tuning",token));c.Options=DuoOptions.Read(await LightDuoDeviceApi.GetAsync(device,"/telemetry/options",token));return c;}
    }
    internal static int SourceIndex(string key)=>key=="monitor"?4:Array.IndexOf(Keys,key);
    internal int Number(string key,int fallback=0)=>Settings[key]?.GetValue<int>()??fallback;
    internal string Text(string key,string fallback="")=>Settings[key]?.GetValue<string>()??fallback;
    internal bool On(string key)=>!Options.FocusActive&&Enabled.Contains(key)&&Present.Contains(key);
    internal static DuoTelemetry Read(string json)
    {
        var root=JsonNode.Parse(json);var result=new DuoTelemetry();
        if(root?["schema"]?.GetValue<int>()!=2||root?["items"] is not JsonArray items||items.Count is not(4 or 5))throw new InvalidOperationException(AppStrings.IsEnglish?"Update Light Duo firmware to use live telemetry.":"Actualizează firmware-ul Light Duo pentru telemetrie live.");
        result.Order.Clear();result.Present.Clear();result.Enabled.Clear();
        foreach(var item in items)
        {
            var key=item?["id"]?.GetValue<string>()??"";if(key is "spotify" or "_reserved")continue;
            if(!Keys.Contains(key)||result.Order.Contains(key))throw new InvalidOperationException("Invalid telemetry order.");
            result.Order.Add(key);if(item?["enabled"]?.GetValue<bool>()==true)result.Enabled.Add(key);if(item?["present"]?.GetValue<bool>()==true)result.Present.Add(key);
            if(item?["displayed"]?.GetValue<bool>()==true)result.Displayed.Add(key);
            if(item?["error"]?.GetValue<bool>()==true)result.Errors.Add(key);if(item?["active"]?.GetValue<bool>()==true)result.Active.Add(key);
            var target=item?["target"]?.GetValue<string>()??"both";if(target is not("a" or "b" or "both"))throw new InvalidOperationException("Invalid telemetry target.");result.Targets[key]=target;
        }
        if(result.Order.Count!=4)throw new InvalidOperationException("Invalid telemetry order.");
        result.Settings=root["settings"]?.DeepClone() as JsonObject??new();
        result.SeparateMask=root["separateMask"]?.GetValue<int>()??0;
        result.HighlightActive=root["liveHl"]?.GetValue<bool>()??true;
        result.Bridge=root["bridge"]?.GetValue<bool>()??false;
        result.MediaTitle=root["mediaTitle"]?.GetValue<string>()??"";
        return result;
    }
    internal IEnumerable<KeyValuePair<string,string>> Form()
    {
        if(Order.Count!=4||Order.Distinct().Count()!=4||Order.Any(k=>!Keys.Contains(k)))throw new InvalidOperationException("Invalid telemetry order.");
        var f=new Dictionary<string,string>{{"o4","3"},{"t3","0"}};int enabled=0,present=0;
        for(int i=0;i<4;i++){var key=Keys[i];int slot=SourceIndex(key);if(Enabled.Contains(key))enabled|=1<<slot;if(Present.Contains(key))present|=1<<slot;f["o"+i]=SourceIndex(Order[i]).ToString(CultureInfo.InvariantCulture);f["t"+slot]=(Targets[key]=="a"?1:Targets[key]=="b"?2:0).ToString(CultureInfo.InvariantCulture);}
        f["enabled"]=enabled.ToString(CultureInfo.InvariantCulture);f["present"]=present.ToString(CultureInfo.InvariantCulture);return f;
    }
}

internal static class MediaPlayerClassification
{
    internal static string Classify(string? source,IEnumerable<NowPlayingPlayer> music,IEnumerable<NowPlayingPlayer> video)
    {
        if(string.IsNullOrWhiteSpace(source))return "";
        foreach(var player in video)if(player.Enabled&&!string.IsNullOrWhiteSpace(player.Match)&&source.Contains(player.Match,StringComparison.OrdinalIgnoreCase))return "video";
        foreach(var player in music)if(player.Enabled&&!string.IsNullOrWhiteSpace(player.Match)&&source.Contains(player.Match,StringComparison.OrdinalIgnoreCase))return "music";
        return "";
    }
}
