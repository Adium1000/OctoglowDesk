using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace OctoglowSender;

// The clock itself, each in a panel of its own under Configuration: its
// brightness, the Wi-Fi network it joins and the Access Point it can make,
// and the account the app and the browser sign in with.
public sealed partial class ClockNativeSettingsPage
{
    // ------------------------------------------------------------------ brightness

    private sealed class BrightnessSettings
    {
        public int Level { get; set; }
        public bool Auto { get; set; }
        public string From { get; set; } = "22:00";
        public string To { get; set; } = "07:00";
        public int DimLevel { get; set; }
    }

    private void BuildBrightness(ClockDeviceState state)
    {
        var settings = new BrightnessSettings
        {
            Level = state.Int("bright", 4),
            Auto = state.Bool("dimAuto"),
            From = state.String("dimFrom", "22:00"),
            To = state.String("dimTo", "07:00"),
            DimLevel = state.Int("dimLevel", 1),
        };
        // /brightness takes the whole set every time.
        void Send(int delay) => QueueSave("brightness", token => Post(token, "/brightness",
            ("level", Str(settings.Level)),
            ("dimAuto", settings.Auto ? "1" : "0"),
            ("dimFrom", settings.From),
            ("dimTo", settings.To),
            ("dimLevel", Str(settings.DimLevel))), delay);

        AddSection(L("Ecran", "Screen"));
        var level = NewSlider(0, 16, settings.Level, 240);
        level.ValueChanged += (_, args) =>
        {
            settings.Level = (int)Math.Round(args.NewValue);
            Send(150);
        };
        Add(SettingsCard("", L("Nivel", "Level"),
            L("Cât de puternic luminează matricea", "How bright the matrix glows"),
            SliderWithValue(level, value => Str((int)Math.Round(value)))));

        AddSection(L("Noapte", "Night"));
        var automatic = Toggle(settings.Auto);
        automatic.Toggled += (_, _) =>
        {
            settings.Auto = automatic.IsOn;
            Send(0);
        };
        var from = TimeBox(settings.From);
        from.TimeChanged += (_, args) =>
        {
            settings.From = FormatTime(args.NewTime);
            Send(0);
        };
        var to = TimeBox(settings.To);
        to.TimeChanged += (_, args) =>
        {
            settings.To = FormatTime(args.NewTime);
            Send(0);
        };
        var dimLevel = NewSlider(0, 16, settings.DimLevel, 200);
        dimLevel.ValueChanged += (_, args) =>
        {
            settings.DimLevel = (int)Math.Round(args.NewValue);
            Send(150);
        };
        Add(ToggleGroup("", L("Dim automat", "Auto Dim"),
            L("Reduce luminozitatea noaptea", "Reduce brightness at night"),
            automatic,
            [
                SubRow(L("Interval", "Interval"), L("De la / până la", "From / to"),
                    Inline(from, new TextBlock { Text = "-", Opacity = 0.72, VerticalAlignment = VerticalAlignment.Center }, to)),
                SubRow(L("Luminozitate noapte", "Night brightness"), L("Nivelul folosit în interval", "The level used during the interval"),
                    SliderWithValue(dimLevel, value => Str((int)Math.Round(value)))),
            ]));
        AddLookingElseLinks((ClockSettingsSection.Power, L("Somn automat", "Automatic Sleep")));
    }

    // ------------------------------------------------------------------ wi-fi

    private sealed record WifiNetwork(string Ssid, int Rssi, bool Secured, string Auth);

