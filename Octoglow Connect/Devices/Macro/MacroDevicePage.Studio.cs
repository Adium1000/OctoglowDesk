using OctoglowSender.Devices.Macro.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.UI.Notifications.Management;
namespace OctoglowSender.Devices.Macro;
public sealed partial class MacroDevicePage
{
    private bool _studioReadPending;
    private DateTime _studioRetryAfter;
    private int _studioViewGeneration;
    private readonly WriteableBitmap _studioPreview = new(OledPreviewFrame.Width, OledPreviewFrame.Height);
    private readonly OledPreviewFrame _studioFrame = new();

    private static void PaintOledBitmap(WriteableBitmap bitmap, OledPreviewFrame frame, byte[] data)
    {
        if (!frame.Update(data)) return;
        using var stream = bitmap.PixelBuffer.AsStream();
        stream.Write(frame.Pixels);
        bitmap.Invalidate();
    }

    private async void UpdateStudioPreview()
    {
        if (_studioReadPending || _cloudEditorPreviewOwner is not null || !_isLoaded ||
            !_serial.IsConnected || DateTime.UtcNow < _studioRetryAfter) return;
        var generation = _studioViewGeneration;
        var serial = _serial;
        var config = _configuration;
        if (config?.Studio.Supported != true) return;
        _studioReadPending = true;
        try
        {
            var data = await serial.TryReadOledPixelsAsync();
            if (data is null || generation != _studioViewGeneration || !_isLoaded ||
                !ReferenceEquals(serial, _serial) || !ReferenceEquals(config, _configuration) ||
                !serial.IsConnected || _cloudEditorPreviewOwner is not null) return;
            PaintOledBitmap(_studioPreview, _studioFrame, data);
            if (CloudThemeCanvas.Children.FirstOrDefault() is not Image image || image.Source != _studioPreview)
            {
                CloudOledClassic.Visibility = Visibility.Collapsed;
                CloudThemePreview.Visibility = Visibility.Visible;
                CloudThemeCanvas.Children.Clear();
                CloudThemeCanvas.Children.Add(new Image { Width = 128, Height = 32, Source = _studioPreview, Stretch = Stretch.Fill });
            }
            double opacity = config.Studio.Brightness / 100.0;
            if (CloudThemePreview.Opacity != opacity) CloudThemePreview.Opacity = opacity;
        }
        catch (Exception error)
        {
            if (generation == _studioViewGeneration) _studioRetryAfter = DateTime.UtcNow.AddSeconds(2);
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
        finally { _studioReadPending = false; }
    }
    private async Task StudioSave(string command){await _serial.StudioCommandAsync(command);if(_configuration is {} c)_serial.SetStudioState(c);}
    private FrameworkElement StudioSlider(string title,string description,int value,int min,int max,int step,Func<int,Task> save,string glyph="\uE706"){
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,StepFrequency=step,Width=190};var number=new TextBlock{Text=value.ToString(),VerticalAlignment=VerticalAlignment.Center,MinWidth=38};
        var panel=new StackPanel{Orientation=Orientation.Horizontal,Spacing=12};panel.Children.Add(slider);panel.Children.Add(number);
        BindLiveSlider(slider,number,save,v=>number.Text=v.ToString());
        return ClockNativeSettingsPage.SettingsCard(glyph,title,description,panel);
    }
    private void RenderCloudIntegration(IntegrationPage page){
        if(page==IntegrationPage.Internet){RenderInternetAccess();return;}
        if(_configuration?.Studio is not {Supported:true} st)return;
        var bit=page==IntegrationPage.Media?1:page==IntegrationPage.Notifications?2:4;
        var header=IntegrationHeader(page);
        if(st.ManagerSupported)IntegrationContent.Children.Add(Explanation(M("Activarea și aspectul se configurează în Manager de tile-uri.","Enable and customize this activity in Tile Manager.")));
        var toggle=new ToggleSwitch{IsOn=(st.Mask&bit)!=0,OnContent="",OffContent=""};
        if(!st.ManagerSupported)IntegrationContent.Children.Add(SettingCard(header.Glyph,M("Activează integrarea","Enable integration"),M("Disponibilă cât timp Octoglow Connect rulează.","Available while Octoglow Connect is running."),toggle));
        toggle.Toggled+=async(_,_)=>{if(!toggle.IsEnabled)return;toggle.IsEnabled=false;var old=st.Mask;
            try{
                if(bit==2&&toggle.IsOn&&await UserNotificationListener.Current.RequestAccessAsync()!=UserNotificationListenerAccessStatus.Allowed)throw new InvalidOperationException(M("Windows nu a acordat acces la notificări.","Windows did not grant notification access."));
                var next=toggle.IsOn?old|bit:old&~bit;await StudioSave($"OINTEGRATIONS {next} {st.Bus} {st.Mode}");st.Mask=next;
            }catch(Exception e){toggle.IsOn=(old&bit)!=0;ShowMacroMessage(InfoBarSeverity.Error,e.Message);}finally{toggle.IsEnabled=true;}
        };
        if(page==IntegrationPage.Media){
            var options=st.Options[18];
            var paused=new ToggleSwitch{IsOn=options[1]!=0,OnContent="",OffContent=""};
            paused.Toggled+=async(_,_)=>{if(!paused.IsEnabled)return;paused.IsEnabled=false;try{var next=(int[])options.Clone();next[1]=paused.IsOn?1:0;await StudioSave($"OPTS 18 {string.Join(' ',next)}");next.CopyTo(options,0);}catch(Exception e){paused.IsOn=options[1]!=0;ShowMacroMessage(InfoBarSeverity.Error,e.Message);}finally{paused.IsEnabled=true;}};
            IntegrationContent.Children.Add(SettingCard("\uE769",M("Păstrează melodia în pauză","Keep track while paused"),M("Continuă afișarea titlului și autorului când redarea este pusă pe pauză.","Keep showing the title and artist when playback is paused."),paused));
        }
        if(page==IntegrationPage.Media){
            var app=ConfigStore.Load();void Error(string text)=>ShowMacroMessage(InfoBarSeverity.Error,text);
            IntegrationContent.Children.Add(ClockNativeSettingsPage.PlayerListExpander("\uE8D6",M("Playere audio","Audio players"),M("Nume player audio","Audio player name"),app.MusicPlayers,(saved,players)=>saved.MusicPlayers=players,Error));
            IntegrationContent.Children.Add(ClockNativeSettingsPage.PlayerListExpander("\uE714",M("Playere video","Video players"),M("Nume player video","Video player name"),app.VideoPlayers,(saved,players)=>saved.VideoPlayers=players,Error));
            IntegrationContent.Children.Add(Explanation(M("Liste comune cu Octoglow Clock.","Shared lists with Octoglow Clock.")));
            if(!st.ManagerSupported)IntegrationContent.Children.Add(CloudPriorityEditor(1));
        }
        if(page!=IntegrationPage.Voice)return;
        var modes=new List<(string,int)>();
        if(_configuration!.SupportsCloudPlus)modes.AddRange([(M("Bare spectrale","Spectrum bars"),0),(M("Oglindă","Mirror"),1),(M("Osciloscop","Oscilloscope"),2),(M("Inele pulsante","Pulse rings"),3),(M("Panglici stereo","Stereo ribbons"),4)]);
        else modes.AddRange([(M("Spectru","Spectrum"),0),(M("VU metru","VU meter"),1),(M("Stereo","Stereo"),2),(M("Formă de undă","Waveform"),3),(M("Bare orizontale","Horizontal bars"),4)]);
        if(_configuration.VoiceModeMax>=7)modes.AddRange([(M("Munți stereo","Stereo mountains"),5),(M("Particule","Particles"),6),(M("Nivel stereo","Stereo meters"),7)]);
        var bus=Choices([("B1",0),("B2",1),("B3",2)],st.Bus);var mode=Choices(modes.ToArray(),st.Mode);
        async Task Save(){if(!bus.IsEnabled)return;bus.IsEnabled=mode.IsEnabled=false;try{await StudioSave($"OINTEGRATIONS {st.Mask} {Selected(bus)} {Selected(mode)}");st.Bus=Selected(bus);st.Mode=Selected(mode);}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}finally{bus.IsEnabled=mode.IsEnabled=true;}}
        bus.SelectionChanged+=async(_,_)=>await Save();mode.SelectionChanged+=async(_,_)=>await Save();
        IntegrationContent.Children.Add(SettingCard("\uE767",M("Ieșire Voicemeeter","Voicemeeter output"),"",bus));
        if(!st.ManagerSupported)IntegrationContent.Children.Add(SettingCard("\uE9D9",M("Vizualizare","Visualization"),"",mode));
    }
}
