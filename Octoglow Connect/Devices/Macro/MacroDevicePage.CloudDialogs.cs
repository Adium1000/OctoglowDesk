using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private ContentDialog? _cloudDialog;
    private InfoBar? _cloudDialogStatus;

    // Tile editors always use a ContentDialog, independently of integration page preferences.
    private async Task ShowCloudDialogAsync(string title, string glyph, FrameworkElement content, string description = "",
        string? applyText = null, Action? apply = null)
    {
        if (_cloudDialog is not null || XamlRoot is not { } root) return;
        var width = Math.Clamp(root.Size.Width - 96, 240, 500);
        var status = new InfoBar { IsOpen = false, IsClosable = true };
        var heading = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        heading.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap });
        if (description.Length > 0) heading.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap,
            Opacity = .72, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] });
        var header = new Grid { Width = width, ColumnSpacing = 14 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.Children.Add(new FontIcon { Glyph = glyph, FontSize = 24, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(heading, 1); header.Children.Add(heading);
        var scroll = new ScrollViewer
        {
            Width = width, MaxHeight = Math.Clamp(root.Size.Height - 260, 160, 540),
            HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Spacing = 4, Padding = new Thickness(0, 0, 12, 0), Children = { status, content } },
        };
        var dialog = new ContentDialog
        {
            XamlRoot = root, RequestedTheme = ActualTheme, Language = AppStrings.IsEnglish ? "en-US" : "ro-RO",
            Title = header, Content = scroll, CloseButtonText = M("Închideți", "Close"),
            PrimaryButtonText = applyText ?? "", DefaultButton = ContentDialogButton.None,
        };
        dialog.Resources["ContentDialogMaxWidth"] = width + 64;
        void Resize(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            var available = Math.Clamp(sender.Size.Width - 96, 240, 500);
            header.Width = scroll.Width = available;
            scroll.MaxHeight = Math.Clamp(sender.Size.Height - 260, 160, 540);
            dialog.Resources["ContentDialogMaxWidth"] = available + 64;
        }
        dialog.Opened += (_, _) =>
        {
            DispatcherQueue.TryEnqueue(() => ClockNativeSettingsPage.FindDialogCloseButton(dialog, dialog.CloseButtonText)?.Focus(FocusState.Programmatic));
            if (!MotionSettings.AnimationsEnabled) return;
            var fade = new DoubleAnimation { From = 0, To = 1, Duration = new Duration(TimeSpan.FromMilliseconds(180)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTarget(fade, scroll); Storyboard.SetTargetProperty(fade, "Opacity");
            var entrance = new Storyboard(); entrance.Children.Add(fade); entrance.Begin();
        };
        _cloudDialog = dialog; _cloudDialogStatus = status;
        root.Changed += Resize;
        try { if (await dialog.ShowAsync() == ContentDialogResult.Primary) apply?.Invoke(); }
        catch (System.Runtime.InteropServices.COMException error) { ShowMacroMessage(InfoBarSeverity.Error, error.Message); }
        finally
        {
            root.Changed -= Resize;
            _cloudDialog = null; _cloudDialogStatus = null;
        }
    }

    private async Task<bool> ConfirmCloudTileRemovalAsync(string title)
    {
        if (_cloudDialog is not null) return false;
        var dialog = new ContentDialog {
            XamlRoot = XamlRoot, RequestedTheme = ActualTheme,
            Title = M($"Scoți „{title}” din listă?", $"Remove “{title}” from the list?"),
            Content = new TextBlock { Text = M("Tile-ul se oprește și nu mai apare pe afișaj. Îl poți pune înapoi oricând din „Adaugă un tile”.", "The tile switches off and no longer appears on the display. You can restore it any time with “Add a tile”."), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 },
            PrimaryButtonText = M("Scoate", "Remove"), CloseButtonText = M("Anulează", "Cancel"), DefaultButton = ContentDialogButton.Close,
        };
        _cloudDialog = dialog;
        try { return await dialog.ShowAsync() == ContentDialogResult.Primary; }
        finally { _cloudDialog = null; }
    }

    private Task ShowCloudTileSettingsAsync(int bit)
    {
        var tile = CloudAppearanceSpec(bit == 1 ? 18 : bit == 2 ? 19 : 20, true);
        return ShowCloudDialogAsync(tile.Name, tile.Glyph, CloudPriorityEditor(bit),
            M("Schimbările se salvează imediat pe Macro Cloud.", "Changes are saved to Macro Cloud right away."));
    }

    private Button CloudAddTileButton()
    {
        var st = _configuration!.Studio;
        var any = st.TilePresence != 7;
        var button = new Button { HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(12, 9, 12, 9),
            IsEnabled = st.ManagerSupported && any };
        var label = any ? M("Adăugați un tile", "Add a Tile") : M("Toate tile-urile sunt adăugate", "All tiles have been added");
        ClockNativeSettingsPage.SetActionButton(button, label, "\uE710");
        AutomationProperties.SetName(button, label);
        button.Click += async (_, _) => await ShowCloudTilePickerAsync();
        return button;
    }

    private async Task ShowCloudTilePickerAsync()
    {
        if (_cloudDialog is not null) return;
        var st = _configuration!.Studio;
        var cards = new StackPanel { Spacing = 4 };
        foreach (var bit in new[] { 1, 2, 4 }.Where(bit => (st.TilePresence & bit) == 0))
        {
            var tile = CloudAppearanceSpec(bit == 1 ? 18 : bit == 2 ? 19 : 20, true);
            var description = bit == 1 ? M("Titlul și autorul redării curente.", "The current track and artist.") : bit == 2
                ? M("Notificările recente din Windows.", "Recent Windows notifications.")
                : M("Vizualizarea ieșirii audio Voicemeeter.", "Visualize the Voicemeeter audio output.");
            var button = ClockNativeSettingsPage.NavCard(tile.Glyph, tile.Name, description, () => { });
            button.Content = ClockNativeSettingsPage.HeaderGrid(tile.Glyph, tile.Name, description,
                new FontIcon { Glyph = "\uE710", FontSize = 14, Opacity = .72 });
            button.Click += async (_, _) =>
            {
                button.IsEnabled = false;
                try
                {
                    await SetCloudTileEnabledAsync(bit, true);
                    await SaveCloudManagerAsync(presence: st.TilePresence | bit);
                    cards.Children.Remove(button);
                    if (cards.Children.Count == 0) _cloudDialog?.Hide();
                }
                catch (Exception error) { button.IsEnabled = true; ShowMacroMessage(InfoBarSeverity.Error, error.Message); }
            };
            cards.Children.Add(button);
        }
        if (cards.Children.Count == 0) return;
        await ShowCloudDialogAsync(M("Adăugați în tile-uri prioritare", "Add to Priority Tiles"), "\uE710", cards);
        if (_isLoaded) RefreshCloudManager();
    }
}
