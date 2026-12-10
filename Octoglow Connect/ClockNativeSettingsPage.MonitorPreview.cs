using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace OctoglowSender;
public sealed partial class ClockNativeSettingsPage
{
    private static string MonitorModeText(DuoMonitorMode mode,bool hasHue)=>mode switch
    {
        DuoMonitorMode.Color=>L("Culoare detectată · nuanță adaptată pentru RGB","Color detected · hue adapted for RGB"),
        DuoMonitorMode.Neutral=>hasHue?L("Scenă neutră · păstrez ultima nuanță","Neutral scene · keeping the last hue"):L("Scenă neutră · nu există o nuanță clară","Neutral scene · no clear hue"),
        DuoMonitorMode.WhitePending=>L("Confirm că ecranul este aproape complet alb…","Confirming an almost entirely white screen…"),
        DuoMonitorMode.White=>L("Ecran aproape complet alb","Almost entirely white screen"),
        DuoMonitorMode.Black=>L("Scenă întunecată · intensitate zero","Dark scene · zero intensity"),
        DuoMonitorMode.Unavailable=>L("Monitor indisponibil","Monitor unavailable"),
        _=>L("Pornește telemetria pentru previzualizare","Enable this telemetry for a live preview"),
    };
    private Action BuildDuoMonitorPreview(bool heading=true)
    {
        if(heading)AddSection(L("Culori live","Live colors"));
        var rawBrush=new SolidColorBrush(Microsoft.UI.Colors.Transparent);var outputBrush=new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var raw=ValueText("—");var output=ValueText("—");var level=ValueText("—");
        FrameworkElement Swatch(SolidColorBrush brush,TextBlock text)=>Inline(text,new Border{Width=36,Height=36,CornerRadius=new CornerRadius(6),Background=brush});
        Add(SettingsCard("\uE7F4",L("Detectată pe monitor","Detected on monitor"),null,Swatch(rawBrush,raw)));
        Add(SettingsCard("\uE790",L("Adaptată pentru bandă","Adapted for the strip"),null,Swatch(outputBrush,output)));
        Add(SettingsCard("\uE706",L("Intensitatea sursei","Source intensity"),null,level));
        var state=Secondary("");var failure=ManagerErrorLine();Add(SettingsCard("\uE946",L("Stare","Status"),null,new StackPanel{Spacing=1,Children={state,failure}}));
        Add(Secondary(L("Luminozitatea benzii și Auto Dim se aplică în continuare. Griurile nu forțează alb; albul apare doar când aproape tot ecranul este alb.","Strip brightness and Auto Dim still apply. Grays do not force white; white appears only when almost the whole screen is white.")));
        void Refresh()
        {
            var preview=LightDuoRuntime.MonitorStatus(DuoDevice.Id);
            bool fresh=preview is not null&&Environment.TickCount64-preview.At<1500;
            var mode=!fresh?DuoMonitorMode.Unavailable:preview!.Mode;
            bool available=fresh&&mode is not(DuoMonitorMode.Disabled or DuoMonitorMode.Unavailable);
            raw.Text=available?DuoTelemetryMath.Hex(preview!.Detected):"—";output.Text=available?DuoTelemetryMath.Hex(preview!.Output):"—";level.Text=available?preview!.Level+"%":"—";
            rawBrush.Color=available?ParseDuoColor(raw.Text):Microsoft.UI.Colors.Transparent;outputBrush.Color=available?ParseDuoColor(output.Text):Microsoft.UI.Colors.Transparent;
            state.Text=MonitorModeText(mode,available&&preview!.Output!=0);failure.Text=state.Text;bool error=mode==DuoMonitorMode.Unavailable;state.Visibility=error?Visibility.Collapsed:Visibility.Visible;failure.Visibility=error?Visibility.Visible:Visibility.Collapsed;
        }
        Refresh();var timer=DispatcherQueue.CreateTimer();timer.Interval=TimeSpan.FromMilliseconds(200);timer.Tick+=(_,_)=>Refresh();timer.Start();return()=>timer.Stop();
    }
}
