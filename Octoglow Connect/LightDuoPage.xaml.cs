using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;

namespace OctoglowSender;

public sealed partial class LightDuoPage : Page
{
    private DeviceDescriptor? _device;
    private CancellationTokenSource? _lifetime;
    private bool _configured, _authenticated, _busy, _setupIncomplete;
    private string _section = "";
    private static string L(string ro, string en) => AppStrings.IsEnglish ? en : ro;
    public LightDuoPage() { InitializeComponent(); Loaded += LoadedPage; }
    protected override void OnNavigatedTo(NavigationEventArgs e) { base.OnNavigatedTo(e); _device = e.Parameter as DeviceDescriptor; }
    private async void LoadedPage(object sender, RoutedEventArgs e)
    {
        if (_lifetime is not null) return;
        _lifetime = new(); AppStrings.LanguageChanged += LanguageChanged;
        SetConnection(L("Se conectează…", "Connecting…"), "\uE895");
        Localize(); Sections.SelectedItem = ConfigurationItem;
        if (_device is null) return;
        App.DeviceHub.RememberLightDuo(_device);
        await CheckConnection();
        if (_lifetime is not null) _ = Poll(_lifetime.Token);
    }
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _lifetime?.Cancel(); _lifetime = null; AppStrings.LanguageChanged -= LanguageChanged;
        base.OnNavigatedFrom(e);
    }
    private void LanguageChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(Localize);
    private void Localize()
    {
        ConfigurationItem.Text = L("Configurări", "Configurations"); IntegrationsItem.Text = L("Integrări", "Integrations"); ActivityItem.Text = L("Jurnal de activitate", "Activity Log");
        ToolTipService.SetToolTip(AboutButton, L("Despre", "About"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(AboutButton, L("Despre", "About"));
    }
    private async Task Poll(CancellationToken token)
    {
        try { while (!token.IsCancellationRequested) { await Task.Delay(5000, token); await CheckConnection(false); } }
        catch (OperationCanceledException) { }
    }
    private async Task CheckConnection(bool showSignIn = true)
    {
        if (_device is null || _busy || _lifetime is null) return;
        _busy = true; var token = _lifetime.Token;
        try
        {
            var auth = await LightDuoDeviceApi.AuthStateAsync(_device, token);
            _configured = auth.Configured;
            _setupIncomplete = !auth.Completed;
            if (!_configured) { _authenticated = false; if (showSignIn) BuildSignIn(); SetConnection(L("Configurare inițială", "Set up"), "\uE713"); return; }
            try
            {
                await LightDuoDeviceApi.GetAsync(_device, "/whoami", token); _authenticated = true;
                SignInHost.Visibility = Visibility.Collapsed;
                SetConnection(L("Conectat", "Connected"), "\uE73E"); Navigate(_section.Length == 0 ? "configuration" : _section, true);
                if (_setupIncomplete) BuildFinishSetup();
            }
            catch (Exception error) when (error is LightDuoSignInException or HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden })
            {
                _authenticated = false; SetConnection(L("Autentificare", "Sign in"), "\uE72E"); if (showSignIn) BuildSignIn();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) { SetConnection(L("Deconectat", "Disconnected"), "\uE871"); if (showSignIn) ShowError(error is TaskCanceledException ? L("Light Duo nu a răspuns la timp.", "Light Duo did not respond in time.") : error.Message); }
        finally { _busy = false; }
    }
    private void SetConnection(string text, string glyph)
    {
        if (_device is not null && ConnectionText.Text != text) AppLog.WriteLightDuo(_device.Id, "[CONNECTION] " + text);
        ConnectionText.Text = text; ConnectionIcon.Glyph = glyph;
    }
    private void ShowError(string text) { Message.Severity = InfoBarSeverity.Error; Message.Message = text; Message.IsOpen = true; }
    private bool _signInOpen;
    private async void BuildSignIn(){if(_signInOpen||_device is null||XamlRoot is null)return;_signInOpen=true;try{if(await LightDuoSignIn.ShowAsync(_device,XamlRoot)){_busy=false;await CheckConnection(false);}}catch(Exception error){ShowError(error.Message);}finally{_signInOpen=false;}}
    private void BuildFinishSetup()
    {
        SignInHost.Visibility = Visibility.Visible; SignInContent.Children.Clear();
        SignInContent.Children.Add(new TextBlock { Text = L("Alege rețeaua din Configurări, apoi finalizează.", "Choose the network in Configurations, then finish setup."), TextWrapping = TextWrapping.Wrap });
        var ap = new CheckBox { Content = L("Folosește în modul Access Point", "Use in Access Point mode"), IsChecked = true };
        var finish = new Button { Content = L("Finalizează configurarea", "Finish setup"), Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        SignInContent.Children.Add(ap); SignInContent.Children.Add(finish);
        finish.Click += async (_, _) =>
        {
            if (_device is null) return; finish.IsEnabled = false;
            try
            {
                await LightDuoDeviceApi.PostAsync(_device, "/oobefinish", new Dictionary<string, string> { ["ap"] = ap.IsChecked == true ? "1" : "0" });
                _setupIncomplete = false; SignInHost.Visibility = Visibility.Collapsed;
                Message.Severity = InfoBarSeverity.Success; Message.Message = L("Configurare terminată. Light Duo repornește.", "Setup complete. Light Duo is restarting."); Message.IsOpen = true;
            }
            catch (Exception error) { ShowError(error.Message); }
            finally { finish.IsEnabled = true; }
        };
    }
    private void Section_Changed(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) => Navigate(sender.SelectedItem?.Tag?.ToString() ?? "configuration");
    private void Navigate(string section, bool onlyIfEmpty = false)
    {
        if (!_authenticated || _device is null || onlyIfEmpty && ContentFrame.Content is not null || _section == section && !onlyIfEmpty) return;
        int Index(string s) => s == "configuration" ? 0 : s == "integrations" ? 1 : 2;
        var transition = new SlideNavigationTransitionInfo { Effect = Index(section) >= Index(_section) ? SlideNavigationTransitionEffect.FromRight : SlideNavigationTransitionEffect.FromLeft };
        _section = section;
        if (section == "activity") ContentFrame.Navigate(typeof(LogsPage), _device, transition);
        else ContentFrame.Navigate(typeof(ClockNativeSettingsPage), new ClockSettingsNavigation(section == "integrations" ? ClockSettingsSection.Integrations : ClockSettingsSection.Configuration, _device), transition);
    }
    private async void Connection_Click(object sender,RoutedEventArgs e)
    {
        if(_device is null||XamlRoot is null)return;if(!_authenticated){BuildSignIn();return;}
        var dialog=new ContentDialog{XamlRoot=XamlRoot,Title=DialogHeading.Create("\uE8BB",L("Te deconectezi de la Light Duo?","Disconnect from Light Duo?")),Content=new TextBlock{Text=L("Aplicația oprește notificările, media și telemetria până te autentifici din nou.","The app stops sending notifications, media and telemetry until you sign in again."),TextWrapping=TextWrapping.Wrap},PrimaryButtonText=L("Deconectează","Disconnect"),CloseButtonText=L("Anulează","Cancel"),DefaultButton=ContentDialogButton.Close,RequestedTheme=ActualTheme};
        if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;await LightDuoDeviceApi.DisconnectAsync(_device);_authenticated=false;ContentFrame.Content=null;_section="";SetConnection(L("Autentificare","Sign in"),"\uE72E");
    }
    private void About_Click(object sender, RoutedEventArgs e) => ClockNativeSettingsPage.ShowPanel(ClockSettingsSection.About, _device, this);
}
