using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Automation;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    // IDs correspond to the same interface concepts as the web's Material icons.
    private static (string Name, string Glyph)[] ProfileIcons() =>
    [
        (L("Profil", "Profile"), "\uE77B"), (L("Acasă", "Home"), "\uE80F"),
        (L("Muncă", "Work"), "\uE821"), (L("Jocuri", "Games"), "\uE7FC"),
        (L("Noapte", "Night"), "\uE708"), (L("Zi", "Day"), "\uE706"),
        (L("Muzică", "Music"), "\uE8D6"), (L("Favorit", "Favorite"), "\uE734"),
        (L("Inimă", "Heart"), ""),
        (L("Călătorii", "Travel"), ""),
        (L("Învățare", "Study"), ""),
        (L("Sport", "Fitness"), ""),
        (L("Cafea", "Coffee"), ""),
        (L("Mașină", "Car"), "\uE804"),
        (L("Nor", "Cloud"), "\uE753"),
        (L("Ceas", "Clock"), ""),
        (L("Calendar", "Calendar"), ""),
        (L("Notificări", "Notifications"), ""),
        (L("Calculator", "Computer"), ""),
        (L("Fotografie", "Photography"), ""),
        (L("Film", "Movie"), ""),
        (L("Căști", "Headphones"), ""),
        (L("Natură", "Nature"), ""),
        (L("Setări", "Settings"), ""),
    ];

    private async Task RefreshProfileSummaryAsync(TextBlock target)
    {
        try
        {
            var data = await ClockDeviceApi.GetJsonAsync(_device, "/profiles", CancellationToken.None);
            var active = data.Int("active", -1);
            var profile = data.Objects("profiles").FirstOrDefault(p => p.Int("slot", -1) == active && !p.Bool("invalid"));
            target.Text = L("Profil curent: ", "Current profile: ") + (profile?.String("name") ?? "–");
        }
        catch { target.Text = L("Profil curent: –", "Current profile: –"); }
    }

    private async Task OpenProfilesAndRefreshAsync(TextBlock? target)
    {
        await ShowProfilesAsync();
        if (target is not null) await RefreshProfileSummaryAsync(target);
    }

    private async Task ShowProfilesAsync()
    {
        if (_tileDialog is not null || XamlRoot is null) return;
        var root = XamlRoot; var owner = Surface;
        var status = new InfoBar { IsOpen = false, IsClosable = false, Severity = InfoBarSeverity.Error };
        var spinner = new ProgressRing { IsActive = true, Width = 36, Height = 36,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 42, 0, 42) };
        var list = new StackPanel { Spacing = 4 };
        var add = new Button { HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(12, 9, 12, 9) };
        SetActionButton(add, L("Adăugați un profil", "Add a profile"), "\uE710");
        var main = new StackPanel { Spacing = 10, Visibility = Visibility.Collapsed, Children = { list, add } };
        var body = new StackPanel { Spacing = 8, MinWidth = 320, Children = { status, spinner, main } };
        var dialog = new ContentDialog { XamlRoot = root, Title = DialogHeading.Create("\uE77B", L("Profiluri", "Profiles")),
            Content = new ScrollViewer { Content = body, MaxHeight = Math.Max(200, root.Size.Height - 260) },
            CloseButtonText = L("Gata", "Done"), RequestedTheme = ActualTheme };
        var choices = ProfileIcons();
        var profiles = new List<ClockDeviceState>();
        var rows = new Dictionary<int, (Button Select, FontIcon Check, Button Delete, bool Protected)>();
        int active = -1, maximum = 6, requestedSlot = -1; string? requestedAction = null;
        bool busy = false, applied = false, loaded = false;
        dialog.Closing += (_, args) => { if (busy) args.Cancel = true; };
        void Loading(bool on) { spinner.IsActive = on; spinner.Visibility = on ? Visibility.Visible : Visibility.Collapsed; main.Visibility = on ? Visibility.Collapsed : Visibility.Visible; }
        void ApplyData(ClockDeviceState data) { if (!data.Has("active")) throw new InvalidOperationException(L("Actualizați firmware-ul pentru profiluri.", "Update firmware to use profiles.")); profiles = data.Objects("profiles").ToList(); active = data.Int("active", -1); maximum = Math.Clamp(data.Int("max", 6), 1, 6); loaded = active >= 0; }
        void SyncSelection()
        {
            foreach (var (slot, row) in rows)
            {
                row.Check.Opacity = slot == active ? 1 : 0;
                row.Select.IsEnabled = !busy && profiles.Any(p => p.Int("slot", -1) == slot && !p.Bool("invalid"));
                row.Delete.IsEnabled = !busy && !row.Protected;
            }
            add.IsEnabled = loaded && !busy && profiles.Count < maximum;
        }
        void Request(string action, int slot) { if (busy) return; requestedAction = action; requestedSlot = slot; dialog.Hide(); }
        void Render()
        {
            list.Children.Clear(); rows.Clear();
            foreach (var profile in profiles)
            {
                var slot = profile.Int("slot", -1); var invalid = profile.Bool("invalid");
                var protectedProfile = !invalid && profiles.Count(p => !p.Bool("invalid")) <= 1;
                var index = Math.Clamp(profile.Int("icon"), 0, choices.Length - 1);
                var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(GlyphIcon(choices[index].Glyph, 20));
                label.Children.Add(new TextBlock { Text = invalid ? L("Profil deteriorat", "Damaged profile") : profile.String("name"), VerticalAlignment = VerticalAlignment.Center });
                var select = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0), Padding = new Thickness(12, 10, 4, 10), IsEnabled = !invalid };
                var edit = TransparentIconButton("\uE70F", 16); edit.IsEnabled = !invalid;
                var remove = TransparentIconButton("\uE74D", 16); remove.IsEnabled = !protectedProfile;
                var check = GlyphIcon("\uE73E", 16); check.Opacity = slot == active ? 1 : 0; check.IsHitTestVisible = false;
                AutomationProperties.SetName(select, invalid ? L("Profil deteriorat", "Damaged profile") : profile.String("name"));
                AutomationProperties.SetName(edit, L("Editați profilul", "Edit profile"));
                AutomationProperties.SetName(remove, L("Ștergeți profilul", "Delete profile"));
                ToolTipService.SetToolTip(edit, L("Editați profilul", "Edit profile"));
                ToolTipService.SetToolTip(remove, protectedProfile ? L("Este necesar cel puțin un profil", "At least one profile is required") : L("Ștergeți profilul", "Delete profile"));
                edit.Click += (_, _) => Request("edit", slot); remove.Click += (_, _) => Request("delete", slot);
                var grid = new Grid { ColumnSpacing = 4, Padding = new Thickness(0, 0, 12, 0) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(edit, 1); Grid.SetColumn(remove, 2); Grid.SetColumn(check, 3);
                grid.Children.Add(select); grid.Children.Add(edit); grid.Children.Add(remove); grid.Children.Add(check);
                var card = CardBorder(); card.Child = grid; rows[slot] = (select, check, remove, protectedProfile);
                select.Click += async (_, _) =>
                {
                    if (busy || slot == active) return;
                    if (_pendingSaves.Count > 0 || _savesRunning > 0) { status.Message = L("Așteptați sincronizarea modificărilor.", "Wait for changes to sync."); status.IsOpen = true; busy = true; SyncSelection(); busy = false; SyncSelection(); return; }
                    busy = true; status.IsOpen = false; SyncSelection();
                    try { await Post(CancellationToken.None, "/profiles", ("action", "apply"), ("slot", Str(slot)));
                        ApplyData(await ClockDeviceApi.GetJsonAsync(_device, "/profiles", CancellationToken.None)); applied = true; }
                    catch (Exception e) { status.Message = FriendlyError(e); status.IsOpen = true; }
                    finally { SyncSelection(); busy = false; SyncSelection(); }
                };
                list.Children.Add(card);
            }
            add.IsEnabled = loaded && !busy && profiles.Count < maximum;
        }
        add.Click += (_, _) => Request("add", -1);
        dialog.Opened += async (_, _) =>
        {
            busy = true; Loading(true);
            try { ApplyData(await ClockDeviceApi.GetJsonAsync(_device, "/profiles", CancellationToken.None)); }
            catch (Exception e) { status.Message = FriendlyError(e); status.IsOpen = true; }
            finally { busy = false; Loading(false); Render(); }
        };
        _tileDialog = dialog;
        try { await dialog.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { }
        finally { _tileDialog = null; }
        if (requestedAction is not null)
        {
            var selected = profiles.FirstOrDefault(p => p.Int("slot", -1) == requestedSlot);
            if (requestedAction == "delete" && selected is not null &&
                await ConfirmAsync(L("Ștergeți profilul?", "Delete profile?"), selected.String("name"), L("Ștergeți", "Delete")))
            {
                try { await Post(CancellationToken.None, "/profiles", ("action", "delete"), ("slot", Str(requestedSlot))); if (requestedSlot == active) applied = true; }
                catch (Exception e) { ShowError(FriendlyError(e)); }
            }
            else if (requestedAction == "add" || requestedAction == "edit")
            {
                var slot = requestedAction == "add" ? Enumerable.Range(0, maximum).FirstOrDefault(i => profiles.All(p => p.Int("slot", -1) != i), -1) : requestedSlot;
                if (slot >= 0) await ShowProfileEditorAsync(root, slot, requestedAction == "edit" ? selected : null);
            }
            await ShowProfilesAsync();
        }
        if (applied) Reload(owner);
    }

    private async Task ShowProfileEditorAsync(XamlRoot root, int slot, ClockDeviceState? profile)
    {
        var choices = ProfileIcons(); int selectedIcon = Math.Clamp(profile?.Int("icon") ?? 0, 0, choices.Length - 1);
        var name = new TextBox { Header = L("Nume", "Name"), MaxLength = 32, Text = profile?.String("name") ?? "" };
        var error = new InfoBar { IsOpen = false, IsClosable = false, Severity = InfoBarSeverity.Error };
        var iconGrid = new Grid { ColumnSpacing = 4, RowSpacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        int columns = root.Size.Width < 480 ? 3 : 4;
        var buttons = new List<ToggleButton>();
        for (int i = 0; i < columns; i++) iconGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            if (i % columns == 0) iconGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var content = new StackPanel { Width = 76, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 6 };
            content.Children.Add(GlyphIcon(choices[i].Glyph, 22));
            content.Children.Add(new TextBlock { Text = choices[i].Name, FontSize = 11, TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch, TextTrimming = TextTrimming.CharacterEllipsis });
            var button = new ToggleButton { Content = content, Padding = new Thickness(4), Width = 88, Height = 88, MinWidth = 0,
                HorizontalAlignment = HorizontalAlignment.Center, IsChecked = i == selectedIcon };
            AutomationProperties.SetName(button, choices[i].Name);
            button.Click += (_, _) => { selectedIcon = index; for (int k = 0; k < buttons.Count; k++) buttons[k].IsChecked = k == index; };
            buttons.Add(button); Grid.SetColumn(button, i % columns); Grid.SetRow(button, i / columns); iconGrid.Children.Add(button);
        }
        var icons = new ScrollViewer { Content = iconGrid, MaxHeight = Math.Max(200, Math.Min(520, root.Size.Height - 310)), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var body = new StackPanel { Spacing = 12, MinWidth = 320, Children = { error, name, new TextBlock { Text = L("Iconiță", "Icon") }, icons } };
        var editor = new ContentDialog { XamlRoot = root, Title = DialogHeading.Create("\uE70F", profile is null ? L("Profil nou", "New profile") : L("Editați profilul", "Edit profile")),
            Content = new ScrollViewer { Content = body, MaxHeight = Math.Max(200, root.Size.Height - 260) },
            PrimaryButtonText = profile is null ? L("Creați", "Create") : L("Salvați", "Save"), CloseButtonText = L("Anulați", "Cancel"), RequestedTheme = ActualTheme };
        bool busy = false;
        editor.Closing += (_, args) => { if (busy) args.Cancel = true; };
        editor.PrimaryButtonClick += async (_, args) =>
        {
            var value = name.Text.Trim();
            if (value.Length == 0 || value.EnumerateRunes().Count() > 16 || Encoding.UTF8.GetByteCount(value) > 64)
            { args.Cancel = true; error.Message = L("Folosiți un nume de cel mult 16 caractere.", "Use a name of up to 16 characters."); error.IsOpen = true; return; }
            if (_pendingSaves.Count > 0 || _savesRunning > 0)
            { args.Cancel = true; error.Message = L("Așteptați sincronizarea modificărilor.", "Wait for changes to sync."); error.IsOpen = true; return; }
            var deferral = args.GetDeferral(); args.Cancel = true; busy = true; error.IsOpen = false;
            try { await Post(CancellationToken.None, "/profiles", ("action", profile is null ? "save" : "rename"),
                ("slot", Str(slot)), ("name", value), ("icon", Str(selectedIcon))); args.Cancel = false; }
            catch (Exception e) { error.Message = FriendlyError(e); error.IsOpen = true; }
            finally { busy = false; deferral.Complete(); }
        };
        _tileDialog = editor;
        try { await editor.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { }
        finally { _tileDialog = null; }
    }
}