    private Action? BuildWifi(ClockDeviceState state)
    {
        var inAccessPoint = state.Bool("ap");
        var savedSsid = state.String("ssid");
        var connected = state.Bool("wifiConnected", !inAccessPoint && !string.IsNullOrEmpty(savedSsid));
        savedSsid = connected ? state.String("connectedSsid", savedSsid) : "";
        inAccessPoint = !connected;
        var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;

        var scan = ActionButton(DeviceL("Căutați din nou", "Scan again"), "");
        AddSection(DeviceL("Rețeaua curentă", "Current network"));
        var currentNetwork = new StackPanel { Spacing = 4 };
        // Render the cached connection before /wifiinfo or /scan can block.
        RenderCurrentNetwork(currentNetwork, connected, savedSsid, null);
        Add(currentNetwork);
        Add(SectionWithAction(DeviceL("Rețele disponibile", "Available networks"), scan));
        var networks = new StackPanel { Spacing = 4 };
        Add(networks);
        var hidden = NavCard("", DeviceL("Rețea ascunsă", "Hidden Network"),
            DeviceL("Conectați ceasul la o rețea care nu își afișează numele", "Connect the clock to a network that doesn't show its name"),
            () => _ = ConnectToNetworkAsync(null, true));
        hidden.Content = HeaderGrid("", DeviceL("Rețea ascunsă", "Hidden Network"),
            DeviceL("Conectați ceasul la o rețea care nu își afișează numele", "Connect the clock to a network that doesn't show its name"), null);
        Add(hidden);
        scan.Click += (_, _) => _ = ScanNetworksAsync(networks, currentNetwork, scan, savedSsid, inAccessPoint, token);
        async Task AutoScanAsync()
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await ScanNetworksAsync(networks, currentNetwork, scan, savedSsid, inAccessPoint, token);
                    await Task.Delay(TimeSpan.FromSeconds(15), token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }
        _ = AutoScanAsync();
        return cancellation.Cancel;
    }

    // ------------------------------------------------------------------ access point

    private void BuildAccessPoint(ClockDeviceState state)
    {
        var inAccessPoint = state.Bool("ap");
        var apSsid = state.String("apSsid", "Octoglow");

        AddSection(DeviceL("Configurare rețea AP", "AP Network Configuration"));
        var credentials = NavCard("\uE701", DeviceL("Configurați datele rețelei AP", "Configure AP credentials"),
            DeviceL("Schimbați numele și parola rețelei ceasului", "Change the clock network name and password"),
            () => _ = ShowApCredentialsAsync(apSsid, name => apSsid = name));
        Add(credentials);

        var toggleAp = ActionCard("\uE88A",
            inAccessPoint ? DeviceL("Comutați în modul WiFi", "Switch to WiFi mode") : DeviceL("Comutați în modul AP", "Switch to AP mode"),
            inAccessPoint ? DeviceL("Modul Access Point este pornit acum.", "Access Point mode is on right now.")
                          : DeviceL("Ceasul este conectat acum la rețeaua WiFi.", "The clock is on its WiFi network right now."),
            "", null).Card;
        toggleAp.Click += async (_, _) =>
        {
            var confirmed = await ConfirmAsync(
                inAccessPoint ? DeviceL("Comutare în modul WiFi", "Switch to WiFi mode") : DeviceL("Comutare în modul AP", "Switch to AP mode"),
                inAccessPoint
                    ? DeviceL("Doriți să opriți modul Access Point și să vă reconectați la rețeaua WiFi salvată anterior?", "Do you want to stop Access Point mode and reconnect to the previously saved WiFi network?")
                    // Said first here: the app only finds the clock again from the clock's own network.
                    : DeviceL($"Aplicația pierde legătura cu ceasul până când și calculatorul se conectează la rețeaua „{apSsid}”. Doriți să opriți conexiunea WiFi și să porniți modul Access Point?",
                        $"The app loses the clock until this computer joins the \"{apSsid}\" network too. Do you want to stop the WiFi connection and start Access Point mode?"),
                DeviceL("Confirmați", "Confirm"));
            if (!confirmed) return;
            await RunActionAsync(toggleAp, action => Post(action, inAccessPoint ? "/stopap" : "/startap"),
                DeviceL("Comanda a fost trimisă. Legătura cu ceasul se poate întrerupe câteva secunde.", "Command sent. The connection to the clock may drop for a few seconds."));
        };
        Add(toggleAp);
        AddLookingElseLinks((ClockSettingsSection.About, DeviceL("Vedeți adresa IP", "View IP Address")));
    }

