using System.Collections.Concurrent;
using System.Globalization;
namespace OctoglowSender;

internal static partial class LightDuoRuntime
{
    private static readonly ConcurrentDictionary<string,DuoTelemetry> Plans=new();
    private static readonly ConcurrentDictionary<string,DuoMonitorPreview> MonitorPreviews=new();
    internal static DuoMonitorPreview? MonitorStatus(string id)=>MonitorPreviews.GetValueOrDefault(id);
    internal static DuoTelemetry? TelemetryStatus(string id)=>Plans.GetValueOrDefault(id);
    internal static void InvalidateTelemetry(string id)=>ReloadRequests[id]=Environment.TickCount64;
    private static readonly ConcurrentDictionary<string,long> ReloadRequests=new();
    private static async Task TelemetrySender(string id,CancellationToken token)
    {

        long nextRead=0,lastInput=Environment.TickCount64,nextApps=0,seenReload=0;
        DuoTelemetry? config=null;double[] audioLevels=new double[2],inputLevels=new double[2],inputSmooths=new double[2];long[] inputTimes=[lastInput,lastInput];int[] previousInputKeys=new int[2];long[] inputSequences=[-1,-1];long lastFrame=Environment.TickCount64;
        var monitorFilter=new DuoMonitorFilter();int monitorIndex=-1;string lastError="";
        int monitorCount=0;double monitorAudio=0;long lastMonitorAudio=Environment.TickCount64;
        var apps=(Foreground:"",Running:new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        Task<DuoTelemetry>? pendingRead=null;
        async Task<DuoTelemetry> ReadPlan(LightDuoSavedDevice saved,DeviceDescriptor device,CancellationToken token)
        {
                        using var readLimit=CancellationTokenSource.CreateLinkedTokenSource(token);readLimit.CancelAfter(config is null?2500:900);token=readLimit.Token;
                        var next=await DuoTelemetry.LoadAsync(device,token);
                        if(saved.Integrations.TelemetryVersion<1)
                        {
                            // Preserve the previous PC Audio setup while moving its settings onto the device.
                            if(saved.Integrations.Audio)
                            {
                                var old=saved.Integrations;next.Enabled.Add("nowplaying");next.Present.Add("nowplaying");next.Targets["nowplaying"]=old.AudioTarget is "a" or "b"?old.AudioTarget:"both";
                                var migration=next.Form().ToDictionary(x=>x.Key,x=>x.Value);
                                migration["audioMode"]=(old.AudioMode is "fixed" or "color"?0:old.AudioMode=="rainbow"?1:2).ToString(InvCulture);
                                migration["audioSensitivity"]=Math.Clamp(old.Sensitivity,10,300).ToString(InvCulture);migration["audioSmoothing"]=Math.Clamp(old.Smoothing,0,100).ToString(InvCulture);
                                migration["audioColor"]=(uint.TryParse(old.AudioColor.TrimStart('#'),NumberStyles.HexNumber,InvCulture,out uint oldColor)&&oldColor<=0xffffff?oldColor:0x00bfffu).ToString(InvCulture);
                                await LightDuoDeviceApi.PostAsync(device,"/telemetry/settings",migration,token);
                                next=await DuoTelemetry.LoadAsync(device,token);
                            }
                            LightDuoSettings.Update(id,d=>d.Integrations.TelemetryVersion=1);
                        }
                        if(!saved.Integrations.MonitorSourceMigrated){int oldMonitor=next.Number("monitor");LightDuoSettings.Update(id,d=>{d.Integrations.MonitorSource=oldMonitor;d.Integrations.MonitorSourceMigrated=true;});saved.Integrations.MonitorSource=oldMonitor;saved.Integrations.MonitorSourceMigrated=true;}
            return next;
        }
        try
        {
            while(!token.IsCancellationRequested)
            {
                var saved=Volatile.Read(ref _devices).FirstOrDefault(d=>d.Id==id);if(saved is null)return;
                var device=Describe(saved);long now=Environment.TickCount64;
                try
                {
                    long reload=ReloadRequests.GetValueOrDefault(id);
                    if(config is null||now>=nextRead||seenReload!=reload)
                    {
                        pendingRead??=ReadPlan(saved,device,token);
                        if(config is null||pendingRead.IsCompleted){try{config=await pendingRead;Plans[id]=config;nextRead=now+3000;seenReload=reload;monitorCount=DuoMonitor.Count();}catch(Exception e)when(config is not null&&e is not LightDuoSignInException&&!token.IsCancellationRequested){nextRead=now+500;AppLog.WriteLightDuo(id,"[SETTINGS RETRY] "+e.Message);}finally{pendingRead=null;}}

                    }
                    var analysis=Analyze();
                    bool needInput=config.On("input")||(config.On("monitor")&&config.Number("monitorMod")==2);
                    if(needInput&&now>=nextApps){apps=DuoPcInput.Applications();nextApps=now+1000;}
                    long elapsed=now-lastFrame;lastFrame=now;double input=0;int active=0,errors=0;int[] masks=new int[2];var frame=new Dictionary<string,string>();
                    void SampleOutput(int output,int source,uint color,int level){masks[output]|=1<<source;string suffix=output==1?"b":"";frame["c"+source+suffix]=color.ToString(InvCulture);frame["l"+source+suffix]=Math.Clamp(level,0,100).ToString(InvCulture);}
                    void Sample(int source,uint color,int level){SampleOutput(0,source,color,level);SampleOutput(1,source,color,level);}
                    var media=DuoPcMedia.Current;
                    for(int output=0;output<2;output++){
                        var audioConfig=config.ForOutput("nowplaying",output);var ac=new LightDuoIntegrationSettings{AudioMode=audioConfig.Number("audioMode")==0?"fixed":audioConfig.Number("audioMode")==1?"rainbow":"spectrum",AudioColor=DuoTelemetryMath.Hex((uint)audioConfig.Number("audioColor",0x00bfff)),Sensitivity=audioConfig.Number("audioSensitivity",100),Smoothing=audioConfig.Number("audioSmoothing",65)};
                        int kind=audioConfig.Number("mediaKind");if(config.On("nowplaying")&&media.Playing&&(kind==0||kind==1&&media.Kind=="music"||kind==2&&media.Kind=="video")){var audio=AudioFrame(analysis.Rms,analysis.Bands,ac,now/1000d,ref audioLevels[output],audioConfig.Tuning);SampleOutput(output,0,Convert.ToUInt32(audio.Color[1..],16),DuoAppearance.Range(audio.Level,audioConfig.Tuning.NowBase,audioConfig.Tuning.NowMax));}else audioLevels[output]=0;
                        var ic=config.ForOutput("input",output);var sample=DuoPcInput.Current;if(ic.Number("inputMode")!=1&&sample.PressSequence!=inputSequences[output]){inputSequences[output]=sample.PressSequence;previousInputKeys[output]=0;sample=sample with{Keyboard=Math.Max(sample.Keyboard,sample.KeyboardPeak),Controller=Math.Max(sample.Controller,sample.ControllerPeak)};}
                        double strength=DuoPcInput.Strength(sample,ic,ref previousInputKeys[output],ref inputLevels[output],ref inputTimes[output],needInput&&DuoPcInput.AppAllowed(saved.Integrations,apps.Foreground,apps.Running));strength=DuoAppearance.Smooth(strength,ic.Tuning.InputSmoothing,elapsed,ref inputSmooths[output]);if(output==0)input=strength;
                        if(config.On("input")&&strength>.001)SampleOutput(output,2,(uint)ic.Number("inputColor",0x00bfff),(int)Math.Round(strength*100));
                    }
                    DuoMonitorPreview preview=new(0,0,0,DuoMonitorMode.Disabled,now);
                    if(config.On("monitor"))
                    {
                        int index=Math.Clamp(saved.Integrations.MonitorSource,0,16);if(index!=monitorIndex){monitorFilter=new();monitorIndex=index;}
                        var screen=DuoMonitor.Sample(index);
                        if(!screen.Ok){errors|=16;preview=new(0,0,0,DuoMonitorMode.Unavailable,now);monitorFilter=new();}
                        else
                        {
                            int modulation=config.Number("monitorMod");
                            int audioGain=DuoMonitorAudio.Level(analysis.Rms,config.Options,now-lastMonitorAudio,ref monitorAudio);lastMonitorAudio=now;
                            preview=monitorFilter.Update(screen.Frame,now,modulation==1?audioGain:modulation==2?(int)Math.Round(input*100):100,config.Options.MonitorAdapt,config.Options.MonitorIntensity,config.Tuning.MonitorSmoothing);
                            Sample(4,preview.Output,preview.Level);
                        }
                    }
                    else{monitorFilter=new();monitorIndex=-1;}
                    MonitorPreviews[id]=preview;
                    frame["monitorDetected"]=preview.Detected.ToString(InvCulture);frame["monitorMode"]=((int)preview.Mode).ToString(InvCulture);
                    active=masks[0]|masks[1];for(int source=0;source<5;source++){if(source is 1 or 3||(active&(1<<source))==0)continue;foreach(var suffix in new[]{"","b"}){frame.TryAdd("c"+source+suffix,"0");frame.TryAdd("l"+source+suffix,"0");}}frame["activeA"]=masks[0].ToString(InvCulture);frame["activeB"]=masks[1].ToString(InvCulture);frame["active"]=active.ToString(InvCulture);frame["errors"]=errors.ToString(InvCulture);frame["mediaTitle"]=config.On("nowplaying")?media.Title:"";frame["monitors"]=monitorCount.ToString(InvCulture);
                    using(var frameLimit=CancellationTokenSource.CreateLinkedTokenSource(token)){frameLimit.CancelAfter(900);await LightDuoDeviceApi.PostAsync(device,"/telemetry/frame",frame,frameLimit.Token); }
                    Status[id]=AppStrings.IsEnglish?"Telemetry connected":"Telemetrie conectată";lastError="";
                    await Task.Delay(config.On("input")||config.On("nowplaying")||config.On("monitor")?20:active!=0?40:150,token);
                }
                catch(Exception error)when(error is not OperationCanceledException||!token.IsCancellationRequested)
                {
                    Status[id]=error.Message;if(lastError!=error.Message)AppLog.WriteLightDuo(id,"[TELEMETRY ERR] "+error.Message);lastError=error.Message;
                    if(error is LightDuoSignInException){Plans.TryRemove(id,out _);config=null;}await Task.Delay(error is LightDuoSignInException?1000:120,token);
                }
            }
        }
        catch(OperationCanceledException){}
        finally{Plans.TryRemove(id,out _);MonitorPreviews.TryRemove(id,out _);}
    }
    private static readonly CultureInfo InvCulture=CultureInfo.InvariantCulture;
}
