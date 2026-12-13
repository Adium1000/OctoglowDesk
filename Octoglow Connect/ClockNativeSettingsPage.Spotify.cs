using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private ComboBox? _npConnectDisplayMode, _npSpotifyDisplayMode;
    private void BuildNowPlayingSources(ClockDeviceState state)
    {
        _npConnectDisplayMode = _npSpotifyDisplayMode = null;
        if (_spotifyState is null)
        {
            BuildConnectNowPlayingContent(state);
            Add(Secondary(L("Nu am putut citi setările Spotify. Verifică legătura și versiunea firmware-ului.",
                "Could not read Spotify settings. Check the connection and firmware version.")));
            return;
        }

        int selectedMode = _spotifyState.Int("mode");
        bool updating = false;
        var connectSwitch = Toggle(selectedMode == 0);
        var spotifySwitch = Toggle(selectedMode == 1);
        var likedSwitch = Toggle(_spotifyState.Bool("showLiked"));
        var tapLikeSwitch = Toggle(_spotifyState.Bool("tapLike"));
        var connectTab = new ToggleButton { Content = "Connect", IsChecked = true, MinWidth = 110 };
        var spotifyTab = new ToggleButton { Content = "Spotify", MinWidth = 110 };
        var connect = new StackPanel { Spacing = 8 };
        var spotify = new StackPanel { Spacing = 8, Visibility = Visibility.Collapsed };
        void SelectTab(bool useSpotify)
        {
            connectTab.IsChecked = !useSpotify;
            spotifyTab.IsChecked = useSpotify;
            connect.Visibility = useSpotify ? Visibility.Collapsed : Visibility.Visible;
            spotify.Visibility = useSpotify ? Visibility.Visible : Visibility.Collapsed;
        }
        connectTab.Click += (_, _) => SelectTab(false);
        spotifyTab.Click += (_, _) => SelectTab(true);
        Add(Inline(connectTab, spotifyTab));
        connect.Children.Add(SettingsCard("\uE8D6", L("Prioritizează Octoglow Connect", "Prioritize Octoglow Connect"),
            L("Cealaltă sursă este folosită când aceasta nu redă.", "The other source is used when this one is not playing."), connectSwitch));
        var previousTarget = _buildTarget;
        try { _buildTarget = connect; BuildConnectNowPlayingContent(state); }
        finally { _buildTarget = previousTarget; }
        spotify.Children.Add(SettingsCard("\uE8D6", L("Prioritizează Spotify", "Prioritize Spotify"),
            L("Cealaltă sursă este folosită când aceasta nu redă.", "The other source is used when this one is not playing."), spotifySwitch));
        var credentials = NavCard("\uE72E", L("Configurare Spotify", "Spotify setup"),
            L("Configurează aplicația și autorizează contul.", "Configure the app and authorize your account."),
            () =>
            {
                _tileSubDialogRequest = () => ShowSpotifyCredentialsAsync();
                _tileDialog?.Hide();
            });
        var badgeText = new TextBlock { Text = "!", FontSize = 10, FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var badge = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Child = badgeText };
        if (credentials.Content is Grid header && header.Children.Count > 0)
        {
            var icon = header.Children[0]; header.Children.RemoveAt(0);
            var iconHost = new Grid { Width = 32, Height = 32 }; iconHost.Children.Add(icon); iconHost.Children.Add(badge);
            header.Children.Insert(0, iconHost);
        }
        spotify.Children.Add(credentials);
        var displayMode = ChoiceBox([(L("Artist și titlu", "Artist and title"), "0"),
            (L("Doar artistul", "Artist only"), "1"), (L("Doar titlul", "Title only"), "2")], Str(_nowPlayingState?.Int("npmode") ?? 0));
        _npSpotifyDisplayMode = displayMode;
        displayMode.SelectionChanged += (_, _) =>
        {
            if (_npConnectDisplayMode is { } other && other.SelectedIndex != displayMode.SelectedIndex) other.SelectedIndex = displayMode.SelectedIndex;
            QueueSave("npmode", token => Post(token, "/npmode", ("mode", ChoiceValue(displayMode))), 0);
        };
        spotify.Children.Add(SettingsCard("\uE8D6", L("Text afișat", "Text shown"),
            L("Ce scrie pe matrice despre piesa care rulează.", "What the matrix says about what is playing."), displayMode));
        spotify.Children.Add(SettingsCard("\uEB51", L("Arată piesele apreciate", "Show liked songs"),
            L("Folosește o iconiță pentru piesele salvate.", "Use an icon for songs in your library."), likedSwitch));
        spotify.Children.Add(SettingsCard("\uEB51", L("Atinge ceasul pentru a aprecia piesa", "Tap the clock to like the song"),
            L("Reconectează Spotify pentru permisiunea de salvare.", "Reconnect Spotify to grant permission to save songs."), tapLikeSwitch));
        tapLikeSwitch.Toggled += (_, _) => {
            if (updating) return;
            var on = tapLikeSwitch.IsOn;
            QueueSave("spotify-tap-like", token => Post(token, "/spotify/settings", ("tapLike", on ? "1" : "0")), 0);
        };
        likedSwitch.Toggled += (_, _) =>
        {
            if (updating) return;
            var on = likedSwitch.IsOn;
            QueueSave("spotify-liked", token => Post(token, "/spotify/settings", ("showLiked", on ? "1" : "0")), 0);
            if (on && _spotifyState?.Bool("likedAuthorized") == false)
                ShowError(L("Reconectați Spotify pentru a verifica piesele apreciate.", "Reconnect Spotify to check liked songs."));
        };
        Add(connect);
        Add(spotify);

        void ApplyMode(int mode)
        {
            selectedMode = mode;
            updating = true;
            connectSwitch.IsOn = mode == 0;
            spotifySwitch.IsOn = mode == 1;
            updating = false;
        }
        void SetMode(int source, bool on)
        {
            if (updating) return;
            int mode = on ? source : 1 - source;
            ApplyMode(mode);
            QueueSave("spotify-source", token => Post(token, "/spotify/settings", ("mode", Str(mode))), 0);
        }
        connectSwitch.Toggled += (_, _) => SetMode(0, connectSwitch.IsOn);
        spotifySwitch.Toggled += (_, _) => SetMode(1, spotifySwitch.IsOn);

        void UpdateStatus(ClockDeviceState value)
        {
            var status = value.Int("status");
            badgeText.Text = status == 2 ? "✓" : value.Bool("busy") ? "…" : "!";
            badge.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(status == 2 ? Microsoft.UI.Colors.MediumSeaGreen : Microsoft.UI.Colors.LightCoral);
        }
        UpdateStatus(_spotifyState);
        PollWhileOpen(3000, async token =>
        {
            var value = await TryGetJsonAsync("/spotify/state", token);
            if (value is null) return;
            _spotifyState = value;
            UpdateStatus(value);
            if (!_pendingSaves.ContainsKey("spotify-source") && _savesRunning == 0) ApplyMode(value.Int("mode"));
            if (!_pendingSaves.ContainsKey("spotify-liked") && _savesRunning == 0)
            { updating = true; likedSwitch.IsOn = value.Bool("showLiked"); updating = false; }
            if (!_pendingSaves.ContainsKey("spotify-tap-like") && _savesRunning == 0)
            { updating = true; tapLikeSwitch.IsOn = value.Bool("tapLike"); updating = false; }
        });
    }

    private static string SpotifyHelpText() => L(
        "1. Deschideți Spotify Developer Dashboard, creați sau deschideți aplicația, activați Web API și adăugați http://127.0.0.1:8888/callback la Redirect URIs. Salvați. Proprietarul aplicației personale are nevoie de Spotify Premium.\n\n" +
        "2. Copiați Client ID și Client Secret în fereastra de conectare. Apăsați Autorizează Spotify, autentificați-vă și acceptați permisiunile, inclusiv cea pentru piesele apreciate.\n\n" +
        "3. Pagina locală poate afișa o eroare de conectare. Copiați adresa completă din browser în câmpul afișat și apăsați Conectează. Anularea păstrează contul anterior. Reautorizați contul pentru piesele apreciate. Nu distribuiți secretul sau adresa.",
        "1. Open Spotify Developer Dashboard, create or open your app, enable Web API and add http://127.0.0.1:8888/callback under Redirect URIs. Save. The owner of a personal app needs Spotify Premium.\n\n" +
        "2. Copy the Client ID and Client Secret into the connection window. Select Authorize Spotify, sign in and approve the permissions, including access to liked songs.\n\n" +
        "3. The local callback page may say it cannot connect. Copy its full address from the browser into the field shown and select Connect. Cancel keeps the previous account. Reauthorize an existing account to show liked songs. Do not share the secret or callback address.");

    private async Task ShowSpotifyCredentialsAsync()
    {
        if (XamlRoot is null) return;
        ClockDeviceState value;
        try { value = await ClockDeviceApi.PostForJsonAsync(_device, "/spotify/credentials", Form(), _dialogToken); }
        catch (Exception error) when (error is not OperationCanceledException) { ShowError(FriendlyError(error)); return; }
        var client = new TextBox { Header = "Client ID", Text = value.String("clientId"), MaxLength = 32 };
        var (secretView, secret) = SecretField(value.String("secret"), "Client Secret");
        secret.Header = "Client Secret"; secret.MaxLength = 32;
        var feedback = new InfoBar { IsOpen = false, IsClosable = true };
        var authorize = NavCard("\uE8A7", L("Autorizează Spotify", "Authorize Spotify"), null, () => { });
        var redirect = new TextBox { Header = L("Adresa după autorizare", "Address after authorization"),
            Visibility = Visibility.Collapsed, PlaceholderText = "http://127.0.0.1:8888/callback?..." };
        var body = new StackPanel { Spacing = 12, Width = Math.Clamp(XamlRoot.Size.Width - 150, 240, 460) };
        body.Children.Add(feedback);
        body.Children.Add(new TextBlock { Text = L("Datele aplicației", "App credentials"), Style = Resource<Style>("BodyStrongTextBlockStyle") });
        var fields = new StackPanel { Spacing = 12 }; fields.Children.Add(client); fields.Children.Add(secretView);
        var fieldsCard = CardBorder(); fieldsCard.Padding = new Thickness(16); fieldsCard.Child = fields; body.Children.Add(fieldsCard);
        body.Children.Add(new TextBlock { Text = L("Autorizare", "Authorization"), Style = Resource<Style>("BodyStrongTextBlockStyle"), Margin = new Thickness(0, 8, 0, 0) });
        body.Children.Add(authorize); body.Children.Add(redirect);
        var heading = new Grid { ColumnSpacing = 12 };
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(DialogHeading.Create("\uE77B", L("Conectează contul Spotify", "Connect Spotify account")));
        var help = TransparentIconButton("\uE897", 18); help.Width = help.Height = 36; help.MinWidth = 0;
        ToolTipService.SetToolTip(help, L("Ajutor", "Help")); Grid.SetColumn(help, 1); heading.Children.Add(help);
        var dialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme, Title = heading,
            Content = new ScrollViewer { MaxHeight = DialogBodyHeight(XamlRoot), Content = body },
            PrimaryButtonText = L("Conectează", "Connect"), CloseButtonText = L("Anulează", "Cancel"),
            IsPrimaryButtonEnabled = false, DefaultButton = ContentDialogButton.None };
        dialog.Resources["ContentDialogMaxWidth"] = 540;
        bool showHelp = false, draft = false, committed = false, closed = false, abortRequested = false;
        help.Click += (_, _) => { showHelp = true; dialog.Hide(); };
        void Message(string text, bool error)
        { feedback.Message = text; feedback.Severity = error ? InfoBarSeverity.Error : InfoBarSeverity.Informational; feedback.IsOpen = true; }
        static bool ValidCredential(string text) => text.Length == 32 && text.All(Uri.IsHexDigit);
        static Dictionary<string, string>? Callback(string text)
        {
            if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttp ||
                u.Host != "127.0.0.1" || u.Port != 8888 || u.AbsolutePath != "/callback") return null;
            var result = new Dictionary<string, string>();
            foreach (var part in u.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split('=', 2); if (pair.Length != 2) continue;
                var key = Uri.UnescapeDataString(pair[0]); if (!result.TryAdd(key, Uri.UnescapeDataString(pair[1]))) return null;
            }
            return result;
        }
        redirect.TextChanged += (_, _) =>
        {
            var parameters = Callback(redirect.Text);
            dialog.IsPrimaryButtonEnabled = draft && parameters is not null &&
                parameters.TryGetValue("code", out var code) && code.Length > 0 &&
                parameters.TryGetValue("state", out var nonce) && nonce.Length > 0;
            if (parameters?.TryGetValue("error", out var error) == true)
                Message(error == "server_error" ? L("Spotify a raportat o eroare internă. Încercați o autorizare nouă.", "Spotify reported an internal error. Start a new authorization.") : L("Spotify a refuzat autorizarea.", "Spotify denied authorization."), true);
        };
        async void InvalidateDraft()
        {
            if (!draft || closed) return;
            draft = false; redirect.Text = ""; redirect.Visibility = Visibility.Collapsed; dialog.IsPrimaryButtonEnabled = false; authorize.IsEnabled = false;
            try { await Post(_dialogToken, "/spotify/cancel"); }
            catch (Exception e) when (e is not OperationCanceledException) { Message(FriendlyError(e), true); }
            finally { if (!closed) authorize.IsEnabled = true; }
        }
        client.TextChanged += (_, _) => InvalidateDraft(); secret.PasswordChanged += (_, _) => InvalidateDraft();
        authorize.Click += async (_, _) =>
        {
            var id = client.Text.Trim(); var password = secret.Password.Trim();
            if (!ValidCredential(id) || !ValidCredential(password)) { Message(L("Introduceți Client ID și Client Secret complete.", "Enter a complete Client ID and Client Secret."), true); return; }
            authorize.IsEnabled = client.IsEnabled = secret.IsEnabled = false;
            try
            {
                draft = true;
                var response = await ClockDeviceApi.PostForJsonAsync(_device, "/spotify/authorize", Form(("client", id), ("secret", password)), _dialogToken);
                if (!Uri.TryCreate(response.String("url"), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                    !string.Equals(uri.Host, "accounts.spotify.com", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(L("Adresă Spotify invalidă.", "Invalid Spotify address."));
                draft = true; redirect.Text = ""; redirect.Visibility = Visibility.Visible; feedback.IsOpen = false;
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception e) when (e is not OperationCanceledException) { Message(FriendlyError(e), true); }
            finally { if (!closed) authorize.IsEnabled = client.IsEnabled = secret.IsEnabled = true; }
        };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral(); args.Cancel = true; dialog.IsPrimaryButtonEnabled = false;
            try
            {
                var parameters = Callback(redirect.Text);
                if (!draft || parameters is null || !parameters.TryGetValue("code", out var code) || !parameters.TryGetValue("state", out var nonce))
                    throw new InvalidOperationException(L("Adresa de autorizare nu este validă.", "The authorization address is invalid."));
                Message(L("Se verifică Spotify…", "Checking Spotify…"), false);
                for (int attempt = 0; ; ++attempt)
                {
                    try { await Post(_dialogToken, "/spotify/callback", ("code", code), ("state", nonce)); break; }
                    catch (System.Net.Http.HttpRequestException e) when ((int?)e.StatusCode == 503 && attempt < 44)
                    { await Task.Delay(700, _dialogToken); if (abortRequested) { args.Cancel = false; return; } }
                }
                Message(L("Se verifică Spotify…", "Checking Spotify…"), false);
                for (int attempt = 0; attempt < 45; ++attempt)
                {
                    await Task.Delay(1000, _dialogToken);
                    if (abortRequested) { args.Cancel = false; return; }
                    var state = await ClockDeviceApi.GetJsonAsync(_device, "/spotify/state", _dialogToken);
                    if (state.Int("attempt") == 2) { committed = true; draft = false; args.Cancel = false; return; }
                    if (state.Int("attempt") == 3) throw new InvalidOperationException(L("Nu s-a putut autoriza Spotify.", "Could not authorize Spotify."));
                }
                throw new TimeoutException(L("Ceasul nu a răspuns la timp.", "The clock did not respond in time."));
            }
            catch (Exception e) when (e is not OperationCanceledException) { Message(FriendlyError(e), true); }
            finally { deferral.Complete(); }
        };
        dialog.CloseButtonClick += async (_, args) =>
        {
            abortRequested = true;
            if (!draft || committed) return;
            var deferral = args.GetDeferral();
            try { await Post(CancellationToken.None, "/spotify/cancel"); draft = false; }
            catch { }
            finally { deferral.Complete(); }
        };
        _tileChildDialog = dialog;
        try
        {
            do
            {
                showHelp = false; await dialog.ShowAsync();
                if (showHelp)
                {
                    var helpDialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme,
                        Title = DialogHeading.Create("\uE897", L("Conectare Spotify", "Connect Spotify")),
                        Content = new ScrollViewer { MaxHeight = DialogBodyHeight(XamlRoot), Content = new TextBlock { Text = SpotifyHelpText(), TextWrapping = TextWrapping.Wrap, Width = Math.Clamp(XamlRoot.Size.Width - 150, 240, 460) } },
                        CloseButtonText = L("Gata", "Done") };
                    _tileChildDialog = helpDialog; try { await helpDialog.ShowAsync(); } finally { _tileChildDialog = dialog; }
                }
            } while (showHelp && !_dialogToken.IsCancellationRequested);
        }
        finally
        {
            closed = true;
            if (draft && !committed) { try { await Post(CancellationToken.None, "/spotify/cancel"); } catch { } }
            secret.Password = ""; redirect.Text = ""; _tileChildDialog = null;
        }
    }

}