    private async Task ShowApCredentialsAsync(string initialSsid, Action<string> saved)
    {
        var root = XamlRoot ?? _panelOwner?.XamlRoot;
        if (root is null || _tileDialog is not null) return;

        var name = new TextBox { Header = DeviceL("Nume rețea (SSID)", "Network name (SSID)"), Text = initialSsid, MaxLength = 32, IsEnabled = false };
        var (passwordView, password) = SecretField("", DeviceL("Lăsați gol pentru a păstra parola curentă", "Leave blank to keep the current password"));
        password.IsEnabled = false;
        var status = new InfoBar { IsOpen = false, IsClosable = false, Severity = InfoBarSeverity.Error };
        var body = new StackPanel { Spacing = 12, MinWidth = 320 };
        var nameCount = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, Opacity = .7, FontSize = 11, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 12, 9), IsHitTestVisible = false };
        var passCount = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, Opacity = .7, FontSize = 11, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 44, 9), IsHitTestVisible = false };
        void UpdateCounts() { nameCount.Text = $"{name.Text.Length} / 32"; passCount.Text = $"{System.Text.Encoding.UTF8.GetByteCount(password.Password)} / 63"; }
        name.TextChanged += (_, _) => UpdateCounts();
        password.PasswordChanged += (_, _) => UpdateCounts();
        UpdateCounts();
        name.Padding = new Thickness(12, 5, 60, 5);
        password.Padding = new Thickness(12, 8, 95, 8);
        var namePanel = new Grid(); namePanel.Children.Add(name); namePanel.Children.Add(nameCount);
        body.Children.Add(namePanel);
        body.Children.Add(new TextBlock { Text = DeviceL("Parolă", "Password") });
        var passPanel = new Grid(); passPanel.Children.Add(passwordView); passPanel.Children.Add(passCount);
        body.Children.Add(passPanel);
        body.Children.Add(status);
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = DialogHeading.Create("\uE701", DeviceL("Configurați datele rețelei AP", "Configure AP credentials")),
            Content = new ScrollViewer { Content = body, MaxHeight = Math.Max(200, root.Size.Height - 260) },
            PrimaryButtonText = DeviceL("Salvați", "Save"),
            CloseButtonText = DeviceL("Anulați", "Cancel"),
            IsPrimaryButtonEnabled = false,
            DefaultButton = ContentDialogButton.Primary,
            RequestedTheme = ActualTheme,
        };
        var saving = false;
        dialog.Closing += (_, args) => { if (saving) args.Cancel = true; };
        dialog.Opened += async (_, _) =>
        {
            try
            {
                var current = await ClockDeviceApi.GetJsonAsync(_device, "/apstate", CancellationToken.None);
                name.Text = current.String("ssid", initialSsid);
                name.IsEnabled = true; password.IsEnabled = true; dialog.IsPrimaryButtonEnabled = true;
            }
            catch (Exception error)
            {
                status.Message = DeviceL("Nu s-au putut încărca datele rețelei AP. Închideți și încercați din nou.",
                    "Could not load AP credentials. Close and try again.") + " " + FriendlyError(error);
                status.IsOpen = true;
            }
        };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral(); args.Cancel = true;
            try
            {
                var ssid = name.Text.Trim();
                if (ssid.Length is < 1 or > 32 || ssid.Any(c => c < 0x20 || c > 0x7e))
                {
                    status.Message = DeviceL("Folosiți 1–32 de caractere ASCII imprimabile, fără emoji.", "Use 1–32 printable ASCII characters, without emoji.");
                    status.IsOpen = true; return;
                }
                var pass = password.Password;
                var bytes = System.Text.Encoding.UTF8.GetByteCount(pass);
                if (bytes != 0 && (bytes < 8 || bytes > 63))
                {
                    status.Message = DeviceL("Parola trebuie să aibă între 8 și 63 de octeți UTF-8.", "The password must be 8–63 UTF-8 bytes.");
                    status.IsOpen = true; return;
                }
                saving = true; dialog.IsPrimaryButtonEnabled = false; status.IsOpen = false;
                if (bytes == 0) await Post(CancellationToken.None, "/apsett", ("ssid", ssid));
                else await Post(CancellationToken.None, "/apsett", ("ssid", ssid), ("pass", pass));
                saved(ssid);
                password.Password = "";
                args.Cancel = false;
                ShowSuccess(DeviceL("Setările Access Point-ului au fost salvate.", "The Access Point settings are saved."));
            }
            catch (Exception error) { status.Message = FriendlyError(error); status.IsOpen = true; }
            finally { saving = false; dialog.IsPrimaryButtonEnabled = true; deferral.Complete(); }
        };
        _tileDialog = dialog;
        try { await dialog.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { }
        finally { password.Password = ""; _tileDialog = null; }
    }

    private async Task ShowWifiConnectionAsync(StackPanel host, bool inAccessPoint, string apSsid, CancellationToken token)
    {
        FrameworkElement card;
        if (inAccessPoint)
        {
            card = SettingsCard("", DeviceL("Access Point pornit", "Access Point on"),
                DeviceL($"Ceasul nu e conectat la o rețea Wi-Fi; face propria rețea, „{apSsid}”.", $"The clock isn't on a Wi-Fi network; it makes its own, \"{apSsid}\"."));
        }
        else
        {
            ClockDeviceState info;
            try
            {
                info = await ClockDeviceApi.GetJsonAsync(_device, "/wifiinfo", token);
            }
            catch when (!token.IsCancellationRequested)
            {
                host.Children.Clear();
                host.Children.Add(SettingsCard("", DeviceL("Detaliile nu sunt disponibile", "Details unavailable"),
                    DeviceL("Ceasul nu a trimis detaliile conexiunii. Firmware-ul poate fi prea vechi.", "The clock didn't send its connection details. Its firmware may be too old.")));
                return;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (token.IsCancellationRequested) return;

            if (!info.Bool("connected"))
            {
                card = SettingsCard("", DeviceL("Neconectat", "Not connected"),
                    DeviceL("Ceasul nu e conectat acum la nicio rețea Wi-Fi.", "The clock isn't connected to a Wi-Fi network right now."));
            }
            else
            {
                var rssi = info.Int("rssi", -100);
                var rows = new List<UIElement>
                {
                    SubRow(DeviceL("Semnal", "Signal"), SignalQuality(rssi), ValueText($"{rssi} dBm")),
                };
                if (info.String("phy").Length > 0)
                {
                    rows.Add(SubRow(DeviceL("Viteză maximă", "Top speed"), $"{info.String("phy")} · {info.Int("bw", 20)} MHz",
                        ValueText($"{info.Int("maxMbps")} Mbit/s")));
                }
                rows.Add(SubRow(DeviceL("Canal", "Channel"), null, ValueText(Str(info.Int("channel")))));
                rows.Add(SubRow(DeviceL("Adresa IP", "IP Address"), null, ValueText(info.String("ip", "-"))));
                rows.Add(SubRow(DeviceL("Router", "Router"), null, ValueText(info.String("gw", "-"))));
                rows.Add(SubRow(DeviceL("MAC-ul rețelei", "Network MAC"), null, ValueText(info.String("bssid", "-"))));
                rows.Add(SubRow(DeviceL("Mască de rețea", "Subnet mask"), null, ValueText(info.String("mask", "-"))));
                rows.Add(SubRow("DNS", null, ValueText(info.String("dns", "-"))));
                rows.Add(SubRow(DeviceL("Adresa MAC a ceasului", "The clock's MAC address"), null, ValueText(info.String("mac", "-"))));
                var details = new StackPanel { Spacing = 4 };
                foreach (var row in rows) details.Children.Add(row);
                card = details;
            }
        }
        host.Children.Clear();
        host.Children.Add(card);
    }

    // The clock scans in the background and answers "still scanning" until it has
    // something, so the list is asked for again a moment later, as the web interface does.
    private void RenderCurrentNetwork(StackPanel host, bool connected, string ssid, int? rssi)
    {
        host.Children.Clear();
        if (connected && !string.IsNullOrEmpty(ssid))
            host.Children.Add(NavCard(SignalGlyph(rssi ?? -55), ssid,
                DeviceL("Conectat", "Connected"), () => _ = ShowWifiInfoDialogAsync(ssid)));
        else host.Children.Add(SettingsCard("", DeviceL("Nicio rețea conectată", "No network connected")));
    }

    private async Task ScanNetworksAsync(StackPanel host, StackPanel currentHost, Button scan, string savedSsid, bool inAccessPoint, CancellationToken token)
    {
        if (!scan.IsEnabled || token.IsCancellationRequested) return;
        scan.IsEnabled = false;
        if (host.Children.Count == 0)
            host.Children.Add(SettingsCard("", DeviceL("Se caută rețele…", "Scanning for networks…"), null,
                new ProgressRing { IsActive = true, Width = 18, Height = 18 }));
        try
        {
            var connection = await TryGetJsonAsync("/wifiinfo", token);
            if (connection is not null)
            {
                inAccessPoint = !connection.Bool("connected");
                savedSsid = inAccessPoint ? "" : connection.String("ssid");
            }
            if (connection is not null && !token.IsCancellationRequested)
                RenderCurrentNetwork(currentHost, !inAccessPoint, savedSsid,
                    connection.Has("rssi") ? connection.Int("rssi") : null);
            ClockDeviceState? result = null;
            for (var attempt = 0; attempt < 12; attempt++)
            {
                result = await ClockDeviceApi.GetJsonAsync(_device, "/scan", token);
                if (!result.Bool("scanning")) break;
                await Task.Delay(800, token);
            }
            if (token.IsCancellationRequested || result is null) return;

            host.Children.Clear();
            if (result.Bool("scanning"))
            {
                host.Children.Add(SettingsCard("", DeviceL("Scanarea durează prea mult", "The scan is taking too long"),
                    DeviceL("Încearcă din nou peste câteva secunde.", "Try again in a few seconds.")));
                return;
            }
            // One row per name: a network with several access points shows its strongest.
            var found = result.Objects("networks")
                .Select(network => new WifiNetwork(network.String("ssid"), network.Int("rssi", -100), network.Bool("secured"), network.String("auth")))
                .Where(network => network.Ssid.Length > 0 && (inAccessPoint || network.Ssid != savedSsid))
                .GroupBy(network => network.Ssid)
                .Select(group => group.MaxBy(network => network.Rssi)!)
                .OrderByDescending(network => !inAccessPoint && network.Ssid == savedSsid)
                .ThenByDescending(network => network.Rssi)
                .ToList();
             if (found.Count == 0)
            {
                host.Children.Add(SettingsCard("", DeviceL("Nicio rețea găsită", "No network found"),
                    DeviceL("Verifică dacă routerul e pornit și aproape, apoi scanează din nou.", "Check that the router is on and nearby, then scan again.")));
                return;
            }
            foreach (var network in found) host.Children.Add(NetworkCard(network, !inAccessPoint && network.Ssid == savedSsid));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested) return;
            host.Children.Clear();
            host.Children.Add(SettingsCard("", DeviceL("Scanarea nu a reușit", "The scan failed"), FriendlyError(error)));
        }
        finally
        {
            if (!token.IsCancellationRequested) scan.IsEnabled = true;
        }
    }

    private FrameworkElement NetworkCard(WifiNetwork network, bool connected)
    {
        var security = network.Secured ? network.Auth : DeviceL("Deschisă", "Open");
        var description = connected ? DeviceL("Conectat · ", "Connected · ") + security : security;
        var lockIcon = network.Secured ? new FontIcon { Glyph = "", FontSize = 14, Opacity = 0.72 } : null;
        if (connected)
            return NavCard(SignalGlyph(network.Rssi), network.Ssid, description,
                () => _ = ShowWifiInfoDialogAsync(network.Ssid));

        var card = NavCard(SignalGlyph(network.Rssi), network.Ssid, description, () => _ = ConnectToNetworkAsync(network.Ssid, network.Secured));
        card.Content = HeaderGrid(SignalGlyph(network.Rssi), network.Ssid, description, lockIcon);
        AutomationProperties.SetName(card, DeviceL("Conectează la ", "Connect to ") + network.Ssid);
        return card;
    }

    private async Task ShowWifiInfoDialogAsync(string ssid)
    {
        var root = XamlRoot ?? _panelOwner?.XamlRoot;
        if (root is null || _tileDialog is not null) return;
        using var cancellation = new CancellationTokenSource();
        var host = new StackPanel { Children = { new ProgressRing { IsActive = true, Width = 28, Height = 28 } } };
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = DialogHeading.Create("\uE701", ssid),
            Content = new ScrollViewer { Width = Math.Clamp(root.Size.Width - 120, 280, 440), Height = 340, Content = host },
            CloseButtonText = DeviceL("Închideți", "Close"),
            RequestedTheme = ThemeSource.ActualTheme,
        };
        _tileDialog = dialog;
        dialog.Opened += async (_, _) => await ShowWifiConnectionAsync(host, false, "", cancellation.Token);
        try { await dialog.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { }
        finally { cancellation.Cancel(); _tileDialog = null; }
    }

    // A null name asks for one, for a network that doesn't show its name.
    private async Task ConnectToNetworkAsync(string? ssid, bool secured)
    {
        if (XamlRoot is null) return;
        var name = new TextBox { Header = DeviceL("Nume rețea (SSID)", "Network name (SSID)"), MaxLength = 32 };
        var password = new PasswordBox { Header = DeviceL("Parola WiFi", "WiFi Password"), PlaceholderText = DeviceL("Introduceți parola", "Enter password"), PasswordRevealMode = PasswordRevealMode.Peek };
        var content = new StackPanel { Spacing = 12, MinWidth = 360 };
        content.Children.Add(new TextBlock
        {
            Text = DeviceL("Ceasul se deconectează de la rețeaua actuală și se conectează la aceasta. Legătura cu aplicația se poate întrerupe, iar adresa IP a ceasului se poate schimba.",
                     "The clock leaves its current network and joins this one. The connection to the app may drop, and the clock's IP address may change."),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8,
        });
        if (ssid is null)
        {
            content.Children.Add(name);
            password.PlaceholderText = DeviceL("Lăsați gol pentru o rețea deschisă", "Leave blank for an open network");
        }
        if (secured) content.Children.Add(password);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            // Named after the network, as the web interface's dialog is.
            Title = DialogHeading.Create("\uE701", ssid ?? DeviceL("Rețea ascunsă", "Hidden Network")),
            Content = content,
            PrimaryButtonText = DeviceL("Conectați", "Connect"),
            CloseButtonText = DeviceL("Anulați", "Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            RequestedTheme = ActualTheme,
        };
        void Validate() => dialog.IsPrimaryButtonEnabled =
            (ssid is not null || name.Text.Trim().Length > 0) && (ssid is null || !secured || password.Password.Length > 0);
        name.TextChanged += (_, _) => Validate();
        password.PasswordChanged += (_, _) => Validate();
        Validate();

        ContentDialogResult answer;
        try
        {
            answer = await dialog.ShowAsync();
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return;
        }
        if (answer != ContentDialogResult.Primary) return;

        var target = ssid ?? name.Text.Trim();
        try
        {
            await Post(CancellationToken.None, "/connect", ("ssid", target), ("pass", password.Password));
            ShowSuccess(DeviceL($"Ceasul se conectează la „{target}”. Dacă adresa lui IP se schimbă, aplicația îl găsește din nou la următoarea scanare.",
                          $"The clock is joining \"{target}\". If its IP address changes, the app finds it again on the next scan."));
        }
        catch (Exception error)
        {
            ShowError(FriendlyError(error));
        }
    }

    private static string SignalGlyph(int rssi) => rssi switch
    {
        >= -55 => "",
        >= -67 => "",
        >= -75 => "",
        _ => "",
    };

    private static string SignalQuality(int rssi) => rssi switch
    {
        >= -55 => L("excelent", "excellent"),
        >= -67 => L("bun", "good"),
        >= -75 => L("acceptabil", "fair"),
        _ => L("slab", "weak"),
    };

    // A section title with a button at its end, such as Scan again.
    private Grid SectionWithAction(string title, Button action)
    {
        var grid = new Grid { Margin = new Thickness(2, BuildTarget.Children.Count == 0 ? 4 : 28, 0, 6), ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(new TextBlock
        {
            Text = title,
            Style = Resource<Style>("BodyStrongTextBlockStyle"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(action, 1);
        grid.Children.Add(action);
        return grid;
    }

    // ------------------------------------------------------------------ account

    private void BuildAccount()
    {
        var config = ConfigStore.Load();

        // The web interface asks for the current password inside each change; here
        // it is typed once, above both.
        AddSection(L("Cont", "Account"));
        var duoSaved = _device?.Kind==DeviceKind.LightDuo ? LightDuoSettings.Find(_device.Id) : null;
        var (currentView, currentPassword) = SecretField(duoSaved is null ? config.ScPass : LightDuoSettings.Unprotect(duoSaved.PasswordEncrypted), L("Parola actuală", "Current password"));
        Add(StackedCard("\uE72E", L("Parola actuală", "Current password"),
            L("Cea cu care intrați acum în interfață. E cerută pentru orice schimbare.",
              "The one you sign in with now. It is needed for any change."), currentView).Card);

        var savedUser = duoSaved?.User ?? config.ScUser;
        var user = new TextBox { Text = savedUser, MaxLength = 32 };
        var userField = SaveFieldCard("\uE77B", L("Schimbați utilizatorul", "Change Username"),
            savedUser.Length > 0 ? savedUser : "-",
            user,
            () => user.Text.Trim() is { Length: > 0 } name && name != savedUser,
            () => UpdateAccountAsync(user.Text.Trim(), currentPassword.Password, ""));
        user.TextChanged += (_, _) => userField.Refresh();
        OnEnter(user, userField.Submit);
        Add(userField.Card);

        var (newView, newPassword) = SecretField("", L("Parolă nouă", "New password"));
        var passwordField = SaveFieldCard("\uE8D7", L("Schimbați parola", "Change Password"),
            L("Parola cu care intrați în interfață", "The password you sign in with"),
            newView,
            () => newPassword.Password.Length > 0,
            async () =>
            {
                if (newPassword.Password.Length < 4)
                {
                    ShowError(L("Parola nouă trebuie să aibă cel puțin 4 caractere.", "The new password needs at least 4 characters."));
                    return;
                }
                await UpdateAccountAsync(savedUser, currentPassword.Password, newPassword.Password);
            });
        newPassword.PasswordChanged += (_, _) => passwordField.Refresh();
        OnEnter(newPassword, passwordField.Submit);
        Add(passwordField.Card);
    }

    // Changes the account on the clock, then in the app, which signs in with what it saved.
    private async Task UpdateAccountAsync(string user, string currentPassword, string newPassword)
    {
        Surface.Status.IsOpen = false;
        try
        {
            await Post(CancellationToken.None, "/updateaccount",
                ("user", user), ("curpass", currentPassword), ("newpass", newPassword));
            if(_device?.Kind==DeviceKind.LightDuo)
            {
                LightDuoSettings.Update(_device.Id,d=>{d.User=user;d.PasswordEncrypted=LightDuoSettings.Protect(newPassword.Length>0?newPassword:currentPassword);});
                AppLog.WriteLightDuo(_device.Id,"[AUTH] "+L("Cont actualizat.","Account updated."));
                Reload(Surface);ShowSuccess(L("Contul a fost actualizat pe Light Duo și în aplicație.","The account is updated on Light Duo and in the app."));return;
            }
            // Changing the password invalidates the firmware's stateless
            // cookies immediately. Stop the sender before it retries with the
            // old password and consumes the clock's limited login attempts.
            DeskClockSession.Stop();
            var nextPassword = newPassword.Length > 0 ? newPassword : currentPassword;
            AppConfig saved;
            try
            {
                saved = ConfigStore.Update(config =>
                {
                    config.ScUser = user;
                    config.ScPass = nextPassword;
                });
            }
            catch
            {
                // The clock has already changed its account. Keep this run
                // usable even if saving the new credentials to disk fails.
                saved = ConfigStore.Load();
                saved.ScUser = user;
                saved.ScPass = nextPassword;
                ClockSession.ClearRefusal();
                ClockDeviceApi.ForgetSession();
                DeskClockSession.Start(saved);
                throw;
            }
            ClockSession.ClearRefusal();
            ClockDeviceApi.ForgetSession();
            DeskClockSession.Start(saved);

            var surface = Surface;
            BuildSection(surface, null);
            ShowStatus(surface.Status, InfoBarSeverity.Success, L("Gata", "Done"),
                L("Contul a fost actualizat pe ceas și în aplicație.", "The account is updated on the clock and in the app."));
        }
        catch (Exception error)
        {
            ShowError(FriendlyError(error));
        }
    }

    // ------------------------------------------------------------------ sign-in details

    // What the app itself needs to reach the clock and sign in to it, apart from
    // the account kept on the clock: one Save at the bottom writes all four and
    // connects with them, rather than each field saving on its own.
    private void BuildCredentials()
    {
        var config = ConfigStore.Load();
        var savedAddress = config.Esp32Ip.Length > 0 ? config.Esp32Ip : _device?.Address ?? "";
        var savedPort = config.Esp32Port is > 0 and <= 65535 ? config.Esp32Port : 80;
        var address = new TextBox { Text = savedAddress, Width = 220, PlaceholderText = "192.168.1.100" };
        var port = new TextBox { Text = Str(savedPort), Width = 100 };
        var user = new TextBox { Text = config.ScUser, Width = 220 };
        var (passwordView, password) = SecretField(config.ScPass, AppStrings.Get("connection.password"));
        passwordView.Width = 260;

        AddSection(AppStrings.Get("clock.addressSection"));
        Add(SettingsCard("\uE968", AppStrings.Get("connection.ip"), AppStrings.Get("clock.ipDescription"), address));
        Add(SettingsCard("\uE71B", AppStrings.Get("connection.port"), AppStrings.Get("clock.portDescription"), port));

        AddSection(AppStrings.Get("clock.accountSection"));
        Add(SettingsCard("\uE77B", AppStrings.Get("connection.user"), AppStrings.Get("clock.userDescription"), user));
        Add(SettingsCard("\uE72E", AppStrings.Get("connection.password"), AppStrings.Get("clock.passwordDescription"), passwordView));

        var save = ActionButton(AppStrings.Get("clock.credentialsSave"), null, accent: true);
        save.HorizontalAlignment = HorizontalAlignment.Right;
        save.Margin = new Thickness(0, 20, 0, 0);
        void Submit() => _ = SaveCredentialsAsync(save, address, port, user, password);
        save.Click += (_, _) => Submit();
        // Enter in any of the four does what the button does.
        foreach (var box in new UIElement[] { address, port, user, passwordView }) OnEnter(box, Submit);
        Add(save);
    }

    private async Task SaveCredentialsAsync(Button save, TextBox address, TextBox port, TextBox user, PasswordBox password)
    {
        Surface.Status.IsOpen = false;
        if (!DeskClockDiscoveryService.TryNormalizeConfiguredAddress(
                address.Text.Trim(),
                int.TryParse(port.Text.Trim(), out var parsed) ? parsed : 80,
                out var endpoint))
        {
            ShowError(AppStrings.Get("clock.invalidAddressMessage"));
            return;
        }
        var name = user.Text.Trim();
        var secret = password.Password;
        if (name.Length == 0 || secret.Length == 0)
        {
            ShowError(AppStrings.Get("clock.signInEmpty"));
            return;
        }

        save.IsEnabled = false;
        try
        {
            // The clock has to accept them before the app starts using them.
            if (!await App.DeviceHub.PairClockAsync(endpoint.Address, endpoint.Port, name, secret, CancellationToken.None))
            {
                ShowError(AppStrings.Get("clock.signInWrong"));
                return;
            }
            ClosePanel();
        }
        catch (Exception error)
        {
            ShowError(FriendlyError(error));
        }
        finally
        {
            save.IsEnabled = true;
        }
    }
}
