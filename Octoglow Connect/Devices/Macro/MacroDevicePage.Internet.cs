using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender.Devices.Macro;
public sealed partial class MacroDevicePage
{
    private void RenderInternetAccess()
    {
        var config=_configuration;
        if(config is null) return;
        var toggle=new ToggleSwitch { IsOn=config.InternetAccess, OnContent="", OffContent="", IsEnabled=config.OledMaxTheme>=9 };
        IntegrationContent.Children.Add(SettingCard("\uE774",M("Acces la internet","Internet access"),
            config.OledMaxTheme<9 ? M("Actualizează firmware-ul pentru această integrare.","Update firmware to enable this integration.") :
            M("Permite sincronizarea orei din Windows prin Connect. Placa nu se conectează direct la internet.","Allows Windows time synchronization through Connect. The board does not connect directly to the internet."),toggle));
        toggle.Toggled += async (_,_) => {
            if(!toggle.IsEnabled) return;
            toggle.IsEnabled=false;
            try {
                await _serial.SaveInternetAccessAsync(toggle.IsOn);
                config.InternetAccess=toggle.IsOn;
                if(!toggle.IsOn && config.OledTheme==9) config.OledTheme=0;
                UpdateCloudOled();
            } catch(Exception error) { toggle.IsOn=config.InternetAccess;ShowMacroMessage(InfoBarSeverity.Error,error.Message); }
            finally {toggle.IsEnabled=true;}
        };
    }
}
