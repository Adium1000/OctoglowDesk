using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using OctoglowSender.Devices.Macro.Services;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private void RenderApplications()
    {
        var host = IntegrationContent;
        host.Children.Add(Explanation(M("Aplicațiile instalate sunt disponibile automat. Căile rămân în Connect.",
            "Installed applications are available automatically. Paths stay in Connect.")));
        var search = new TextBox { PlaceholderText = M("Caută aplicații", "Search applications"),
            Margin = new Thickness(0, 8, 0, 8) };
        var status = new TextBlock { Text = M("Se încarcă aplicațiile…", "Loading applications…"), Opacity = .72 };
        var list = new ListView { IsItemClickEnabled = false, SelectionMode = ListViewSelectionMode.None,
            MaxHeight = 560, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var add = new Button { Content = M("Adaugă o aplicație", "Add an application"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 12, 0, 0) };
        add.Click += async (_, _) => await AddManualLauncherAsync(false);
        host.Children.Add(search); host.Children.Add(status); host.Children.Add(list); host.Children.Add(add);
        _ = Load();
        async Task Load()
        {
            try
            {
                var detected = await MacroInstalledApps.LoadAsync();
                void Filter()
                {
                    list.Items.Clear();
                    var query = search.Text.Trim();
                    var manual = MacroHostStore.Applications.Where(a => !a.AutoDetected).ToArray();
                    var targets = new HashSet<string>(manual.Select(a => a.Path), StringComparer.OrdinalIgnoreCase);
                    foreach (var app in detected.Where(a => !targets.Contains(a.Target) && a.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
                    {
                        var row = SettingCard("\uE8B7", app.Name, "", null);
                        if (row.Child is Grid grid) { grid.Children.RemoveAt(0); grid.Children.Insert(0, LauncherIcon(app.Target, app.IsShellApp, app.Icon)); }
                        list.Items.Add(row);
                    }
                    foreach (var app in manual.Where(a => a.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
                    {
                        var remove = new Button { Content = new FontIcon { Glyph = "\uE74D", FontSize = 14 },
                            Width = 32, Height = 32, Padding = new Thickness(6),
                            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
                        AutomationProperties.SetName(remove, M("Șterge ", "Remove ") + app.Name);
                        remove.Click += async (_, _) =>
                        {
                            var confirm = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme,
                                Title = M("Ștergi aplicația?", "Remove application?"),
                                Content = M("Tastele care folosesc această intrare nu o vor mai deschide.",
                                    "Keys using this entry will no longer open it."),
                                PrimaryButtonText = M("Șterge", "Remove"), CloseButtonText = M("Anulează", "Cancel") };
                            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
                            try { MacroHostStore.Remove(app.Id); Filter(); }
                            catch (Exception e) { ShowMacroMessage(InfoBarSeverity.Error, e.Message); }
                        };
                        var row = SettingCard("\uE8B7", app.Name, app.Path, remove);
                        if (row.Child is Grid grid) { grid.Children.RemoveAt(0); grid.Children.Insert(0, LauncherIcon(app.Path, app.IsShellApp)); }
                        list.Items.Add(row);
                    }
                    status.Text = M($"{list.Items.Count} aplicații", $"{list.Items.Count} applications");
                }
                search.TextChanged += (_, _) => Filter();
                Filter();
            }
            catch { status.Text = M("Lista Windows nu este disponibilă. Adaugă o cale manual.", "The Windows list is unavailable. Add a path manually."); }
        }
    }
    private void RenderFiles() => RenderHostLaunchers(true);

    private void RefreshHostLaunchers()
    {
        if (_macroPanel is not null) RebuildMacroPanel();
        else RenderMacroSection();
    }

    private void RenderHostLaunchers(bool files)
    {
        IntegrationContent.Children.Add(Explanation(M(
            "Căile rămân pe acest calculator. Macro reține doar ID-ul; Connect trebuie să ruleze și să fie conectat prin USB.",
            "Paths stay on this computer. Macro stores only the ID; Connect must be running and connected over USB.")));
        foreach (var app in files ? MacroHostStore.Files : MacroHostStore.Applications)
        {
            var remove = new Button { Content = new FontIcon { Glyph = "\uE74D", FontSize = 14 },
                Width = 32, Height = 32, Padding = new Thickness(6),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
            AutomationProperties.SetName(remove, M("Șterge ", "Remove ") + app.Name);
            ToolTipService.SetToolTip(remove, M("Șterge", "Remove"));
            remove.Click += async (_, _) =>
            {
                var dialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme,
                    Title = M("Ștergi această intrare?", "Remove this entry?"),
                    Content = M($"{app.Name} nu va mai putea fi deschis de Macro. Mapările existente păstrează ID-ul #{app.Id}.",
                        $"Macro will no longer open {app.Name}. Existing mappings retain ID #{app.Id}."),
                    PrimaryButtonText = M("Șterge", "Remove"), CloseButtonText = M("Anulează", "Cancel") };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
                try { MacroHostStore.Remove(app.Id); RefreshHostLaunchers(); }
                catch (Exception e) { ShowMacroMessage(InfoBarSeverity.Error, e.Message); }
            };
            var card = SettingCard(files ? "\uE8A5" : "\uE8B7", $"{app.Name} · #{app.Id}", app.Path, remove);
            if (card.Child is Grid row)
            {
                row.Children.RemoveAt(0);
                row.Children.Insert(0, LauncherIcon(app.Path, app.IsShellApp));
            }
            IntegrationContent.Children.Add(card);
        }
        var add = new Button { Content = files ? M("Adaugă un fișier", "Add a file") : M("Adaugă o aplicație", "Add an application"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 12, 0, 0) };
        add.Click += async (_, _) => { if (files) await AddFileAsync(); else await AddManualLauncherAsync(false); };
        IntegrationContent.Children.Add(add);
    }

    private Grid LauncherIcon(string target, bool shell, string? encoded = null)
    {
        var icon = new Grid { Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center };
        var fallback = new FontIcon { Glyph = "\uE8A5", FontSize = 20 };
        var image = new Image { Stretch = Stretch.Uniform };
        icon.Children.Add(fallback); icon.Children.Add(image);
        var loaded = false;
        icon.Loaded += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            try
            {
                var bitmap = new BitmapImage();
                if (shell && encoded is null)
                    encoded = (await MacroInstalledApps.LoadAsync()).FirstOrDefault(a => a.Target == target)?.Icon;
                if (!string.IsNullOrEmpty(encoded))
                {
                    using var stream = new InMemoryRandomAccessStream();
                    using var writer = new DataWriter(stream);
                    writer.WriteBytes(Convert.FromBase64String(encoded));
                    await writer.StoreAsync(); stream.Seek(0);
                    await bitmap.SetSourceAsync(stream);
                }
                else
                {
                    if (shell) return;
                    var pixels = await MacroFileIcon.ReadAsync(target);
                    if (pixels is null) return;
                    var writable = new WriteableBitmap(pixels.Width, pixels.Height);
                    using (var stream = writable.PixelBuffer.AsStream()) await stream.WriteAsync(pixels.Data);
                    writable.Invalidate();
                    image.Source = writable; fallback.Visibility = Visibility.Collapsed;
                    return;
                }
                image.Source = bitmap; fallback.Visibility = Visibility.Collapsed;
            }
            catch { /* Missing/uninstalled files retain their fallback icon. */ }
        };
        return icon;
    }

    private async Task AddApplicationAsync()
    {
        var search = new TextBox { PlaceholderText = M("Caută aplicații instalate", "Search installed applications") };
        var list = new ListView { Height = 330, SelectionMode = ListViewSelectionMode.Single };
        var progress = new TextBlock { Text = M("Se încarcă aplicațiile Windows…", "Loading Windows applications…"), TextWrapping = TextWrapping.Wrap };
        var body = new StackPanel { Spacing = 12, MinWidth = 320, Children = { search, progress, list } };
        var dialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme,
            Title = M("Aplicații instalate", "Installed applications"), Content = body,
            PrimaryButtonText = M("Adaugă", "Add"), IsPrimaryButtonEnabled = false,
            SecondaryButtonText = M("Cale manuală", "Manual path"), CloseButtonText = M("Anulează", "Cancel") };
        IReadOnlyList<MacroInstalledApp> apps = [];
        var open = true;
        void Filter()
        {
            list.Items.Clear();
            foreach (var app in apps.Where(a => a.Name.Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
                row.Children.Add(LauncherIcon(app.Target, app.IsShellApp, app.Icon));
                row.Children.Add(new TextBlock { Text = app.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 330 });
                list.Items.Add(new ListViewItem { Content = row, Tag = app });
            }
            progress.Text = M($"{list.Items.Count} aplicații", $"{list.Items.Count} applications");
        }
        search.TextChanged += (_, _) => Filter();
        list.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = list.SelectedItem is ListViewItem;
        async Task Load()
        {
            try { apps = await MacroInstalledApps.LoadAsync(); if (open) Filter(); }
            catch { if (open) progress.Text = M("Lista Windows nu este disponibilă. Poți adăuga calea manual.", "The Windows list is unavailable. You can add a path manually."); }
        }
        var loading = Load();
        var result = await dialog.ShowAsync();
        open = false;
        if (result == ContentDialogResult.Secondary) { await AddManualLauncherAsync(false); return; }
        if (result != ContentDialogResult.Primary || list.SelectedItem is not ListViewItem { Tag: MacroInstalledApp selected }) return;
        try { MacroHostStore.Add(selected.Name, selected.Target, isShellApp: selected.IsShellApp); RefreshHostLaunchers(); }
        catch (Exception e) { ShowMacroMessage(InfoBarSeverity.Error, e.Message); }
    }

    private async Task AddFileAsync()
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            MacroHostStore.Add(file.Name, file.Path, isFile: true);
            RefreshHostLaunchers();
        }
        catch (Exception e) { ShowMacroMessage(InfoBarSeverity.Error, e.Message); }
    }

    private async Task AddManualLauncherAsync(bool file)
    {
        var path = new TextBox { Header = M("Cale completă", "Full path"), PlaceholderText = file ? @"C:\Documents\file.pdf" : @"C:\Apps\app.exe" };
        var name = new TextBox { Header = M("Nume (opțional)", "Name (optional)"), MaxLength = 256 };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var dialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme,
            Title = file ? M("Adaugă un fișier", "Add a file") : M("Adaugă o aplicație", "Add an application"),
            Content = new StackPanel { MinWidth = 320, Spacing = 12, Children = { path, name, error } },
            PrimaryButtonText = M("Adaugă", "Add"), CloseButtonText = M("Anulează", "Cancel") };
        var saved = false;
        dialog.PrimaryButtonClick += (_, args) =>
        {
            var target = Environment.ExpandEnvironmentVariables(path.Text.Trim().Trim('"'));
            if (!System.IO.Path.IsPathFullyQualified(target) || !System.IO.File.Exists(target) ||
                (!file && !new[] { ".exe", ".lnk" }.Contains(System.IO.Path.GetExtension(target), StringComparer.OrdinalIgnoreCase)))
            { args.Cancel = true; error.Text = file ? M("Introdu calea unui fișier existent.", "Enter the path of an existing file.") : M("Introdu calea unui fișier .exe sau .lnk existent.", "Enter the path of an existing .exe or .lnk file."); return; }
            try
            {
                MacroHostStore.Add(string.IsNullOrWhiteSpace(name.Text) ? System.IO.Path.GetFileNameWithoutExtension(target) : name.Text.Trim(), target, file);
                saved = true;
            }
            catch (Exception e) { args.Cancel = true; error.Text = e.Message; }
        };
        await dialog.ShowAsync();
        if (saved) RefreshHostLaunchers();
    }
}
