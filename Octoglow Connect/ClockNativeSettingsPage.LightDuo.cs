using Microsoft.UI.Xaml.Media;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private DeviceDescriptor DuoDevice => _device ?? throw new InvalidOperationException("Light Duo unavailable.");
    private Action? BuildDuoSection(ClockSettingsSection section, ClockDeviceState? state)
    {
        switch (section)
        {

            case ClockSettingsSection.Credentials: BuildDuoSignInDetails();return null;
            case ClockSettingsSection.Configuration:
                AddSection(L("Conexiune", "Connection")); AddPanelCard(ClockSettingsSection.Wifi); AddPanelCard(ClockSettingsSection.AccessPoint);
                AddSection(L("Periferice", "Peripherals")); AddPanelCard(ClockSettingsSection.DuoStrips); AddPanelCard(ClockSettingsSection.Buzzer); AddPanelCard(ClockSettingsSection.DuoIr);
                AddSection(L("Sistem", "System")); AddPanelCard(ClockSettingsSection.GeneralManagement); AddPanelCard(ClockSettingsSection.About); return null;
            case ClockSettingsSection.GeneralManagement:
                AddSection(L("Dispozitiv", "Device")); AddPanelCard(ClockSettingsSection.Hardware); AddPanelCard(ClockSettingsSection.Power);
                AddSection(L("Utilizator", "User")); AddPanelCard(ClockSettingsSection.Preferences, L("Cont și pornire", "Account and startup"));
                AddSection(L("Backup și restaurare", "Backup and Restore")); BuildDuoBackup(); return null;
            case ClockSettingsSection.DuoAudio: BuildMediaPlayerPage(); return null;
            case ClockSettingsSection.MediaPlayer: BuildMediaPlayerPage(); return null;
            case ClockSettingsSection.DuoInput: BuildDuoInputIntegration(); return null;
            case ClockSettingsSection.DuoMonitor: BuildDuoMonitorIntegration();return null;
            case ClockSettingsSection.DuoIr:return BuildDuoIr();
            case ClockSettingsSection.DuoTelemetry: return BuildDuoTelemetryPage();
            case ClockSettingsSection.DuoNotifications: return BuildDuoNotifications();
            case ClockSettingsSection.Integrations:
                AddSection(L("Aplicații", "Apps"));
                AddPanelCard(ClockSettingsSection.DuoNotifications); AddPanelCard(ClockSettingsSection.MediaPlayer); AddPanelCard(ClockSettingsSection.DuoInput); AddPanelCard(ClockSettingsSection.DuoMonitor);return null;
        }
        if (state is null) return null;
        switch (section)
        {
            case ClockSettingsSection.Wifi: return BuildWifi(state);
            case ClockSettingsSection.AccessPoint: BuildAccessPoint(state); break;
            case ClockSettingsSection.Hardware: return BuildHardwarePage(state);
            case ClockSettingsSection.DuoStrips: BuildDuoOutputs(DuoLeds.Read(state.Object("led").Raw)); break;
            case ClockSettingsSection.Buzzer: BuildDuoBuzzer(state); break;
            case ClockSettingsSection.LanguageManager:
                AddSection(L("Limbă", "Language"));
                var language = ChoiceBox([("English", "en"), ("Română", "ro")], state.String("lang", "ro"));
                language.SelectionChanged += (_, _) => QueueSetting("uilang", ChoiceValue(language));
                Add(SettingsCard("\uE774", L("Limba interfeței Light Duo", "Light Duo interface language"), L("Se aplică și în interfața web a dispozitivului", "Also applies to the device web interface"), language)); break;
            case ClockSettingsSection.Preferences: BuildDuoPreferences(state); break;
            case ClockSettingsSection.Power: return BuildPowerPage(state);
            case ClockSettingsSection.About: BuildDuoAbout(state); break;
            case ClockSettingsSection.Account: BuildAccount(); break;

            case ClockSettingsSection.Backup: BuildDuoBackup(); break;
        }
        return null;
    }
    private void BuildDuoBuzzer(ClockDeviceState state)
    {
        AddSection(L("Volum", "Volume"));
        var enabled = Toggle(state.Bool("buzzer", true));
        enabled.Toggled += (_, _) => QueueSetting("buzzer", enabled.IsOn ? "1" : "0");
        Add(SettingsCard("\uE767", "Buzzer", L("Permite dispozitivului să redea sunete.", "Lets Light Duo play sounds."), enabled));
        var volume = NewSlider(0, 100, state.Int("buzzerVolume", 80), 200);
        volume.ValueChanged += (_, _) => QueueSave("duo:volume", t => Post(t, "/buzzersett", ("volume", Str((int)volume.Value)), ("preview", "1")), 300);
        Add(SettingsCard("\uE9E9", L("Volum", "Volume"), L("Cât de tare sună beep-urile", "How loud the beeps are"), SliderWithValue(volume, Percent)));
        AddSection(L("Sunete pentru evenimente", "Sounds for Events"));
        var sounds = ChoiceBox(EventSounds(), state.String("eventSoundStartup", "powerup"));
        sounds.SelectionChanged += (_, _) => QueueSave("duo:startup", t => Post(t, "/eventsoundsett", ("event", "startup"), ("preset", ChoiceValue(sounds)), ("preview", "1")), 0);
        Add(SettingsCard("\uE7E8",L("Sunet de pornire","Startup sound"),null,sounds));BuildDuoEventSounds();
    }
    private bool _duoSoundAlertsOpen;
    private void BuildDuoEventSounds()
    {
        var host=new StackPanel{Spacing=4};Add(host);_=Read();
        async Task Read()
        {
            try
            {
                var state=JsonNode.Parse(await LightDuoDeviceApi.GetAsync(DuoDevice,"/eventsounds"))!;
                FrameworkElement Sound(string key,string glyph,string title)
                {
                    var picker=ChoiceBox(EventSounds(),state[key]?.GetValue<string>()??"none");
                    picker.SelectionChanged+=(_,_)=>{var value=ChoiceValue(picker);QueueSave("duo:sound:"+key,async token=>{await Post(token,"/eventsoundsett",("event",key),("preset",value),("preview","1"));state[key]=value;},0);};
                    return SettingsCard(glyph,title,null,picker);
                }
                host.Children.Add(Sound("notification",PriorityGlyph("notif"),L("Notificare nouă","New Notification")));
                host.Children.Add(Sound("ir","\uE957",L("Semnal IR recepționat","IR Signal Received")));
                host.Children.Add(NavCard(PriorityGlyph("webaccess"),L("Alerte","Alerts"),"",async()=>
                {
                    var root=XamlRoot??_panelOwner?.XamlRoot;if(root is null||_duoSoundAlertsOpen)return;
                    _duoSoundAlertsOpen=true;
                    var rows=new StackPanel{Spacing=4};
                    rows.Children.Add(Sound("web",WebAlertGlyph("access"),L("Interfață web accesată","Web Interface Accessed")));
                    rows.Children.Add(Sound("login",WebAlertGlyph("login"),L("Autentificare nouă","New Login")));
                    rows.Children.Add(Sound("blocked",WebAlertGlyph("locked"),L("Autentificare blocată","Login Blocked")));
                    rows.Children.Add(Sound("wifi",WebAlertGlyph("net"),L("Conexiune WiFi pierdută","WiFi Connection Lost")));
                    var dialog=new ContentDialog{XamlRoot=root,Title=DialogHeading.Create(PriorityGlyph("webaccess"),L("Alerte","Alerts")),Content=new ScrollViewer{MaxHeight=Math.Max(180,root.Size.Height-260),Content=rows},CloseButtonText=L("Gata","Done"),DefaultButton=ContentDialogButton.Close,RequestedTheme=ThemeSource.ActualTheme};
                    try{await dialog.ShowAsync();}catch(System.Runtime.InteropServices.COMException){}finally{_duoSoundAlertsOpen=false;}
                }));
            }
            catch(Exception error){host.Children.Add(Secondary(FriendlyError(error)));}
        }
    }

    private void BuildDuoPreferences(ClockDeviceState state)
    {
        AddSection(L("Interfață","Interface"));
        var highlight=Toggle(state.Bool("liveHl",true));highlight.IsEnabled=state.Has("liveHl");
        highlight.Toggled+=(_,_)=>QueueSave("duo:liveHl",token=>Post(token,"/telemetry/tuning",("liveHl",highlight.IsOn?"1":"0")),0);
        Add(SettingsCard("\uE7E6",L("Evidențiați tile-ul activ","Highlight the Active Tile"),L("Colorează în listă sursa care controlează benzile","Highlights the telemetry source controlling the strips"),highlight));
        BuildStartupPreference(state);
        if (state.Has("wifiAutoRetry") && state.Has("wifiRetrySec"))
        {
            AddSection(L("Conexiune Wi-Fi", "Wi-Fi connection"));
            var retry = Toggle(state.Bool("wifiAutoRetry", true));
            var interval = new NumberBox { Minimum = 30, Maximum = 300, SmallChange = 1,
                Value = Math.Clamp(state.Int("wifiRetrySec", 30), 30, 300), Width = 42, FontSize = 14, HorizontalContentAlignment = HorizontalAlignment.Right,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden, IsEnabled = retry.IsOn,
                BorderThickness = new Thickness(0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
            var intervalField = new Border
            {
                CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1),
                BorderBrush = Resource<Brush>("TextControlBorderBrush"), Background = Resource<Brush>("TextControlBackground"),
                Padding = new Thickness(4, 0, 8, 0),
                Child = Inline(interval, new TextBlock { Text = "s", VerticalAlignment = VerticalAlignment.Center },
                    new FontIcon { Glyph = "\uE823", FontSize = 14, VerticalAlignment = VerticalAlignment.Center }),
            };
            var intervalCard = SettingsCard("\uE823", L("Interval de reconectare", "Retry interval"),
                L("De la 30 la 300 de secunde", "Between 30 and 300 seconds"), intervalField);
            intervalCard.Visibility = retry.IsOn ? Visibility.Visible : Visibility.Collapsed;
            retry.Toggled += (_, _) => { interval.IsEnabled = retry.IsOn;
                intervalCard.Visibility = retry.IsOn ? Visibility.Visible : Visibility.Collapsed;
                SaveDuoTuning(new(){{"wifiautoretry",retry.IsOn?"1":"0"}},"wifiRetry"); };
            interval.ValueChanged += (_, args) => { if (!double.IsNaN(args.NewValue) && args.NewValue >= 30 && args.NewValue <= 300)
                SaveDuoTuning(new(){{"wifiretrysec",Str((int)args.NewValue)}},"wifiRetrySec",350); };
            Add(SettingsCard("\uE701", L("Reconectare Wi-Fi automată", "Automatically reconnect to Wi-Fi"),
                L("Încearcă din nou rețeaua salvată după deconectare", "Retry the saved network after a disconnect"), retry));
            Add(intervalCard);
        }

        BuildAccountPreference();
    }
    private void BuildDuoAbout(ClockDeviceState state)
    {
        AddSection(L("Informații","Information"));
        Add(SettingsCard("\uE968",L("Adresa IP","IP Address"),null,ValueText(state.String("ip",DuoDevice.Address??"-"))));
        Add(HostNameCard(state.String("host")));
        Add(SettingsCard("\uE823",L("Timp activ","Uptime"),null,ValueText(FormatUptime(TimeSpan.FromSeconds(Math.Max(0,state.Int("uptime")))))));
        Add(SettingsCard("\uE8D4",L("Identificator","Device ID"),null,ValueText(state.String("id"))));
        AddSection(L("Software","Software"));
        Add(SettingsCard("\uE9F5",L("Versiune","Version"),null,ValueText(state.String("fw","?"))));
        Add(NavCard("\uE895",L("Actualizări software","Software Updates"),L("Verifică și instalează firmware-ul Light Duo","Check and install Light Duo firmware"),()=>_=ShowSoftwareUpdateDialogAsync(state.String("fw",""), true)));
        Add(NavCard("\uE8A5",L("Licențe","Licenses"),L("Licența Octoglow și componentele open-source","Octoglow's license and its open-source components"),()=>_=ShowClockLicensesDialogAsync()));
        AddSection(L("Conexiune","Connection"));Add(NavCard(SectionGlyph(ClockSettingsSection.Credentials),L("Date de conectare","Sign-in details"),L("Adresa și contul cu care Connect accesează Light Duo","The address and account Connect uses for Light Duo"),()=>OpenConfigurationSection(ClockSettingsSection.Credentials)));
    }
    private void BuildDuoSignInDetails()
    {
        var saved=LightDuoSettings.Find(DuoDevice.Id);var address=new TextBox{Text=saved?.Address??DuoDevice.Address,MinWidth=220};var port=new NumberBox{Value=saved?.Port??DuoDevice.Port,Minimum=1,Maximum=65535,Width=100};var user=new TextBox{Text=saved?.User??"",MaxLength=32,MinWidth=220};var (view,password)=SecretField(LightDuoSettings.Unprotect(saved?.PasswordEncrypted??""),L("Parolă","Password"));
        AddSection(L("Adresă","Address"));Add(SettingsCard("\uE968",L("Adresă IP sau nume în rețea","IP address or hostname"),null,address));Add(SettingsCard("\uE71B","Port",null,port));AddSection(L("Cont","Account"));Add(SettingsCard("\uE77B",L("Utilizator","Username"),null,user));Add(SettingsCard("\uE72E",L("Parolă","Password"),null,view));var save=ActionButton(L("Salvează și conectează","Save and connect"),"\uE74E",true);save.Click+=async(_,_)=>await RunActionAsync(save,async token=>{if(string.IsNullOrWhiteSpace(address.Text)||string.IsNullOrWhiteSpace(user.Text)||password.Password.Length<4||(!double.IsFinite(port.Value)||port.Value<1||port.Value>65535))throw new InvalidOperationException(L("Verifică adresa și contul.","Check the address and account."));var origin=new UriBuilder("http",address.Text.Trim(),(int)port.Value).Uri;await LightDuoDeviceApi.SignInAsync(DuoDevice,user.Text.Trim(),password.Password,false,token,origin);},L("Conectat la Light Duo.","Connected to Light Duo."));Add(save);
    }
    private void BuildDuoBackup()
    {
        var export = ActionCard("\uE896", L("Exportă setările curente", "Export Current Settings"), L("Salvează o copie a setărilor Light Duo", "Save a copy of the Light Duo settings"), "", null).Card;
        export.Click += async (_, _) => await ExportDuoBackup(export); Add(export);
        var restore = ActionCard("\uE898", L("Încarcă un backup", "Upload a Backup"), L("Restaurează setările salvate", "Restore saved settings"), "", null).Card;
        restore.Click += async (_, _) => await RestoreDuoBackup(restore); Add(restore);
        var factory = ActionCard("\uE777", L("Resetează la setările din fabrică", "Reset to Factory Settings"), L("Șterge setările, rețeaua și contul", "Erase settings, network and account"), "", null).Card;
        factory.Click += async (_, _) =>
        {
            if (!await ConfirmAsync(L("Resetezi Light Duo?", "Reset Light Duo?"), L("Toate setările vor fi șterse. Dispozitivul repornește în modul AP și trebuie configurat din nou.", "All settings will be erased. The device restarts in AP mode and needs to be set up again."), L("Resetează", "Reset"))) return;
            await RunActionAsync(factory, t => Post(t, "/factoryreset"), L("Light Duo repornește în modul AP.", "Light Duo is restarting in AP mode."));
            LightDuoDeviceApi.Invalidate(DuoDevice);
        }; Add(factory);
    }
    private async Task ExportDuoBackup(Button button)
    {
        var selection = await ChooseBackupPartsAsync(); if (selection is null) return;
        button.IsEnabled = false;
        try
        {
            var (parts, omit) = selection.Value;
            var path = "/backup?" + string.Join('&', parts.Select(x => x + "=1")) + (omit ? "&omitSecrets=1" : "");
            var json = await LightDuoDeviceApi.GetAsync(DuoDevice, path);
            var n = JsonNode.Parse(json)!.AsObject(); n["exportedAt"] = DateTime.UtcNow.ToString("o", Inv); n["omitSecrets"] = omit;
            var picker = new FileSavePicker { SuggestedFileName = $"light-duo-backup-{DateTime.Now:yyyy-MM-dd}" };
            picker.FileTypeChoices.Add(L("Backup Light Duo", "Light Duo backup"), new List<string> { ".json" }); InitializePicker(picker);
            if (await picker.PickSaveFileAsync() is { } file) { await File.WriteAllTextAsync(file.Path, BackupText(n)); ShowSuccess(L("Backup salvat.", "Backup saved.")); }
        }
        catch (Exception error) { ShowError(FriendlyError(error)); }
        finally { button.IsEnabled = true; }
    }
    private async Task RestoreDuoBackup(Button button)
    {
        try
        {
            var picker = new FileOpenPicker(); picker.FileTypeFilter.Add(".json"); InitializePicker(picker);
            if (await picker.PickSingleFileAsync() is not { } file) return;
            var json = await File.ReadAllTextAsync(file.Path); var n = JsonNode.Parse(json);
            if (n?["kind"]?.GetValue<string>() != "light-duo" || n["complete"]?.GetValue<bool>() == false || n["nvs"] is not JsonObject) { ShowError(L("Fișierul nu este un backup Light Duo complet.", "This file is not a complete Light Duo backup.")); return; }
            if (!await ConfirmAsync(L("Aplici acest backup?", "Apply this backup?"), L("Setările selectate din backup sunt înlocuite. Light Duo repornește; rețeaua și contul se pot schimba dacă sunt incluse.", "The settings included in this backup will be replaced. Light Duo restarts; its network and account may change if included."), L("Aplică", "Apply"))) return;
            await RunActionAsync(button, t => ClockDeviceApi.PostJsonAsync(DuoDevice, "/restorebackup", json, t), L("Backup aplicat. Light Duo repornește.", "Backup applied. Light Duo is restarting."));
            if (n["nvs"]?["auth"] is not null) LightDuoDeviceApi.Invalidate(DuoDevice);
            AppLog.WriteLightDuo(DuoDevice.Id, "[BACKUP] " + L("Backup restaurat.", "Backup restored."));
        }
        catch (Exception error) { ShowError(FriendlyError(error)); }
    }
}
