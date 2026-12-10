using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private LightDuoIntegrationSettings DuoIntegration => LightDuoSettings.Find(DuoDevice.Id)?.Integrations ?? new();
    private void SaveDuoIntegration(Action<LightDuoIntegrationSettings> edit) => LightDuoSettings.Update(DuoDevice.Id, d => { d.Integrations ??= new(); edit(d.Integrations); });
    private void BuildDuoInputIntegration()
    {
        var saved=DuoIntegration;
        var only=Toggle(saved.InputOnlyApps);only.Toggled+=(_,_)=>SaveDuoIntegration(s=>s.InputOnlyApps=only.IsOn);
        Add(SettingsCard("\uE765",L("Doar în aplicațiile alese","Only in selected applications"),L("Filtrul se aplică și luminozității monitorului controlate prin input.","The filter also applies to monitor lighting modulated by input."),only));
        var foreground=Toggle(saved.InputForegroundOnly);foreground.Toggled+=(_,_)=>SaveDuoIntegration(s=>s.InputForegroundOnly=foreground.IsOn);
        Add(SettingsCard("\uE7F4",L("Aplicația trebuie să fie în prim-plan","The app must be in the foreground"),L("Dacă este oprit, este suficient ca aplicația să ruleze.","When off, the application only needs to be running."),foreground));
        var apps=new TextBox{Text=string.Join("\n",saved.InputApps),AcceptsReturn=true,MinHeight=100,PlaceholderText="game.exe\neditor.exe",TextWrapping=TextWrapping.Wrap};
        var save=ActionButton(L("Salvează","Save"),"\uE74E");save.Click+=(_,_)=>SaveDuoIntegration(s=>s.InputApps=apps.Text.Split(new[]{'\r','\n',','},StringSplitOptions.RemoveEmptyEntries).Select(x=>System.IO.Path.GetFileName(x.Trim())).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).Take(64).ToList());
        Add(SettingsCard("\uE71D",L("Aplicații și jocuri","Apps and games"),L("Un nume de executabil pe rând. O listă goală cu filtrul pornit oprește telemetria input.","One executable name per line. An empty list with the filter enabled stops input telemetry."),apps));Add(save);
        Add(SettingsCard("\uE946",L("Date trimise","Data sent"),L("Sunt trimise doar intensitatea și culoarea. Nu se păstrează și nu se transmit taste, text sau istoricul comenzilor.","Only intensity and color are sent. Keys, text and input history are never stored or transmitted.")));
    }
    private Action? BuildDuoNotifications()
    {
        AddSection(L("Notificări Windows", "Windows Notifications"));
        var settings = DuoIntegration; var enabled = Toggle(settings.Notifications);
        var access = ActionButton(L("Permite accesul", "Allow access"), "\uE72E");
        var accessStatus = Secondary("");
        void RefreshAccess()
        {
            bool allowed = Windows.UI.Notifications.Management.UserNotificationListener.Current.GetAccessStatus() == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed;
            accessStatus.Text = allowed ? L("Acces permis de Windows", "Windows access allowed") : L("Accesul la notificări trebuie permis în Windows", "Windows notification access is required");
            access.Visibility = allowed ? Visibility.Collapsed : Visibility.Visible;
        }
        RefreshAccess();
        enabled.Toggled += async (_, _) =>
        {
            try
            {
                if (enabled.IsOn && !await LightDuoRuntime.RequestNotificationsAsync())
                {
                    enabled.IsOn = false; ShowError(L("Windows a refuzat accesul. Permite accesul la notificări în setările Windows.", "Windows denied access. Allow notification access in Windows Settings."));
                }
                SaveDuoIntegration(s => s.Notifications = enabled.IsOn); RefreshAccess();
            }
            catch (Exception error) { enabled.IsOn = false; ShowError(FriendlyError(error)); }
        };
        access.Click += async (_, _) => { try { await LightDuoRuntime.RequestNotificationsAsync(); RefreshAccess(); } catch (Exception error) { ShowError(FriendlyError(error)); } };
        Add(SettingsCard(PriorityGlyph("notif"), L("Fade la notificări", "Notification fade"), L("Un efect luminos pentru notificările noi de pe PC", "A lighting effect for new PC notifications"), enabled));
        Add(SettingsCard("\uE72E", L("Acces Windows", "Windows access"), accessStatus.Text, access));
        AddSection(L("Aplicații", "Apps"));
        var apps = new StackPanel { Spacing = 4 }; Add(apps);
        var cancellation = new CancellationTokenSource(); var token = cancellation.Token;
        var effect = new StackPanel { Spacing = 4 }; AddSection(L("Efect pe Light Duo", "Effect on Light Duo")); Add(effect);
        void RenderApps()
        {
            apps.Children.Clear(); var muted = DuoIntegration.MutedApps;
            var known = LightDuoRuntime.NotificationApps.OrderBy(x => x.Value, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (var id in muted) if (!known.Any(x => x.Key == id)) known.Add(new(id, id));
            if (known.Count == 0) { apps.Children.Add(Secondary(L("Aplicațiile apar aici după prima notificare, când accesul Windows este permis.", "Apps appear here after their first notification, once Windows access is allowed."))); return; }
            foreach (var app in known)
            {
                var toggle = Toggle(!muted.Contains(app.Key, StringComparer.OrdinalIgnoreCase));
                toggle.Toggled += (_, _) => SaveDuoIntegration(s => { s.MutedApps.RemoveAll(x => x.Equals(app.Key, StringComparison.OrdinalIgnoreCase)); if (!toggle.IsOn) s.MutedApps.Add(app.Key); });
                var detected=DuoNotificationCategory.For(app.Key,app.Value,DuoIntegration.NotificationCategories);var category=ChoiceBox(Enumerable.Range(0,5).Select(i=>(NotificationTitle(i),DuoNotificationProfile.Keys[i])).ToArray(),detected);category.SelectionChanged+=(_,_)=>SaveDuoIntegration(s=>s.NotificationCategories[app.Key]=ChoiceValue(category));
                apps.Children.Add(SettingsCard(PriorityGlyph("notif"), app.Value, null, Inline(category,toggle)));
            }
        }
        RenderApps();
        async Task Read()
        {
            try
            {
                if (Windows.UI.Notifications.Management.UserNotificationListener.Current.GetAccessStatus() == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed)
                {
                    var notifications = await Windows.UI.Notifications.Management.UserNotificationListener.Current.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast);
                    foreach (var n in notifications) if (n.AppInfo?.AppUserModelId is { Length: > 0 } id) LightDuoRuntime.NotificationApps[id] = n.AppInfo.DisplayInfo.DisplayName;
                    if (!token.IsCancellationRequested) RenderApps();
                }
                var leds = DuoLeds.Read(await LightDuoDeviceApi.GetAsync(DuoDevice, "/led/state", token));
                if (token.IsCancellationRequested) return;
                var old = _buildTarget; _buildTarget = effect;
                try { BuildDuoNotificationEffect(leds); } finally { _buildTarget = old; }
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { if (!token.IsCancellationRequested) effect.Children.Add(SettingsCard("\uE783", L("Dispozitiv indisponibil", "Device unavailable"), FriendlyError(error))); }
        }
        _ = Read();
        var timer = DispatcherQueue.CreateTimer(); timer.Interval = TimeSpan.FromSeconds(2); int appCount = LightDuoRuntime.NotificationApps.Count;
        timer.Tick += (_, _) => { if (appCount != LightDuoRuntime.NotificationApps.Count) { appCount = LightDuoRuntime.NotificationApps.Count; RenderApps(); } };
        timer.Start(); return () => { timer.Stop(); cancellation.Cancel(); };
    }
    private void BuildDuoNotificationEffect(DuoLeds leds)
    {
        Add(NavCard(PriorityGlyph("notif"),L("Tipuri de notificări","Notification types"),L("Culoare, fade și menținere pentru fiecare tip","Color, fade and hold for each type"),()=>OpenDuoTelemetrySettings("notifications")));
    }
}
