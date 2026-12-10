using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;

namespace OctoglowSender;

// The device panels under Configuration - the hardware monitor, power and
// sleep - and backing the clock's settings up to a file and back.
public sealed partial class ClockNativeSettingsPage
{
    // ------------------------------------------------------------------ general management

    // Everything that is about the clock itself rather than about what it shows.
    // Its pages open inside this one, since a panel cannot open over a panel.
    private void BuildGeneralManagement()
    {
        // The web interface lists the hardware monitor first.
        AddSection(L("Dispozitiv", "Device"));
        AddSubPageCard(ClockSettingsSection.Hardware, BuildHardwarePage);
        AddSubPageCard(ClockSettingsSection.Power, BuildPowerPage);

        AddSection(L("Utilizator", "User"));
        AddSubPageCard(ClockSettingsSection.Preferences, BuildPreferences);

        AddSection(L("Backup și restaurare", "Backup and Restore"));
        BuildBackup();

    }

    // ------------------------------------------------------------------ preferences

    private Action? BuildPreferences(ClockDeviceState state)
    {
        AddSection(L("Interfață", "Interface"));
        var highlight = Toggle(state.Bool("liveHl", true));
        highlight.Toggled += (_, _) => QueueSetting("livehl", highlight.IsOn ? "1" : "0");
        Add(SettingsCard("\uE7E6", L("Evidențiați tile-ul activ", "Highlight the Active Tile"),
            L("Colorează în listă tile-ul aflat pe matrice", "Tints the tile that is on the matrix right now"), highlight));

        var grayed = Toggle(state.Bool("showGrayed", true));
        grayed.Toggled += (_, _) =>
        {
            QueueSetting("showgrayed", grayed.IsOn ? "1" : "0");
            ShowStatus(Surface.Status, InfoBarSeverity.Informational, L("Se aplică la următoarea deschidere", "Applies next time you open them"),
                L("Listele deja deschise se schimbă după ce le redeschideți.", "Lists that are already open change once you open them again."));
        };
        Add(SettingsCard("\uE890", L("Afișați conținutul indisponibil", "Show Unavailable Content"),
            L("Arată estompat ce nu se poate folosi acum", "Shows what cannot be used right now, dimmed"), grayed));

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
                QueueSetting("wifiautoretry", retry.IsOn ? "1" : "0"); };
            interval.ValueChanged += (_, args) => { if (!double.IsNaN(args.NewValue) && args.NewValue >= 30 && args.NewValue <= 300)
                QueueSetting("wifiretrysec", Str((int)args.NewValue), 350); };
            Add(SettingsCard("\uE701", L("Reconectare Wi-Fi automată", "Automatically reconnect to Wi-Fi"),
                L("Încearcă din nou rețeaua salvată după deconectare", "Retry the saved network after a disconnect"), retry));
            Add(intervalCard);
        }

        AddSection(L("Ora și data", "Time & Date"));
        var netTime = Toggle(state.Bool("netTimeSync", true));
        netTime.Toggled += (_, _) => QueueSave("nettime", token => Post(token, "/timesett",
            ("netsync", netTime.IsOn ? "1" : "0")), 0);
        // Without the network the clock has no battery behind its time, so
        // setting it by hand is the only way it knows what time it is.
        var clockTime = ValueText("-");
        var date = new CalendarDatePicker { Date = DateTimeOffset.Now, MinWidth = 180 };
        var time = new TimePicker { ClockIdentifier = "24HourClock", Time = DateTime.Now.TimeOfDay, MinWidth = 150 };
        var fromComputer = ActionButton(L("De pe dispozitiv", "From this device"), "\uE977");
        var apply = ActionButton(L("Aplicați", "Apply"), null, accent: true);
        fromComputer.Click += (_, _) =>
        {
            var now = DateTime.Now;
            date.Date = new DateTimeOffset(now);
            time.Time = now.TimeOfDay;
        };

        Add(ToggleGroup("\uE121", L("Preluați ora de pe rețea", "Get Time From Network"),
            L("Ceasul își ia singur ora și data prin internet", "The clock gets the time and date over the internet by itself"), netTime,
            [
                SubRow(L("Ora ceasului", "The clock's time"), null, clockTime),
                SubBlock(L("Setați ora manual", "Set The Time Manually"),
                    L("Ceasul nu are baterie: fără preluarea de pe rețea, ora se pierde la fiecare pornire.",
                      "The clock has no battery: without network time, it loses the time at every start."),
                    Inline(date, time), Inline(fromComputer, apply)),
            ],
            showWhenOn: false));

        // The card says what it does and the page it opens is named for what it
        // holds, as in the web interface.
        BuildAccountPreference();

        // The clock's own time is read again while this page is open, so what is
        // shown is what the clock says rather than what this computer thinks.
        var cancellation = new CancellationTokenSource();
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(2);
        var busy = false;
        async void ReadClockTime()
        {
            if (busy || cancellation.IsCancellationRequested) return;
            busy = true;
            try
            {
                var now = await TryGetJsonAsync("/apstate", cancellation.Token);
                if (now is null || cancellation.IsCancellationRequested) return;
                clockTime.Text = now.Bool("timeValid") &&
                                 DateTime.TryParse(now.String("devTime"), Inv, DateTimeStyles.None, out var at)
                    ? at.ToString(AppStrings.IsEnglish ? "MMM d, yyyy HH:mm:ss" : "dd.MM.yyyy HH:mm:ss",
                        AppStrings.IsEnglish ? Inv : CultureInfo.GetCultureInfo("ro-RO"))
                    : L("Nesetată", "Not set");
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                busy = false;
            }
        }
        apply.Click += async (_, _) =>
        {
            var at = (date.Date?.DateTime.Date ?? DateTime.Now.Date) + time.Time;
            // The pickers only go down to the minute. When what they hold is this
            // computer's current minute - which is what "De pe calculator" puts
            // there - the seconds go along too, so the clock lands on the second.
            var now = DateTime.Now;
            var seconds = at == new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0) ? now.Second : 0;
            await RunActionAsync(apply, token => Post(token, "/timesett",
                    ("y", Str(at.Year)), ("mo", Str(at.Month)), ("d", Str(at.Day)),
                    ("h", Str(at.Hour)), ("mi", Str(at.Minute)), ("s", Str(seconds))),
                L("Ora ceasului a fost pusă.", "The clock's time is set."));
            ReadClockTime();
        };
        timer.Tick += (_, _) => ReadClockTime();
        timer.Start();
        ReadClockTime();
        return () =>
        {
            timer.Stop();
            cancellation.Cancel();
        };
    }

    // Both products use the same cards for their common user settings.
    private void BuildStartupPreference(ClockDeviceState state)
    {
        AddSection(L("La pornire", "On Startup"));
        var startMode = ChoiceBox([("WiFi", "0"), ("Access Point", "1")], Str(state.Int("defaultStartMode",state.Int("startMode"))), 180);
        startMode.SelectionChanged += (_, _) => QueueSetting("startmode", ChoiceValue(startMode));
        Add(SettingsCard("\uE7E8", L("Mod de pornire implicit", "Default Start Mode"),
            DeviceL("Ce pornește ceasul când ia curent", "What the clock starts in when it gets power"), startMode));

    }
    private void BuildAccountPreference()
    {
        AddSection(L("Cont", "Account"));
        var (_, accountDescription) = SectionHeader(ClockSettingsSection.Account);
        Add(NavCard(SectionGlyph(ClockSettingsSection.Account), L("Schimbați datele de autentificare", "Change User Account Login Info"), accountDescription,
            () => OpenSubPage(L("Datele de autentificare", "Login Info"), accountDescription, _ =>
            {
                BuildAccount();
                return null;
            })));

    }

    // ------------------------------------------------------------------ power and sleep

    private Action? BuildPowerPage(ClockDeviceState state)
    {
        AddSection(L("Alimentare", "Power"));
        Add(PowerOptionsCard(state));

        AddSection(L("Somn", "Sleep"));
        var total = Math.Clamp(state.Int("autoSleepSec", 1800), 60, 86400);
        var automatic = Toggle(state.Bool("autoSleep"));
        var hours = TimePart(total / 3600, 24, L("Ore", "Hours"));
        var minutes = TimePart(total / 60 % 60, 59, L("Minute", "Minutes"));
        var seconds = TimePart(total % 60, 59, L("Secunde", "Seconds"));
        void Save()
        {
            static double Part(NumberBox box) => double.IsNaN(box.Value) ? 0 : box.Value;
            var sum = (int)(Part(hours) * 3600 + Part(minutes) * 60 + Part(seconds));
            // The clock takes a minute to a day; the boxes show what it will take.
            var accepted = Math.Clamp(sum, 60, 86400);
            if (accepted != sum)
            {
                WithoutSaving(() =>
                {
                    hours.Value = accepted / 3600;
                    minutes.Value = accepted / 60 % 60;
                    seconds.Value = accepted % 60;
                });
            }
            QueueSave("autosleep", token => Post(token, "/settings",
                ("autosleep", automatic.IsOn ? "1" : "0"), ("autosleepsec", Str(accepted))), 400);
        }
        automatic.Toggled += (_, _) => Save();
        hours.ValueChanged += (_, _) => Save();
        minutes.ValueChanged += (_, _) => Save();
        seconds.ValueChanged += (_, _) => Save();
        Add(ToggleGroup("", L("Somn automat", "Automatic Sleep"),
            DeviceL("Stinge ecranul după o perioadă fără activitate", "Turns the display off after a spell of inactivity"), automatic,
            [
                SubRow(L("Stinge după", "Sleep after"), L("Ore : minute : secunde", "Hours : minutes : seconds"),
                    Inline(hours, Colon(), minutes, Colon(), seconds)),
            ]));
        var note = Secondary(_device?.Kind==DeviceKind.LightDuo ? L("Ieșirile se pot trezi din Connect sau cu o comandă IR de pornire. Telemetria nu anulează somnul manual.","Wake outputs from Connect or with an IR power-on command. Telemetry does not cancel manual sleep.") : L("O notificare de la Octoglow Connect, o piesă redată sau pierderea conexiunii contează ca activitate și trezesc ecranul. La fel și senzorul tactil.", "A notification from Octoglow Connect, a track playing or a dropped connection all count as activity and wake the display. So does the touch sensor."));
        AddDidYouKnow(("\uE708", DeviceL("Ce trezește ecranul", "What wakes the display"), note.Text));
        return null;
    }

    private Button PowerOptionsCard(ClockDeviceState state)
    {
        var title = L("Opțiuni de alimentare", "Power Options");
        var card = CardButton();
        card.Content = HeaderGrid("\uE7E8", title,
            L("Opriți, reporniți sau treceți în somn", "Power off, restart or sleep"),
            new FontIcon { Glyph = "\uE76C", FontSize = 14, Opacity = 0.72 });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, title);
        card.Click += (_, _) => _ = ShowPowerOptionsAsync(state);
        return card;
    }

    private async Task ShowPowerOptionsAsync(ClockDeviceState state)
    {
        var root = XamlRoot ?? _panelOwner?.XamlRoot;
        if (_tileDialog is not null || root is null) return;
        var width = Math.Clamp(root.Size.Width - 120, 280, 680);
        var content = new StackPanel { Spacing = 4 };
        var scroller = new ScrollViewer
        {
            Width = width,
            MaxHeight = DialogBodyHeight(root),
            Content = new StackPanel
            {
                Padding = new Thickness(0, 0, 14, 0),
                Children = { content },
            },
        };
        void Resized(XamlRoot sender, XamlRootChangedEventArgs args) => scroller.MaxHeight = DialogBodyHeight(sender);
        root.Changed += Resized;

        var title = L("Opțiuni de alimentare", "Power Options");
        var header = new Grid { ColumnSpacing = 14, Width = width };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.Children.Add(GlyphIcon("\uE7E8", 24));
        var heading = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        heading.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap });
        heading.Children.Add(Secondary(L("Opriți, reporniți sau treceți în somn", "Power off, restart or sleep")));
        Grid.SetColumn(heading, 1);
        header.Children.Add(heading);

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = header,
            Content = scroller,
            CloseButtonText = L("Anulați", "Cancel"),
            DefaultButton = ContentDialogButton.None,
            RequestedTheme = ActualTheme,
        };
        dialog.Resources["ContentDialogMaxWidth"] = width + 64;

        void CloseDialog() => dialog.Hide();
        content.Children.Add(PowerCard("\uE7E8", L("Opriți", "Power off"),
            _device?.Kind==DeviceKind.LightDuo ? L("Se oprește tot. Reconectează alimentarea pentru a porni Light Duo.","Everything shuts down. Reconnect power to start Light Duo.") : L("Se oprește tot. Țineți apăsat senzorul tactil pentru a porni ceasul înapoi.", "Everything shuts down. Hold the touch sensor to switch the clock back on."),
            "off",
            L("Opriți ceasul?", "Turn the clock off?"),
            _device?.Kind==DeviceKind.LightDuo ? L("Conexiunea se întrerupe. Reconectează alimentarea pentru a porni Light Duo.","The connection will close. Reconnect power to start Light Duo.") : L("Se oprește tot și aplicația pierde legătura cu el. Îl porniți înapoi ținând apăsat senzorul tactil.",
              "Everything turns off and the app loses its connection. Hold the touch sensor to turn it back on."),
            L("Opriți", "Power off"),
            _device?.Kind==DeviceKind.LightDuo ? L("Light Duo s-a oprit. Reconectează alimentarea pentru a-l porni.","Light Duo is off. Reconnect power to start it.") : L("Ceasul s-a oprit. Țineți apăsat senzorul tactil pentru a-l porni.", "The clock is off. Hold the touch sensor to switch it on."),
            CloseDialog));
        content.Children.Add(PowerCard("\uE777", L("Reporniți", "Restart"),
            L("Ceasul repornește singur în câteva secunde.", "The clock comes back on its own in a few seconds."),
            "reboot",
            L("Reporniți ceasul?", "Restart the clock?"),
            L("Legătura cu ceasul se întrerupe câteva secunde.", "The connection to the clock drops for a few seconds."),
            L("Reporniți", "Restart"),
            L("Ceasul repornește. Reîncărcați pagina în câteva secunde.", "The clock is restarting. Reload the page in a few seconds."),
            CloseDialog));

        var sleeping = state.Bool("sleeping");
        content.Children.Add(PowerCard("\uE708",
            sleeping ? L("Treziți ecranul", "Wake the screen") : L("Somn", "Sleep"),
            _device?.Kind==DeviceKind.LightDuo ? (sleeping ? L("Aprinde din nou ieșirile LED.","Wake the LED outputs.") : L("Stinge ieșirile. Le poți trezi din Connect sau cu o comandă IR de pornire.","Turn outputs off. Wake them from Connect or with an IR power-on command.")) : sleeping ? L("Ecranul e stins acum. Se trezește și la atingere sau la o notificare.", "The display is off right now. A touch or a notification also brings it back.")
                     : L("Ecranul se stinge. Se trezește la atingere sau la o notificare.", "The display goes dark. A touch or a notification brings it back."),
            sleeping ? "wake" : "sleep",
            null, null, "",
            sleeping ? L("Ecranul s-a aprins.", "The screen is on.") : L("Ecranul s-a stins.", "The screen is out."),
            CloseDialog));

        _tileDialog = dialog;
        try
        {
            await dialog.ShowAsync();
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // WinUI allows only one ContentDialog at a time.
        }
        finally
        {
            root.Changed -= Resized;
            _tileDialog = null;
        }
    }

    // One tap does what the title says, so the verb is written there rather than
    // a second time on the right; it comes back on the button of the question
    // asked before something that can't be taken back.
    private Button PowerCard(string glyph, string title, string description, string action,
        string? confirmTitle, string? confirmMessage, string confirmAction, string done,
        Action? beforeAction = null)
    {
        var card = ActionCard(glyph, AdaptDuoText(title), AdaptDuoText(description), "", null).Card;
        card.Click += async (_, _) =>
        {
            if (beforeAction is not null)
            {
                beforeAction();
                await Task.Delay(100);
            }
            if (confirmTitle is not null && !await ConfirmAsync(AdaptDuoText(confirmTitle), AdaptDuoText(confirmMessage ?? ""), confirmAction)) return;
            await RunActionAsync(card, token => Post(token, "/power", ("action", action)), done);
        };
        return card;
    }

    private static NumberBox TimePart(int value, int maximum, string name)
    {
        var box = new NumberBox { Minimum = 0, Maximum = maximum, Value = value, Width = 64, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, name);
        ToolTipService.SetToolTip(box, name);
        return box;
    }

    private static TextBlock Colon() => new() { Text = ":", Opacity = 0.72, VerticalAlignment = VerticalAlignment.Center };

    // ------------------------------------------------------------------ hardware monitor

    private sealed record Usage(Border Card, TextBlock Value, ProgressBar Bar);

    private Action? BuildHardwarePage(ClockDeviceState state)
    {
        var fahrenheit = state.Int("tempunit") == 1;

        AddSection(DeviceL("Stare hardware", "Hardware Status"));
        var ram = UsageCard("", "RAM", DeviceL("Memoria de lucru folosită.", "Working memory in use."));
        var psram = UsageCard("", "PSRAM", DeviceL("Memoria suplimentară a plăcii.", "The board's extra memory."));
        var flash = UsageCard("", "Firmware", DeviceL("Cât din partiția aplicației ocupă firmware-ul.", "How much of the app partition the firmware takes."));
        var temperature = UsageCard("", DeviceL("Temperatura cipului", "Chip temperature"), DeviceL("Temperatura internă raportată de cip.", "Internal temperature reported by the chip."));
        var nvs = UsageCard("\uEDA2", DeviceL("NVS liber", "Free NVS"), DeviceL("Spațiul disponibil pentru setările ceasului.", "Space available for the clock's settings."));
        nvs.Card.Visibility = Visibility.Collapsed;
        // Only boards that have them: until the first reading says so, they stay out.
        psram.Card.Visibility = Visibility.Collapsed;
        temperature.Card.Visibility = Visibility.Collapsed;

        AddSection(DeviceL("Detalii memorie", "Memory Details"));
        var ramFree = ValueCard("", DeviceL("RAM liber", "Free RAM"), null);
        var largestBlock = ValueCard("", DeviceL("Cel mai mare bloc alocabil", "Largest allocatable block"), null);
        var lowestFree = ValueCard("", DeviceL("Minim liber atins", "Lowest free reached"), null);
        var firmwareFree = ValueCard("", DeviceL("Spațiu firmware liber", "Free firmware space"), null);
        var settingsFree = ValueCard("", DeviceL("Spațiu pentru setări", "Settings storage"),
            DeviceL("Intrări NVS libere din total.", "Free NVS entries out of total."));
        var systemNvs = ValueText("–");
        var systemNvsCard = SettingsCard("\uEDA2", DeviceL("NVS sistem", "System NVS"),
            DeviceL("Spațiu pentru rețea și cont.", "Space for the network and account."), systemNvs);
        systemNvsCard.Visibility = Visibility.Collapsed;
        Add(systemNvsCard);

        AddSection((_device?.Kind == DeviceKind.LightDuo ? L("Activitate hardware", "Hardware activity") : L("Fluiditate afișaj", "Display Smoothness")));
        var reset = ActionCard("\uE9D9", DeviceL("Resetați recordurile", "Reset the peaks"),
            DeviceL("Începe din nou măsurarea celor mai lungi pauze.", "Starts measuring the longest pauses again."),
            "", null).Card;
        Add(reset);
        var loops = ValueCard("", DeviceL("Bucle pe secundă", "Loops per second"), (_device?.Kind == DeviceKind.LightDuo ? L("Buclele de control pe secundă", "Main control loop iterations per second") : L("Cât de des se redesenează matricea", "How often the matrix is redrawn")));
        var longestPause = ValueCard("", DeviceL("Cea mai lungă pauză", "Longest pause"), DeviceL("În ultima secundă", "In the last second"));
        var peakPause = ValueCard("", DeviceL("Record de la resetare", "Record since reset"), DeviceL("Cea mai lungă pauză înregistrată", "The longest pause recorded"));
        var slowestRequest = ValueCard("", DeviceL("Cea mai lentă cerere", "Slowest request"), null);
        var pageSend = ValueCard("", DeviceL("Trimiterea interfeței", "Serving the interface"),
            (_device?.Kind == DeviceKind.LightDuo ? L("Durata de servire a interfeței web", "Time spent serving the web interface") : L("Cât ține matricea ocupată o încărcare de pagină.", "How long a page load keeps the matrix busy.")));

        AddSection(DeviceL("Sistem", "System"));
        var chip = ValueCard("", DeviceL("Cip", "Chip"), null);
        var frequency = ValueCard("", DeviceL("Frecvență CPU", "CPU Frequency"), null);
        var cores = ValueCard("", DeviceL("Nuclee", "Cores"), null);
        var flashSize = ValueCard("", DeviceL("Memorie flash", "Flash Memory"), null);

        void Update(ClockDeviceState hardware)
        {
            var heapSize = hardware.Double("heapSize");
            var heapFree = hardware.Double("heapFree");
            SetUsage(ram, heapSize - heapFree, heapSize);
            var psramSize = hardware.Double("psramSize");
            psram.Card.Visibility = psramSize > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (psramSize > 0) SetUsage(psram, psramSize - hardware.Double("psramFree"), psramSize);
            var sketch = hardware.Double("sketchSize");
            var sketchFree = hardware.Double("sketchFree");
            SetUsage(flash, sketch, sketch + sketchFree);
            var hasTemperature = hardware.Bool("hasTemp");
            temperature.Card.Visibility = hasTemperature ? Visibility.Visible : Visibility.Collapsed;
            if (hasTemperature)
            {
                var celsius = hardware.Double("tempC");
                temperature.Bar.Value = Math.Clamp(celsius, 0, 100);
                temperature.Value.Text = fahrenheit ? $"{Math.Round(celsius * 9 / 5 + 32)} °F" : $"{Math.Round(celsius)} °C";
            }

            ramFree.Text = Bytes(heapFree);
            largestBlock.Text = Bytes(hardware.Double("heapMaxAlloc"));
            lowestFree.Text = Bytes(hardware.Double("heapMinFree"));
            firmwareFree.Text = Bytes(sketchFree);
            var freeEntries = hardware.Int("nvsFreeEntries"); var totalEntries = hardware.Int("nvsTotalEntries");
            nvs.Card.Visibility = totalEntries > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (totalEntries > 0)
            {
                nvs.Bar.Value = Math.Clamp(100.0 * freeEntries / totalEntries, 0, 100);
                nvs.Value.Text = $"{Math.Round(nvs.Bar.Value)}% · {freeEntries:N0} / {totalEntries:N0} " + DeviceL("intrări", "entries");
            }
            settingsFree.Text = totalEntries > 0
                ? $"{Math.Round(100.0 * freeEntries / totalEntries)}% · {freeEntries:N0} / {totalEntries:N0} " + DeviceL("intrări", "entries") : "–";
            var systemFree = hardware.Int("systemNvsFreeEntries"); var systemTotal = hardware.Int("systemNvsTotalEntries");
            systemNvsCard.Visibility = systemTotal > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (systemTotal > 0) systemNvs.Text = $"{Math.Round(100.0 * systemFree / systemTotal)}% · {systemFree:N0} / {systemTotal:N0} " + DeviceL("intrări", "entries");

            loops.Text = hardware.Int("loopsPerSec").ToString("N0", CultureInfo.CurrentCulture);
            longestPause.Text = Microseconds(hardware.Double("loopMaxUs"));
            peakPause.Text = Microseconds(hardware.Double("loopMaxUsEver"));
            var uri = hardware.String("httpMaxUri");
            slowestRequest.Text = uri.Length > 0 ? $"{Microseconds(hardware.Double("httpMaxUs"))} · {uri}" : DeviceL("Nicio cerere încă", "No request yet");
            pageSend.Text = Microseconds(hardware.Double("pageUs"));

            chip.Text = hardware.String("chip", "-");
            frequency.Text = $"{hardware.Int("cpuFreqMhz")} MHz";
            cores.Text = Str(hardware.Int("cores"));
            flashSize.Text = Bytes(hardware.Double("flashSize"));
        }

        // Every second and a half, as the web interface polls it, and only while the page is open.
        var cancellation = new CancellationTokenSource();
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(1500);
        var busy = false;
        async void Tick()
        {
            if (busy || cancellation.IsCancellationRequested) return;
            busy = true;
            try
            {
                if (await TryGetJsonAsync("/hwstate", cancellation.Token) is { } hardware && !cancellation.IsCancellationRequested)
                    Update(hardware);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                busy = false;
            }
        }
        reset.Click += async (_, _) =>
        {
            await RunActionAsync(reset, token => Post(token, "/hwreset"), DeviceL("Recordurile au fost resetate.", "The peaks were reset."));
            Tick();
        };
        timer.Tick += (_, _) => Tick();
        timer.Start();
        Tick();
        return () =>
        {
            timer.Stop();
            cancellation.Cancel();
        };
    }

    private Usage UsageCard(string glyph, string title, string description)
    {
        var value = ValueText("-");
        value.MinWidth = 150;
        var bar = new ProgressBar { Width = 160, Maximum = 100, VerticalAlignment = VerticalAlignment.Center };
        var card = SettingsCard(glyph, title, description,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Children = { value, bar } });
        Add(card);
        return new Usage(card, value, bar);
    }

    private TextBlock ValueCard(string glyph, string title, string? description)
    {
        var value = ValueText("-");
        Add(SettingsCard(glyph, title, description, value));
        return value;
    }

    private static void SetUsage(Usage usage, double used, double total)
    {
        var percent = total > 0 ? 100 * used / total : 0;
        usage.Bar.Value = Math.Clamp(percent, 0, 100);
        usage.Value.Text = $"{Math.Round(percent)}% · {Bytes(used)} / {Bytes(total)}";
    }

    private static string Bytes(double value) => value switch
    {
        >= 1048576 => (value / 1048576).ToString(value >= 10485760 ? "0" : "0.#", CultureInfo.CurrentCulture) + " MB",
        >= 1024 => (value / 1024).ToString(value >= 10240 ? "0" : "0.#", CultureInfo.CurrentCulture) + " KB",
        _ => $"{Math.Round(value)} B",
    };

    // These span three orders of magnitude between a healthy loop and a stall
    // you can see on the matrix, so each gets the unit that reads best.
    private static string Microseconds(double value) => value switch
    {
        < 1000 => $"{Math.Round(value)} µs",
        < 1e6 => (value / 1000).ToString(value < 1e4 ? "0.0" : "0", CultureInfo.CurrentCulture) + " ms",
        _ => (value / 1e6).ToString("0.00", CultureInfo.CurrentCulture) + " s",
    };

    // ------------------------------------------------------------------ backup and restore

    // The parts a backup can hold, as the web interface names them. The clock
    // writes the file itself (GET /backup), with every setting it keeps in the
    // parts asked for. Personalisation is ticked to begin with; the connection
    // and the user carry passwords, so they go in only when asked for.
    private (string Key, string Glyph, string Title, string Description, bool Ticked)[] BackupParts() =>
    [
        ("custom", "\uE790", L("Personalizare", "Personalization"),
            _device?.Kind == DeviceKind.LightDuo ? L("Benzi LED, culori, sunete, IR, limbă, temă și preferințe", "LED strips, colors, sounds, IR, language, theme and preferences") :
            L("Tile-uri, API-uri, fonturi, iconițe, sunete, senzor tactil, limbă, temă și preferințe",
              "Tiles, API keys, fonts, icons, sounds, touch sensor, language, theme and preferences"), true),
        ("conn", "\uE701", L("Conexiune", "Connection"),
            L("Rețeaua Wi-Fi și Access Point, cu parolele lor", "The Wi-Fi network and the Access Point, with their passwords"), false),
        ("users", "\uE77B", L("Utilizator", "User"),
            L("Numele de utilizator și parola interfeței web", "The web interface's user name and password"), false),
    ];

    // Three things to do, one after another, under whatever heading the page
    // that shows them puts above.
    private void BuildBackup()
    {
        var export = ActionCard("\uE896", L("Exportați setările curente", "Export Current Settings"),
            L("Salvați o copie a setărilor ceasului", "Save a copy of the clock settings"),
            "", null).Card;
        export.Click += async (_, _) => await ExportBackupAsync(export);
        Add(export);

        var restore = ActionCard("\uE898", L("Încărcați un backup", "Upload a Backup"),
            L("Reveniți la setările salvate într-un backup", "Restore settings from a backup"),
            "", null).Card;
        restore.Click += async (_, _) => await RestoreBackupAsync(restore);
        Add(restore);

        var factory = ActionCard("\uE777", L("Resetați la setările din fabrică", "Reset to Factory Settings"),
            L("Reveniți la setările implicite din fabrică", "Restore the factory default settings"),
            "", null).Card;
        factory.Click += async (_, _) =>
        {
            if (!await ConfirmAsync(L("Resetați ceasul la setările din fabrică?", "Reset the clock to factory settings?"),
                    L("Se șterg toate setările, rețeaua Wi-Fi salvată și contul de acces. Ceasul repornește în modul Access Point și trebuie configurat de la zero. Nu se poate anula.",
                      "Every setting, the saved Wi-Fi network and the sign-in account are erased. The clock restarts in Access Point mode and has to be set up from scratch. This can't be undone."),
                    L("Resetați", "Reset")))
                return;
            await RunActionAsync(factory, token => Post(token, "/factoryreset"),
                L("Setările au fost șterse. Ceasul repornește în modul Access Point.", "The settings are erased. The clock is restarting in Access Point mode."));
        };
        Add(factory);
    }

    private async Task ExportBackupAsync(Button button)
    {
        Surface.Status.IsOpen = false;
        var selection = await ChooseBackupPartsAsync();
        if (selection is null) return;
        var (parts, omitSecrets) = selection.Value;
        if (omitSecrets && !await SupportsRedactedBackupAsync()) return;
        button.IsEnabled = false;
        try
        {
            string text;
            try
            {
                text = await ClockDeviceApi.GetTextAsync(_device, "/backup?" + string.Join("&", parts.Select(part => part + "=1")), CancellationToken.None);
            }
            catch (HttpRequestException error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                ShowError(L("Firmware-ul ceasului este mai vechi și nu poate exporta toate setările. Actualizați-l din Despre.",
                            "The clock's firmware is older and can't export every setting. Update it from About."));
                return;
            }
            var file = JsonNode.Parse(text) as JsonObject
                       ?? throw new InvalidOperationException(L("Ceasul a trimis un backup pe care aplicația nu-l poate citi.", "The clock sent a backup this app can't read."));
            if (file["complete"]?.GetValue<bool>() == false)
                throw new InvalidOperationException(L("Backup-ul este incomplet: unele date nu au putut fi citite de pe ceas.",
                    "The backup is incomplete because some clock data could not be read."));
            if (omitSecrets && file["nvs"] is JsonObject namespaces)
            {
                namespaces.Remove("wifi"); namespaces.Remove("apcfg"); namespaces.Remove("auth");
                if (namespaces["settings"] is JsonObject settings)
                {
                    settings.Remove("wxApiKey");
                    settings.Remove("socK0");
                }
            }
            // The date goes in next to the version, where someone opening the file looks.
            var backup = new JsonObject
            {
                ["device"] = file["device"]?.DeepClone(),
                ["backupFormat"] = file["backupFormat"]?.DeepClone(),
                ["firmwareVersion"] = file["firmwareVersion"]?.DeepClone(),
                ["settingsSource"] = file["settingsSource"]?.DeepClone(),
                ["omitSecrets"] = omitSecrets,
                ["exportedAt"] = DateTime.UtcNow.ToString("o", Inv),
                ["parts"] = file["parts"]?.DeepClone(),
                ["nvs"] = file["nvs"]?.DeepClone(),
            };

            var picker = new FileSavePicker { SuggestedFileName = $"clock-backup-{DateTime.Now.ToString("yyyy-MM-dd", Inv)}" };
            picker.FileTypeChoices.Add(L("Backup Octoglow", "Octoglow backup"), new List<string> { ".json" });
            InitializePicker(picker);
            var target = await picker.PickSaveFileAsync();
            if (target is null) return;
            await File.WriteAllTextAsync(target.Path, BackupText(backup));
            if (file["settingsSource"]?.GetValue<string>() == "live")
                ShowError(L("Backup-ul a fost salvat din memoria curentă, dar salvarea permanentă nu este confirmată.",
                            "The backup was saved from current memory, but permanent storage has not been confirmed."));
            else ShowSuccess(L("Setările au fost salvate în ", "Settings saved to ") + target.Name);
        }
        catch (Exception error)
        {
            ShowError(FriendlyError(error));
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    // Laid out as the web interface writes it: indented, one setting to a line.
    private static string BackupText(JsonObject backup) =>
        System.Text.RegularExpressions.Regex.Replace(
            backup.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
            "\\[\\r?\\n\\s+(\"[a-z0-9]+\"),\\r?\\n\\s+([^\\r\\n]+)\\r?\\n\\s+\\]", "[$1, $2]");

    private async Task<bool> SupportsRedactedBackupAsync()
    {
        try
        {
            var text = await ClockDeviceApi.GetTextAsync(_device, "/backupcapabilities", CancellationToken.None);
            if (JsonNode.Parse(text)?["redactedRestore"]?.GetValue<bool>() == true) return true;
        }
        catch (HttpRequestException error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            ShowError(L("Actualizați firmware-ul pentru backup-uri fără date secrete.", "Update the firmware to use backups without secrets."));
            return false;
        }
        catch (Exception error)
        {
            ShowError(L("Nu s-a putut verifica compatibilitatea backupului. Verificați conexiunea și încercați din nou.",
                "Could not check backup compatibility. Check the connection and try again.") + " " + FriendlyError(error));
            return false;
        }
        ShowError(L("Firmware-ul nu acceptă backup-uri fără date secrete.", "The firmware does not support backups without secrets."));
        return false;
    }

    // Which parts go in the file, or null when the dialog is cancelled.
    private async Task<(List<string> Parts, bool OmitSecrets)?> ChooseBackupPartsAsync()
    {
        var root = XamlRoot ?? _panelOwner?.XamlRoot;
        if (root is null) return null;
        var boxes = new List<(string Key, CheckBox Box)>();
        var rows = new StackPanel { Spacing = 4 };
        foreach (var part in BackupParts())
        {
            var box = new CheckBox { IsChecked = part.Ticked, MinWidth = 0, Padding = new Thickness(0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, part.Title);
            boxes.Add((part.Key, box));
            rows.Children.Add(SettingsCard(part.Glyph, part.Title, part.Description, box));
        }
        var omit = new CheckBox { Content = L("Backup fără date secrete", "Backup without secrets"), Margin = new Thickness(0, 10, 0, 0) };
        rows.Children.Add(omit);
        rows.Children.Add(new TextBlock { Text = _device?.Kind == DeviceKind.LightDuo ? L("Exclude conexiunea și contul. La restaurare le păstrează pe cele existente pe Light Duo.", "Excludes the network and account. Restoring keeps those already on Light Duo.") : L("Exclude cheile API, parolele Wi-Fi și contul. La restaurare păstrează cheile existente pe ceas.",
            "Excludes API keys, Wi-Fi passwords and the account. Restoring keeps the clock's existing keys."), TextWrapping = TextWrapping.Wrap });
        rows.Children.Add(new TextBlock { Text = L("Backup-ul poate conține chei API, parole și date de autentificare. Păstrați-l într-un loc sigur.",
            "A backup can contain API keys, passwords and sign-in data. Keep it somewhere safe."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = DialogHeading.Create("\uE8B5", L("Exportați setările curente", "Export Current Settings")),
            Content = rows,
            PrimaryButtonText = L("Exportați", "Export"),
            CloseButtonText = L("Anulați", "Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            RequestedTheme = ThemeSource.ActualTheme,
        };
        void Refresh()
        {
            bool redacted = omit.IsChecked == true;
            foreach (var entry in boxes) entry.Box.IsEnabled = !redacted || entry.Key == "custom";
            dialog.IsPrimaryButtonEnabled = boxes.Any(entry => entry.Box.IsChecked == true && (!redacted || entry.Key == "custom"));
        }
        omit.Checked += (_, _) => Refresh();
        omit.Unchecked += (_, _) => Refresh();
        foreach (var (_, box) in boxes)
        {
            box.Checked += (_, _) => Refresh();
            box.Unchecked += (_, _) => Refresh();
        }
        Refresh();
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return null;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return null;
        }
        bool omitSecrets = omit.IsChecked == true;
        return (boxes.Where(entry => entry.Box.IsChecked == true && (!omitSecrets || entry.Key == "custom")).Select(entry => entry.Key).ToList(), omitSecrets);
    }

    private async Task RestoreBackupAsync(Button button)
    {
        Surface.Status.IsOpen = false;
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".json");
            InitializePicker(picker);
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;

            JsonObject? backup;
            try
            {
                backup = JsonNode.Parse(await File.ReadAllTextAsync(file.Path)) as JsonObject;
            }
            catch (JsonException)
            {
                ShowError(L("Fișierul nu este un JSON valid.", "The file isn't valid JSON."));
                return;
            }
            if (backup is null || !(backup["device"] is JsonValue deviceValue && deviceValue.TryGetValue<string>(out var device) && device == "Octoglow"))
            {
                ShowError(L("Acest fișier nu este un backup Octoglow.", "This file isn't an Octoglow backup."));
                return;
            }
            if (backup["complete"] is JsonValue complete && complete.TryGetValue<bool>(out var isComplete) && !isComplete)
            {
                ShowError(L("Fișierul de backup este incomplet.", "The backup file is incomplete."));
                return;
            }
            if (backup["omitSecrets"] is JsonValue redacted && redacted.TryGetValue<bool>(out var isRedacted) && isRedacted &&
                !await SupportsRedactedBackupAsync()) return;
            var version = backup["firmwareVersion"] is JsonValue versionValue && versionValue.TryGetValue<string>(out var versionText) ? versionText : "?";

            // Format 2 is the clock's own file and goes back whole; format 1 is
            // the /state copy older versions exported, which the clock still takes.
            string body;
            string message;
            if (backup["nvs"] is JsonObject nvs)
            {
                var names = new List<string>();
                if (nvs.ContainsKey("settings")) names.Add(L("Personalizare", "Personalization"));
                if (nvs.ContainsKey("wifi") || nvs.ContainsKey("apcfg")) names.Add(L("Conexiune", "Connection"));
                if (nvs.ContainsKey("auth")) names.Add(L("Utilizator", "User"));
                if (names.Count == 0)
                {
                    ShowError(L("Fișierul de backup nu conține setări.", "The backup file has no settings in it."));
                    return;
                }
                body = new JsonObject { ["backupFormat"] = 2, ["omitSecrets"] = backup["omitSecrets"]?.DeepClone(), ["nvs"] = nvs.DeepClone() }.ToJsonString();
                message = L($"Se aplică {string.Join(", ", names)} din {file.Name} (firmware {version}). Ceasul repornește după aceea.",
                            $"{string.Join(", ", names)} from {file.Name} (firmware {version}) will be applied. The clock restarts afterwards.");
                if (nvs.ContainsKey("wifi"))
                    message += L(" Se conectează apoi la rețeaua Wi-Fi din backup.", " It then joins the Wi-Fi network in the backup.");
                if (nvs.ContainsKey("auth"))
                    message += L(" Vă autentificați apoi cu utilizatorul și parola din backup.", " You then sign in with the user name and password in the backup.");
            }
            else if (backup["settings"] is JsonObject settings && settings.Count > 0)
            {
                body = settings.ToJsonString();
                message = L($"Setările ceasului sunt înlocuite cu cele din {file.Name} (firmware {version}). Ceasul repornește după aceea.",
                            $"The clock's settings are replaced with the ones in {file.Name} (firmware {version}). The clock restarts afterwards.");
            }
            else
            {
                ShowError(L("Fișierul de backup nu conține setări.", "The backup file has no settings in it."));
                return;
            }

            if (!await ConfirmAsync(L("Aplici acest backup?", "Apply this backup?"), message, L("Aplicați", "Apply")))
                return;

            await RunActionAsync(button, token => ClockDeviceApi.PostJsonAsync(_device, "/restorebackup", body, token),
                L("Backup-ul a fost aplicat. Ceasul repornește; reîncarcă pagina în câteva secunde.", "The backup was applied. The clock is restarting; refresh the page in a few seconds."));
        }
        catch (Exception error)
        {
            ShowError(FriendlyError(error));
        }
    }

    private static void InitializePicker(object picker)
    {
        if (App.MainWindow is not null)
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
    }
}
