using System.Text;
using OctoglowSender.Devices.Macro.Models;
using Windows.Media.Control;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
namespace OctoglowSender.Devices.Macro.Services;
internal sealed partial class MacroSerialService
{
    internal void SetStudioState(MacroConfiguration config)=>_cloudState=config;
    internal Task<IReadOnlyList<string>> StudioCommandAsync(string command)=>CommandAsync(command,_stop.Token);
    internal async Task<byte[]?> TryReadOledPixelsAsync(int? theme = null, int sampleKind = 0)
    {
        // A preview tick is disposable. Leave queued configuration commands
        // alone and let the next tick read the newest frame if USB is busy.
        if (_restoring || !_commandGate.Wait(0)) return null;
        try
        {
            if (_restoring || !IsConnected) return null;
            string command = theme.HasValue ? $"OPREVIEW {theme} {sampleKind}" : "OVIEW";
            var lines = await CommandCoreAsync(command, _stop.Token).ConfigureAwait(false);
            return OledPreviewFrame.Decode(lines);
        }
        finally { _commandGate.Release(); }
    }

    internal async Task SaveStudioFramesAsync(byte[][] frames,int count,int delay){
        if(frames.Length!=4||frames.Any(f=>f.Length!=512)||count<1||count>4||delay<50||delay>1000||delay%50!=0)throw new ArgumentException("Invalid animation.");
        await _commandGate.WaitAsync(_stop.Token);
        try{
            await CommandCoreAsync("BEGINCFG",_stop.Token);
            try{
                for(var f=0;f<4;f++)for(var c=0;c<8;c++)await CommandCoreAsync($"OFRAME {f} {c} {Convert.ToHexString(frames[f],c*64,64)}",_stop.Token);
                await CommandCoreAsync($"OANIM {count} {delay}",_stop.Token);
                var verified=MacroConfigurationParser.Parse(await CommandCoreAsync("DUMP",_stop.Token)).Studio;
                if(verified.FrameCount!=count || verified.Delay!=delay || Enumerable.Range(0,4).Any(i=>!verified.Frames[i].SequenceEqual(frames[i])))throw new InvalidDataException("OLED upload verification failed.");
                await CommandCoreAsync("COMMITCFG",_stop.Token);
            }catch{try{await CommandCoreAsync("ABORTCFG",_stop.Token);}catch{}throw;}
        }finally{_commandGate.Release();}
    }
    private static int ClassifyCloudMedia(string id){
        var source=string.Concat((id??"").ToLowerInvariant().Where(char.IsLetterOrDigit));
        bool Match(NowPlayingPlayer p){var match=string.Concat((p.Match??"").ToLowerInvariant().Where(char.IsLetterOrDigit));return p.Enabled&&match.Length>0&&source.Contains(match);}
        if(ConfigStore.MusicPlayers.Any(Match))return 0;
        if(ConfigStore.VideoPlayers.Any(Match))return 1;
        return 0;
    }
    private async Task CloudIntegrationLoopAsync(CancellationToken token){
        GlobalSystemMediaTransportControlsSessionManager? media=null;
        SenderBackend.VoicemeeterCapture? voice=null,output=null;int voiceBus=-1;
        var audibleUntil=DateTime.MinValue;var nextPoll=DateTime.MinValue;var nextEndpoint=DateTime.MinValue;
        AudioCapture.MasterVolume? endpoint=null;
        int theme=0;bool mediaPlaying=false;byte[]? voiceLevels=null;
        static string Hex(string text){var plain=new string(text.Normalize(NormalizationForm.FormD).Where(c=>System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.NonSpacingMark).Select(c=>c is >= ' ' and <= '~'?c:'?').Take(47).ToArray());return Convert.ToHexString(Encoding.ASCII.GetBytes(plain.Length==0?" ":plain));}
        try{while(!token.IsCancellationRequested){
            try{
                var config=_cloudState;var st=config?.Studio;
                if(_restoring||st?.Supported!=true){await Task.Delay(250,token);continue;}
                var now=DateTime.UtcNow;
                if(now>=nextPoll){
                    nextPoll=now.AddMilliseconds(500);
                    var main=config!.EffectiveOledTheme;
                    var allowed=config.SupportsTileManager?st.Mask&config.PriorityTileMask&st.TilePresence:0;
                    bool Want(int candidate)=>main==candidate||(allowed&(1<<(candidate-18)))!=0;
                    int selected=0;string title="",subtitle="";int kind=0;mediaPlaying=false;
                    foreach(var priorityBit in st.TileOrder){
                    if(selected!=0)break;
                    // Query only candidates up to the winning priority.
                    if(priorityBit==2&&Want(19)&&(st.Mask&2)!=0){
                        var listener=UserNotificationListener.Current;
                        if(listener.GetAccessStatus()==UserNotificationListenerAccessStatus.Allowed){
                            var items=await listener.GetNotificationsAsync(NotificationKinds.Toast);
                            var latest=items.Where(n=>DateTimeOffset.Now-n.CreationTime<TimeSpan.FromSeconds(8)).OrderByDescending(n=>n.CreationTime).FirstOrDefault();
                            if(latest is not null){selected=19;title=latest.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().FirstOrDefault()?.Text??"";subtitle=latest.AppInfo.DisplayInfo.DisplayName;}
                        }
                    }
                    if(priorityBit==1&&Want(18)&&(st.Mask&1)!=0){
                        media??=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                        var sessions=media.GetSessions();
                        var session=sessions.FirstOrDefault(x=>x.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
                        mediaPlaying=session is not null;
                        if(session is null&&st.Options[18][1]!=0){var current=media.GetCurrentSession();if(current?.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)session=current;}
                        if(session is not null){var info=await session.TryGetMediaPropertiesAsync();if(!string.IsNullOrWhiteSpace(info.Title)){selected=18;title=info.Title;subtitle=info.Artist;kind=ClassifyCloudMedia(session.SourceAppUserModelId);}}
                    }
                    if(priorityBit==4&&Want(20)&&(st.Mask&4)!=0&&SenderBackend.IsVoicemeeterRunning()){
                        if(voiceBus!=st.Bus||voice?.IsCapturing!=true){voice?.Dispose();voice=SenderBackend.VoicemeeterCapture.TryStart($"B{st.Bus+1}");voiceBus=st.Bus;}
                        if(voice is not null){voiceLevels=voice.BuildCloudLevels(st.VoiceSensitivity);if(voiceLevels.Take(32).Any(v=>v>5))audibleUntil=now.AddSeconds(2);if(main==20||now<audibleUntil)selected=20;}
                    }
                    }
                    if(selected!=20){voice?.Dispose();voice=null;voiceBus=-1;}
                    theme=selected==0?main:selected;
                    if(selected is 18 or 19)await CommandAsync($"ODATA {selected} {kind} {Hex(title)} {Hex(subtitle)}",token);
                    else if(config.SupportsTileManager&&theme<18)voiceLevels=null;
                    if(selected==20&&config.SupportsCloudPlus&&voiceLevels is not null)await CommandAsync($"OVLEVEL {Convert.ToHexString(voiceLevels)}",token);
                    if(config.SupportsTileManager)await CommandAsync($"OPRIORITY {selected}",token);
                }
                if(theme==20&&voice is not null&&(st.Mask&4)!=0){
                    if(config!.SupportsCloudPlus)await CommandAsync($"OVLEVEL {Convert.ToHexString(voice.BuildCloudLevels(st.VoiceSensitivity))}",token);
                    else{var pixels=voice.BuildFrame(st.Mode,60,false,TimeSpan.FromSeconds(2),out _);await CommandAsync($"OVOICE {Convert.ToHexString(pixels)}",token);}
                }
                bool mini=theme==18&&st.Options[18][2]==1&&config!.SupportsTileManager;
                if(mini&&mediaPlaying){
                    if(now>=nextEndpoint){var current=AudioCapture.ReadMasterVolume(endpoint);if(current?.Endpoint!=endpoint?.Endpoint){output?.Dispose();output=null;}endpoint=current;nextEndpoint=now.AddSeconds(1);}
                    if(output?.IsCapturing!=true){output?.Dispose();output=SenderBackend.VoicemeeterCapture.TryStartDefaultOutput();}
                    var levels=output?.BuildCloudLevels(st.MediaSensitivity);var bars=new byte[8];
                    if(levels is not null && endpoint?.Muted!=true)for(int i=0;i<8;i++)bars[i]=new[]{levels[i*2],levels[i*2+1],levels[16+i*2],levels[17+i*2]}.Max();
                    await CommandAsync($"OMINI {Convert.ToHexString(bars)}",token);
                }else{output?.Dispose();output=null;if(mini)await CommandAsync("OMINI 0000000000000000",token);}
                await Task.Delay(theme==20||mini?50:150,token);
            }catch(OperationCanceledException)when(token.IsCancellationRequested){break;}
            catch(Exception e){AppLog.Write($"[CLOUD INTEGRATION] {e.Message}");await Task.Delay(1000,token);}
        }}catch(OperationCanceledException){}finally{voice?.Dispose();output?.Dispose();}
    }
}
