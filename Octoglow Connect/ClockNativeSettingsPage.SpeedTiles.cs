using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace OctoglowSender;

// The speed tiles' own settings - Euro Truck Simulator 2's, BeamNG.drive's,
// Assetto Corsa's and the three NFS games', each apart - as the web interface has them behind the tile's
// gear: the unit, the plain number or one of the gauges, and where a gauge's
// scale ends. All of it is kept on the clock, which keeps the speed in km/h and
// only converts to draw it, so a change shows at once - in the Preview under
// them too. What the app itself does with the games is on their Integrations
// pages.
public sealed partial class ClockNativeSettingsPage
{
    private void BuildSpeedTileContent(ClockDeviceState state, string tile)
    {
        var mphKey = tile + "Mph";
        var gaugeKey = tile + "Gauge";
        var fullKey = tile + "GaugeFull";
        var mph = state.Bool(mphKey);

        AddSection(L("Afișare viteză", "Speed display"));
        var unit = ChoiceBox([("KM/H", "0"), ("MPH", "1")], mph ? "1" : "0", 140);
        Add(SettingsCard("", L("Unitate de viteză", "Speed unit"),
            L("Cum afișează ceasul viteza.", "How the clock shows the speed."), unit));

        // A clock whose firmware predates the gauges has only the unit.
        if (!state.Has(gaugeKey))
        {
            unit.SelectionChanged += (_, _) => QueueSave("speedunit:" + mphKey,
                token => Post(token, "/speedunit", (mphKey, ChoiceValue(unit))), 0);
            return;
        }

        var style = ChoiceBox(
            [
                (L("Implicit", "Default"), "0"),
                ("Arc", "1"),
                (L("Cadran", "Dial"), "2"),
                (L("Bară", "Bar"), "3"),
            ],
            Str(state.Int(gaugeKey)), 180);
        Add(SettingsCard("", L("Stil afișaj", "Display style"),
            L("Numărul simplu sau un gauge. Cifrele gauge-urilor au fonturile lor; fontul tile-ului se folosește la stilul Implicit.",
              "The plain number or a gauge. The gauges draw their own digits; the tile's font is used by the Default style."), style));

        // Where the clock starts each tile's scale (Octoglow.ino, *_GAUGE_FULL_DEFAULT).
        var defaultFull = tile switch { "beamng" => 250, "assetto" or "nfsu2" or "nfsmw" or "nfsc" => 300, _ => 130 };
        var full = new NumberBox
        {
            Minimum = SpeedGauge.FullMinimum,
            Maximum = SpeedGauge.FullMaximum,
            SmallChange = 10,
            LargeChange = 50,
            Value = state.Int(fullKey, defaultFull),
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            Width = 120,
        };
        AutomationProperties.SetName(full, L("Capătul scalei în km/h", "End of the scale in km/h"));
        var scaleValues = new Dictionary<string, int>();
        var scaleSettings = new Button { Content = new FontIcon { Glyph = "\uE713" } };
        AutomationProperties.SetName(scaleSettings, L("Setări scale pentru jocuri", "Game scale settings"));
        scaleSettings.Click += (_, _) => { _tileSubDialogRequest = () => ShowGaugeScalesAsync(state, full, scaleValues); _tileDialog?.Hide(); };
        var fullCard = SettingsCard("", L("Capătul scalei", "End of the scale"),
            L("Viteza la care gauge-ul se umple, în km/h, în oricare unitate.", "The speed at which the gauge is full, in km/h, whichever the unit."),
            state.Bool("gaugeMerged") && tile == "ets2" ? Inline(full, new TextBlock { Text = "km/h", Opacity = 0.72, VerticalAlignment = VerticalAlignment.Center }, scaleSettings) : Inline(full, new TextBlock { Text = "km/h", Opacity = 0.72, VerticalAlignment = VerticalAlignment.Center }));
        Add(fullCard);
        var gaugeHint = SuggestionBox(L("De reținut", "Heads up"), "\uE946",
            [SuggestionInfoRow("\uE7BA", L("Viteza în MPH", "Speed in MPH"),
              L("La 100 MPH sau mai mult, textul poate fi adaptat pentru a încăpea; unele stiluri nu afișează unitatea MPH.",
                "At 100 MPH or higher, text may be adjusted to fit; some styles omit the MPH unit."))]);
        Add(gaugeHint);

        // Show the heads-up only for MPH gauges.
        void ShowGaugeParts(bool animate = true) { SetExpanded(fullCard, ChoiceValue(style) != "0", animate); SetExpanded(gaugeHint, ChoiceValue(style) != "0" && ChoiceValue(unit) == "1", animate); }

        unit.SelectionChanged += (_, _) =>
        {
            QueueSave("speedunit:" + mphKey, token => Post(token, "/speedunit", (mphKey, ChoiceValue(unit))), 0);
            ShowGaugeParts();
        };
        style.SelectionChanged += (_, _) =>
        {
            QueueSave("speedunit:" + gaugeKey, token => Post(token, "/speedunit", (gaugeKey, ChoiceValue(style))), 0);
            ShowGaugeParts();
        };
        full.ValueChanged += (_, args) =>
        {
            if (double.IsNaN(args.NewValue))
            {
                full.Value = state.Int(fullKey, defaultFull);
                return;
            }
            var value = Math.Clamp((int)Math.Round(args.NewValue), SpeedGauge.FullMinimum, SpeedGauge.FullMaximum);
            QueueSave("speedunit:" + fullKey, token => Post(token, "/speedunit", (fullKey, Str(value))), 450);
        };
        ShowGaugeParts(false);

        if (tile == "beamng")
        {
            var note = Secondary(L("Adresa și portul OutGauge se setează în Integrări.",
                                   "The OutGauge address and port are set in Integrations."));
            note.Margin = new Thickness(4, 8, 4, 0);
            Add(note);
        }
    }

    private async Task ShowGaugeScalesAsync(ClockDeviceState state, NumberBox main, Dictionary<string, int> values)
    {
        if (XamlRoot is null) return;
        var rows = new StackPanel { Spacing = 6, Width = 480 };
        foreach (var item in new[] { ("ets2", "Euro Truck Simulator 2", 130), ("beamng", "BeamNG.drive", 250), ("assetto", "Assetto Corsa", 300), ("nfsu2", "NFS Underground 2", 300), ("nfsmw", "NFS Most Wanted", 300), ("nfsc", "NFS Carbon", 300) })
        {
            var key = item.Item1 + "GaugeFull";
            var box = new NumberBox { Minimum = 40, Maximum = 500, SmallChange = 10, Value = item.Item1 == "ets2" ? main.Value : values.GetValueOrDefault(key, state.Int(key, item.Item3)), Width = 120, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            box.ValueChanged += (_, args) => { if (double.IsNaN(args.NewValue)) return; var value = Math.Clamp((int)Math.Round(args.NewValue), 40, 500); values[key] = value; QueueSave("speedunit:" + key, token => Post(token, "/speedunit", (key, Str(value))), 450); if (item.Item1 == "ets2" && main.Value != value) main.Value = value; };
            rows.Children.Add(SettingsCard("\uEC4A", item.Item2, null, Inline(box, new TextBlock { Text = "km/h", VerticalAlignment = VerticalAlignment.Center })));
        }
        var dialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme, Title = L("Scale pentru jocuri", "Game scales"), Content = new ScrollViewer { Content = rows, MaxHeight = 450 }, CloseButtonText = L("Gata", "Done") };
        await dialog.ShowAsync();
    }
}
