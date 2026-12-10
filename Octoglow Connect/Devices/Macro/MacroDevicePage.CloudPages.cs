using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private sealed record CloudSettingsPage(string Page, string Title, string Glyph, string Description);
    private readonly Stack<(CloudSettingsPage? Page, double Offset)> _cloudPageStack = new();
    private ScrollViewer CloudSettingsScroller => _macroPanel?.Child is Grid overlay
        ? (ScrollViewer)overlay.FindName("Scroller") : MacroContentScroll;
    private CloudSettingsPage? _cloudPage;
    private string? _cloudManagerPage => _cloudPage?.Page;
    private object? _cloudEditorPreviewOwner;
    private int _cloudPageMotion;
    private readonly SemaphoreSlim _cloudAppearanceSaveGate = new(1, 1);

    private void ResetCloudManagerNavigation()
    {
        _cloudPage = null;
        _cloudPageStack.Clear();
        ++_cloudPageMotion;
    }

    private void OpenCloudManagerPage(string page, string title, string glyph, string description = "")
    {
        _cloudPageStack.Push((_cloudPage, CloudSettingsScroller.VerticalOffset));
        _cloudPage = new(page, title, glyph, description);
        if (_macroPanel is null && (!ConfigStore.InlineClockConfigurationPages || MacroShiftOpensPanel()))
            OpenMacroPanel(IntegrationPage.TileManager);
        else RefreshCloudManager();
        CloudSettingsScroller.ChangeView(null, 0, null, true);
        AnimateCloudPage(true);
    }

    private void AnimateCloudPage(bool forward)
    {
        var panel = IntegrationContent;
        var version = ++_cloudPageMotion;
        panel.OpacityTransition = null;
        panel.TranslationTransition = null;
        panel.Translation = Vector3.Zero;
        panel.Opacity = 1;
        if (!MotionSettings.AnimationsEnabled) return;
        panel.Translation = new Vector3(forward ? 44 : -44, 0, 0);
        panel.Opacity = 0;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (version != _cloudPageMotion) return;
            panel.TranslationTransition = new Vector3Transition { Duration = ClockNativeSettingsPage.NavigationAnimation };
            panel.OpacityTransition = new ScalarTransition { Duration = ClockNativeSettingsPage.NavigationAnimation };
            panel.Translation = Vector3.Zero;
            panel.Opacity = 1;
        });
    }

    private void BackCloudManagerPage()
    {
        var parent = _cloudPageStack.TryPop(out var saved) ? saved : (Page: (CloudSettingsPage?)null, Offset: 0d);
        _cloudPage = parent.Page;
        RefreshCloudManager();
        AnimateCloudPage(false);
        var version = _cloudPageMotion;
        DispatcherQueue.TryEnqueue(() => { if (version == _cloudPageMotion) CloudSettingsScroller.ChangeView(null, parent.Offset, null, true); });
    }

    private void RenderCloudManagerSubPage()
    {
        if (_cloudPage is not { } page) return;
        // A panel already owns a header and back button, as it does on Clock.
        if (_macroPanel is not null) { RenderCloudAppearancePage(page.Page); return; }
        var back = ClockNativeSettingsPage.TransparentIconButton("\uE72B", 16);
        ToolTipService.SetToolTip(back, M("Înapoi", "Back"));
        back.Click += (_, _) => BackCloudManagerPage();
        var copy = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        copy.Children.Add(new TextBlock { Text = page.Title, TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        if (page.Description.Length > 0) copy.Children.Add(new TextBlock { Text = page.Description, TextWrapping = TextWrapping.Wrap,
            Opacity = .72, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] });
        var header = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 8) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.Children.Add(back);
        var icon = new FontIcon { Glyph = page.Glyph, FontSize = 24, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(icon, 1); header.Children.Add(icon);
        Grid.SetColumn(copy, 2); header.Children.Add(copy);
        IntegrationContent.Children.Add(header);
        RenderCloudAppearancePage(page.Page);
    }

    private async Task SaveCloudAppearanceAsync(int theme, int field, int value)
    {
        await _cloudAppearanceSaveGate.WaitAsync();
        try
        {
            var st = _configuration!.Studio;
            var next = (int[])st.Appearance[theme].Clone();
            next[field] = value;
            await StudioSave($"OAPPEAR {theme} {string.Join(' ', next)}");
            next.CopyTo(st.Appearance[theme], 0);
        }
        finally { _cloudAppearanceSaveGate.Release(); }
    }

    private async Task SaveCloudAppearanceForAll(int field, int value, IEnumerable<int> themes)
    {
        foreach (var theme in themes.Distinct()) await SaveCloudAppearanceAsync(theme, field, value);
    }

    private async Task CloudUiSave(Func<Task> save)
    {
        try { await save(); }
        catch (Exception error) { ShowMacroMessage(InfoBarSeverity.Error, error.Message); }
    }

    private void RenderCloudAppearanceSection()
    {
        var config = _configuration!;
        var st = config.Studio;
        if (!st.AppearanceSupported) return;
        IntegrationContent.Children.Add(Heading(M("Setări afișare", "Display Settings")));
        void Link(string page, string glyph, string title, string description, FrameworkElement? control) =>
            IntegrationContent.Children.Add(ClockNativeSettingsPage.NavCard(glyph, title, description, control,
                () => OpenCloudManagerPage(page, title, glyph, description)));

        var hidden = ClockNativeSettingsPage.Toggle(st.Appearance[18][1] != 0 && st.Appearance[19][1] != 0);
        hidden.Toggled += async (_, _) => await CloudUiSave(() => SaveCloudAppearanceForAll(1, hidden.IsOn ? 1 : 0, [18, 19]));
        Link("hide", "\uE7B3", M("Dezactivați iconițele tile-urilor", "Disable Tile Icons"),
            M("Ascundeți iconițele din stânga tile-urilor OLED.", "Hide the icons on the left of the OLED tiles."), hidden);
        Link("icons", "\uE8B9", M("Setări iconițe", "Icon Settings"),
            M("Alegeți iconița afișată pentru fiecare tile.", "Choose the icon shown for each tile."), null);

        var scroll = CloudAppearanceChoice(18, 2, CloudScrollChoices(), [18, 19]);
        Link("scroll", "\uE8AB", M("Tip scroll", "Scroll Type"),
            M("Modul de scroll al textului pe tile-uri.", "The text scroll mode on the tiles."), CloudScrollPicker(scroll, 18));
        var transition = CloudAppearanceChoice(config.OledTheme, 4, CloudTransitionChoices(), Enumerable.Range(0, 21));
        Link("transition", "\uF4A5", M("Tranziție tile", "Tile Transition"),
            M("Efectul de tranziție între tile-uri.", "The transition effect between tiles."), transition);
        var font = CloudAppearanceChoice(18, 0, CloudFontChoices(), [9, 18, 19]);
        Link("font", "\uE8D2", M("Tip font", "Font Type"),
            M("Fontul folosit pentru textul de pe tile-uri.", "The font used for the text on the tiles."), CloudFontPicker(font));
        Link("font-size", "\uE8D2", M("Mărime font", "Font Size"),
            M("Dimensiuni separate pentru oră, dată, titlu și al doilea rând.", "Separate sizes for the time, date, title and second line."), null);
    }
}
