namespace OctoglowSender;
public sealed partial class ClockNativeSettingsPage
{
    private static string WebAlertGlyph(string action)=>action switch
    {
        "access"=>"\uE774", "login"=>"\uE77B", "locked"=>"\uE72E", _=>"\uE701",
    };
}
