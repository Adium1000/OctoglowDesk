using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private void BuildNowPlayingSources(ClockDeviceState state)
    {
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
        connect.Children.Add(SettingsCard("\uE8D6", L("Folosește Connect", "Use Connect"),
            L("Primește redarea de pe calculator.", "Receives playback from the computer."), connectSwitch));
        var previousTarget = _buildTarget;
        try { _buildTarget = connect; BuildConnectNowPlayingContent(state); }
        finally { _buildTarget = previousTarget; }
        spotify.Children.Add(SettingsCard("\uE8D6", L("Folosește Spotify", "Use Spotify"),
            L("Ceasul citește redarea direct din Spotify.", "The clock reads playback directly from Spotify."), spotifySwitch));
        var connectionStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var credentials = NavCard("\uE72E", L("Configurare Spotify", "Spotify setup"),
            L("Configurează aplicația și autorizează contul.", "Configure the app and authorize your account."),
            () =>
            {
                _tileSubDialogRequest = () => ShowSpotifyCredentialsAsync();
                _tileDialog?.Hide();
            });
        spotify.Children.Add(credentials);
        spotify.Children.Add(connectionStatus);
        spotify.Children.Add(Secondary(L("Piesele puse pe pauză sunt ignorate. Spectrul audio este disponibil doar pentru Connect.",
            "Paused tracks are ignored. The audio visualizer is available only for Connect.")));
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
            int mode = on ? source : selectedMode == source ? 2 : selectedMode;
            ApplyMode(mode);
            QueueSave("spotify-source", token => Post(token, "/spotify/settings", ("mode", Str(mode))), 0);
        }
        connectSwitch.Toggled += (_, _) => SetMode(0, connectSwitch.IsOn);
        spotifySwitch.Toggled += (_, _) => SetMode(1, spotifySwitch.IsOn);

        void UpdateStatus(ClockDeviceState value)
        {
            var status = value.Int("status");
            connectionStatus.Text = value.Bool("busy") ? L("Se conectează la Spotify…", "Connecting to Spotify…") :
                status == 2 ? L("✓ Spotify conectat", "✓ Spotify connected") :
                value.Bool("authorized") ? L("! Spotify nu răspunde momentan", "! Spotify is not responding") :
                L("! Autorizarea Spotify este necesară", "! Spotify authorization is required");
        }
        UpdateStatus(_spotifyState);
        PollWhileOpen(3000, async token =>
        {
            var value = await TryGetJsonAsync("/spotify/state", token);
            if (value is null) return;
            _spotifyState = value;
            UpdateStatus(value);
            if (!_pendingSaves.ContainsKey("spotify-source") && _savesRunning == 0) ApplyMode(value.Int("mode"));
        });
    }

    private async Task ShowSpotifyCredentialsAsync()
    {
        if (XamlRoot is null) return;
        var value = await TryGetJsonAsync("/spotify/state", _dialogToken);
        if (value is null) { ShowError(L("Nu am putut încărca setările Spotify.", "Could not load Spotify settings.")); return; }
        var client = new TextBox { Header = "Client ID", Text = value.String("clientId"), MaxLength = 32 };
        var (secretView, secret) = SecretField("", value.Bool("hasSecret")
            ? L("Salvat; lasă gol pentru a-l păstra", "Saved; leave empty to keep it") : "Client Secret");
        secret.Header = "Client Secret";
        secret.MaxLength = 32;
        var feedback = new InfoBar { IsOpen = false, IsClosable = true };
        var save = new Button { Content = L("Salvează datele", "Save credentials") };
        var authorize = new Button { Content = L("Autorizează Spotify", "Authorize Spotify") };
        var redirect = new TextBox { Header = L("Adresa după autorizare", "Address after authorization"),
            PlaceholderText = "http://127.0.0.1:8888/callback?..." };
        var finish = new Button { Content = L("Finalizează autorizarea", "Finish authorization") };
        var body = new StackPanel { Spacing = 12, Width = Math.Clamp(XamlRoot.Size.Width - 150, 240, 460) };
        body.Children.Add(feedback);
        body.Children.Add(Secondary(L("În Spotify Developer Dashboard, adaugă la Redirect URIs: http://127.0.0.1:8888/callback",
            "In Spotify Developer Dashboard, add this Redirect URI: http://127.0.0.1:8888/callback")));
        body.Children.Add(client); body.Children.Add(secretView); body.Children.Add(save);
        body.Children.Add(authorize);
        body.Children.Add(Secondary(L("După autorizare, browserul va afișa o eroare de conectare. Copiază adresa completă din bara lui aici.",
            "After authorization, the browser will show a connection error. Paste the complete address from its address bar here.")));
        body.Children.Add(redirect); body.Children.Add(finish);
        var dialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme,
            Title = DialogHeading.Create("\uE72E", L("Configurare Spotify", "Spotify setup")),
            Content = new ScrollViewer { MaxHeight = DialogBodyHeight(XamlRoot), Content = body }, CloseButtonText = L("Gata", "Done") };
        dialog.Resources["ContentDialogMaxWidth"] = 540;
        void Message(string text, bool error)
        {
            feedback.Message = text; feedback.Severity = error ? InfoBarSeverity.Error : InfoBarSeverity.Success; feedback.IsOpen = true;
        }
        async Task Run(Button button, Func<Task> action)
        {
            button.IsEnabled = false;
            try { await action(); }
            catch (Exception error) when (error is not OperationCanceledException) { Message(FriendlyError(error), true); }
            finally { button.IsEnabled = true; }
        }
        save.Click += async (_, _) => await Run(save, async () =>
        {
            await Post(_dialogToken, "/spotify/settings", ("client", client.Text.Trim()), ("secret", secret.Password.Trim()));
            secret.Password = "";
            Message(L("Datele au fost salvate pe ceas.", "Credentials saved on the clock."), false);
        });
        authorize.Click += async (_, _) => await Run(authorize, async () =>
        {
            var result = await ClockDeviceApi.PostForJsonAsync(_device, "/spotify/authorize", Form(), _dialogToken);
            var address = result.String("url");
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                !string.Equals(uri.Host, "accounts.spotify.com", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L("Adresă Spotify invalidă.", "Invalid Spotify address."));
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        });
        finish.Click += async (_, _) => await Run(finish, async () =>
        {
            if (!Uri.TryCreate(redirect.Text.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp ||
                uri.Host != "127.0.0.1" || uri.Port != 8888 || uri.AbsolutePath != "/callback")
                throw new InvalidOperationException(L("Introdu adresa completă de după autorizare.", "Enter the complete address after authorization."));
            var parameters = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Split('=', 2)).Where(part => part.Length == 2)
                .ToDictionary(part => Uri.UnescapeDataString(part[0]), part => Uri.UnescapeDataString(part[1]));
            if (!parameters.TryGetValue("code", out var code) || !parameters.TryGetValue("state", out var nonce))
                throw new InvalidOperationException(L("Autorizarea Spotify nu conține un cod valid.", "The Spotify authorization has no valid code."));
            await Post(_dialogToken, "/spotify/callback", ("code", code), ("state", nonce));
            redirect.Text = "";
            Message(L("Autorizarea este trimisă. Verifică starea Spotify în câteva secunde.",
                "Authorization sent. Check the Spotify status in a few seconds."), false);
        });
        _tileChildDialog = dialog;
        try { await dialog.ShowAsync(); }
        finally { secret.Password = ""; redirect.Text = ""; _tileChildDialog = null; }
    }
}
