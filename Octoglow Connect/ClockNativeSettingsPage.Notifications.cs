using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    // App assignments stay on the PC; these four display preferences belong to
    // the clock and are therefore shared with the web interface and its backup.
    private void BuildNotificationCategoryContent(ClockDeviceState state)
    {
        if (_notifCategoriesState is not { } settings || settings.Objects("categories").Count != 4)
        {
            Add(Secondary(L("Setările pe categorii necesită firmware actualizat.",
                "Category settings require updated firmware.")));
            return;
        }

        AddSection(L("Aranjare notificări", "Notification arrangement"));
        var group = Toggle(settings.Bool("group"));
        group.Toggled += (_, _) =>
        {
            var value = group.IsOn ? "1" : "0";
            QueueSave("notifcat:group", token => Post(token, "/notifcategories", ("group", value)), 0);
        };
        Add(SettingsCard("\uE8BD", L("Grupează notificările aceleiași aplicații", "Group notifications from the same app"),
            L("Afișează un număr când sosesc mai multe notificări apropiate.",
              "Shows a count when several notifications arrive close together."), group));
        AddSection(L("Tipuri de notificări afișate", "Notification types shown"));
        foreach (var category in settings.Objects("categories"))
        {
            var id = category.String("id"); var title = NotificationCategoryTitle(id);
            if (title.Length == 0) continue;
            var active = Toggle(category.Bool("enabled", true));
            active.Toggled += (_, _) =>
            {
                var value = active.IsOn ? "1" : "0";
                QueueSave("notifcat:" + id + ":enabled", token => Post(token, "/notifcategories", ("category", id), ("enabled", value)), 0);
            };
            Add(SettingsCard(NotificationCategoryGlyph(id), title, null, active));
        }
    }

    private static string NotificationCategoryTitle(string id) => id switch
    {
        "other" => L("Neorganizate", "Unorganized"), "social" => "Social",
        "games" => L("Jocuri", "Games"), "system" => L("Sistem", "System"), _ => "",
    };

    private static string NotificationCategoryGlyph(string id) => id switch
    {
        "social" => "\uE716", "games" => "\uE7FC", "system" => "\uE713", _ => "\uE8B7",
    };

    private async Task ShowNotificationChoiceAsync(ClockDeviceState state, bool icons)
    {
        if (_tileDialog is not null || XamlRoot is null) return;
        var showUnavailable = state.Bool("showGrayed", true);
        var tileOn = TileInManager(state, "notif") && state.Bool("notifEnabled", true);
        var root = XamlRoot;
        var rows = new StackPanel { Spacing = 4, Width = Math.Clamp(root.Size.Width - 128, 300, 520) };
        var spinner = new ProgressRing { IsActive = true, Width = 36, Height = 36, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 32, 0, 32) };
        var error = new InfoBar { IsOpen = false, IsClosable = false, Severity = InfoBarSeverity.Error };
        var content = new StackPanel { Spacing = 8, Children = { error, spinner, rows } };
        var dialog = new ContentDialog { XamlRoot = root,
            Title = DialogHeading.Create("\uE8BD", icons ? L("Notificări PC - iconiță", "PC Notifications - Icon") : L("Notificări PC - sunet", "PC Notifications - Sound")),
            Content = new ScrollViewer { Content = content, MaxHeight = Math.Max(200, root.Size.Height - 260) },
            CloseButtonText = L("Gata", "Done"), RequestedTheme = ActualTheme };
        dialog.Resources["ContentDialogMaxWidth"] = Math.Min(584, root.Size.Width - 32);
        dialog.Opened += async (_, _) =>
        {
            ClockDeviceState? settings;
            try { settings = await TryGetJsonAsync("/notifcategories", CancellationToken.None); }
            catch { settings = null; }
            spinner.IsActive = false; spinner.Visibility = Visibility.Collapsed;
            if (settings is null || settings.Objects("categories").Count != 4)
            {
                error.Message = L("Nu s-au putut încărca setările notificărilor.", "Could not load notification settings."); error.IsOpen = true; return;
            }
            if (!icons && (tileOn || showUnavailable))
            {
                var defaultSound = ChoiceBox(EventSounds(), state.String("evSndNotif", "soft"), 180);
                defaultSound.SelectionChanged += (_, _) => QueueSave("event:notif", token => Post(token, "/eventsoundsett", ("event", "notif"), ("preset", ChoiceValue(defaultSound)), ("preview", "1")), 0);
                rows.Children.Add(UnusableIf(SettingsCard("\uE8BD", L("Sunet implicit", "Default sound"), null, defaultSound), tileOn ? null : "off"));
            }
            foreach (var category in settings.Objects("categories"))
            {
                var id=category.String("id"); var title=NotificationCategoryTitle(id);
                if (title.Length == 0) continue;
                var enabled=tileOn && category.Bool("enabled", true);
                if (icons) enabled = enabled && !state.Bool("hideIcons") && !state.Bool("hideIconNotif");
                if (!enabled && !showUnavailable) continue;
                var reason=enabled ? null : L("Activați mai întâi categoria de notificări.", "Enable the notification category first.");
                if (icons)
                {
                    var fallback=state.Int("iconSelNotif"); if (fallback == 0) fallback=5;
                    var icon=IconChoiceBox(category.Int("icon"), fallback, L("Ca tile-ul de notificări", "Same as the notification tile"));
                    icon.SelectionChanged += (_, _) => { var value=ChoiceValue(icon); QueueSave("notifcat:"+id+":icon", token => Post(token,"/notifcategories",("category",id),("icon",value)),0); };
                    rows.Children.Add(UnusableIf(SettingsCard(NotificationCategoryGlyph(id), title, reason, icon), reason));
                }
                else
                {
                    var sounds=new[] { (L("Implicit", "Default"), "") }.Concat(EventSounds()).ToArray();
                    var sound=ChoiceBox(sounds,category.String("sound"),180);
                    sound.SelectionChanged += (_, _) => { var value=ChoiceValue(sound); QueueSave("notifcat:"+id+":sound", token => Post(token,"/notifcategories",("category",id),("sound",value)),0); };
                    rows.Children.Add(UnusableIf(SettingsCard(NotificationCategoryGlyph(id),title,reason,sound),reason));
                }
            }
        };
        _tileDialog = dialog;
        try { await dialog.ShowAsync(); }
        catch (System.Runtime.InteropServices.COMException) { }
        finally { _tileDialog = null; }
    }

    private void BuildNotificationAppsPage()
    {
        Add(Secondary(L("Aplicațiile apar după ce Windows primește o notificare de la ele. Poți adăuga și un nume manual.",
            "Apps appear after Windows receives a notification from them. You can also add a name manually.")));
        var list = new StackPanel { Spacing = 6 };
        var categories = new (string Id, string Name)[]
        {
            ("other", L("Neorganizate", "Unorganized")), ("social", "Social"),
            ("games", L("Jocuri", "Games")), ("system", L("Sistem", "System")),
        };
        var choices = categories.Select(c => (c.Name, c.Id)).ToArray();

        void Render()
        {
            list.Children.Clear();
            var rules = NotificationRules.Snapshot();
            foreach (var category in categories)
            {
                var heading = new TextBlock { Text = category.Name, Margin = new Thickness(0, 14, 0, 4) };
                list.Children.Add(heading);
                var group = rules.Where(r => r.Category == category.Id).OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
                if (group.Length == 0)
                {
                    list.Children.Add(Secondary(L("Nicio aplicație.", "No apps.")));
                    continue;
                }
                foreach (var rule in group)
                {
                    var enabled = Toggle(rule.Enabled);
                    enabled.Toggled += (_, _) =>
                    {
                        try { NotificationRules.Set(rule with { Enabled = enabled.IsOn }); }
                        catch (Exception e) { ShowError(e.Message); enabled.IsOn = rule.Enabled; }
                    };
                    var selector = ChoiceBox(choices, rule.Category, 150);
                    selector.SelectionChanged += (_, _) =>
                    {
                        var next = ChoiceValue(selector);
                        if (next == rule.Category) return;
                        try { NotificationRules.Set(rule with { Category = next, Enabled = enabled.IsOn }); Render(); }
                        catch (Exception e) { ShowError(e.Message); }
                    };
                    list.Children.Add(SettingsCard("\uE8BD", rule.Name, null, Inline(selector, enabled)));
                }
            }
        }

        var name = new TextBox { PlaceholderText = L("Numele aplicației", "App name"), MaxLength = 128 };
        var add = ActionButton(L("Adaugă", "Add"), "\uE710");
        add.Click += (_, _) =>
        {
            var value = name.Text.Trim();
            if (value.Length == 0) return;
            if (NotificationRules.Snapshot().Any(r => string.Equals(r.Name, value, StringComparison.OrdinalIgnoreCase)))
            {
                ShowError(L("Aplicația este deja în listă.", "This app is already in the list.")); return;
            }
            try { NotificationRules.Set(new NotificationAppRule("name:" + value, value, "other", true)); name.Text = ""; Render(); }
            catch (Exception e) { ShowError(e.Message); }
        };
        Add(Inline(name, add));
        var refresh = ActionButton(L("Reîmprospătează", "Refresh"), "\uE72C");
        refresh.Click += (_, _) => Render();
        Add(refresh);
        Add(list);
        Render();
    }
}
