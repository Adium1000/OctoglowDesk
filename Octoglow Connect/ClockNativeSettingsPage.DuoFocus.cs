using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private static string FocusDescription(DuoOptions options)=>!options.FocusSupported?L("Actualizează firmware-ul la 0.1.8","Update firmware to 0.1.8"):options.FocusActive?L("Pornit · telemetria este suspendată","On · telemetry is paused"):options.FocusScheduled&&!options.FocusClockKnown&&!options.FocusOverride?L("Programat · se așteaptă ora dispozitivului","Scheduled · waiting for device time"):options.FocusScheduled?L("Programat · în afara intervalului","Scheduled · outside the interval"):L("Oprit","Off");
    private static string FocusTime(int minute)=>$"{minute/60:00}:{minute%60:00}";
    private void SaveDuoFocus(Dictionary<string,string> values,string key="active",int delay=0)=>QueueSave("duo:focus:"+key,async token=>{await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/focus",values,token);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);},delay);
    private void OpenDuoFocus(){var page=new ClockNativeSettingsPage{_device=DuoDevice,_panelOwner=_panelOwner??this,_duoTelemetryKey="focus"};page.OpenPanel(ClockSettingsSection.DuoTelemetry);}
    private Action<DuoOptions> BuildDuoFocusRow(DuoOptions initial,bool showSettings=true)
    {
        bool updating=false;var toggle=Toggle(initial.FocusActive);toggle.IsEnabled=initial.FocusSupported;
        toggle.Toggled+=(_,_)=>{if(!updating)SaveDuoFocus(new(){{"active",toggle.IsOn?"1":"0"}});};
        var settings=TransparentIconButton("\uE713",16);settings.IsEnabled=initial.FocusSupported;settings.Click+=(_,_)=>OpenDuoFocus();ToolTipService.SetToolTip(settings,L("Programarea modului de concentrare","Focus Mode schedule"));
        var status=Secondary(FocusDescription(initial));var row=SettingsCard("\uE708",L("Mod concentrare","Focus Mode"),status.Text,showSettings?Inline(settings,toggle):toggle);
        var host=new StackPanel{Spacing=4,Children={row}};AddSection(L("Mod concentrare","Focus Mode"));Add(host);var captions=DuoFocusTexts(row).Where(x=>x.Text==status.Text).ToList();
        return options=>{if(_savesRunning>0||_pendingSaves.Keys.Any(k=>k.StartsWith("duo:focus:",StringComparison.Ordinal)))return;updating=true;try{toggle.IsOn=options.FocusActive;toggle.IsEnabled=settings.IsEnabled=options.FocusSupported;status.Text=FocusDescription(options)+(options.FocusScheduled?" · "+FocusTime(options.FocusFrom)+"–"+FocusTime(options.FocusTo):"");foreach(var caption in captions)caption.Text=status.Text;}finally{updating=false;}};
    }
    private static IEnumerable<TextBlock> DuoFocusTexts(UIElement element){if(element is TextBlock text)yield return text;IEnumerable<UIElement> children=element is Panel panel?panel.Children:element is Border{Child:{} child}?[child]:[];foreach(var entry in children)foreach(var textChild in DuoFocusTexts(entry))yield return textChild;}
    private Action BuildDuoFocusSettings(DuoOptions options)
    {
        var schedule=Toggle(options.FocusScheduled);schedule.IsEnabled=options.FocusSupported;
        var from=TimeBox(FocusTime(options.FocusFrom));var to=TimeBox(FocusTime(options.FocusTo));from.MinWidth=to.MinWidth=150;from.Width=to.Width=150;
        void Save(){int begin=(int)from.Time.TotalMinutes,end=(int)to.Time.TotalMinutes;if(begin==end){ShowError(L("Alege ore diferite pentru început și sfârșit.","Choose different start and end times."));return;}SaveDuoFocus(new(){{"scheduled",schedule.IsOn?"1":"0"},{"from",begin.ToString(Inv)},{"to",end.ToString(Inv)}},"schedule",120);}
        schedule.Toggled+=(_,_)=>Save();from.TimeChanged+=(_,_)=>Save();to.TimeChanged+=(_,_)=>Save();
        AddSection(L("Programare","Schedule"));
        Add(ToggleGroup("\uE823",L("Interval automat","Automatic interval"),L("Folosește ora locală a dispozitivului.","Uses the device's local time."),schedule,[SubRow(L("Interval","Interval"),L("De la / până la","From / to"),new StackPanel{Spacing=8,Children={from,to}})]));

        return ()=>{};
    }
}
