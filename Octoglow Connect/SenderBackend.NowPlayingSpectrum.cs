using System.Text.Json;

namespace OctoglowSender;

public partial class SenderBackend
{
    private readonly SemaphoreSlim _spectrumChanged = new(0, 1);
    private volatile bool _spectrumMediaActive;

    private void NotifySpectrumPlayback(bool active)
    {
        _spectrumMediaActive = active;
        try { _spectrumChanged.Release(); } catch (SemaphoreFullException) { }
    }

    private async Task NowPlayingSpectrumLoopAsync(CancellationToken token)
    {
        VoicemeeterCapture? capture = null;
        AudioCapture.MasterVolume? output = null;
        var nextState = DateTime.MinValue;
        var nextError = DateTime.MinValue;
        bool enabled = false, remoteActive = false;
        try
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (DateTime.UtcNow >= nextState)
                    {
                        nextState = DateTime.UtcNow.AddSeconds(2);
                        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                        deadline.CancelAfter(TimeSpan.FromSeconds(2));
                        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/npvisualizerstate");
                        if (!string.IsNullOrWhiteSpace(_sessionCookie)) request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
                        using var response = await _http.SendAsync(request, deadline.Token);
                        if ((int)response.StatusCode == 404)
                        {
                            enabled = remoteActive = false;
                            nextState = DateTime.UtcNow.AddSeconds(15);
                        }
                        else if ((int)response.StatusCode == 401)
                        {
                            enabled = false;
                            await LoginAsync(token, retries: 1, delaySeconds: 1);
                        }
                        else if (response.IsSuccessStatusCode)
                        {
                            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
                            enabled = json.RootElement.GetProperty("enabled").GetBoolean();
                            remoteActive = json.RootElement.GetProperty("active").GetBoolean();
                        }
                        else enabled = false;
                        if (enabled)
                        {
                            var endpoint = AudioCapture.ReadMasterVolume(output);
                            if (endpoint?.Endpoint != output?.Endpoint) { capture?.Dispose(); capture = null; }
                            output = endpoint;
                        }
                    }
                    if (!enabled)
                    {
                        capture?.Dispose(); capture = null;
                        await _spectrumChanged.WaitAsync(TimeSpan.FromMilliseconds(250), token);
                        continue;
                    }
                    // Keep the input warm while this feature is enabled. Playback
                    // events wake the sender immediately; no two-second active poll
                    // or fresh WASAPI startup is needed at the beginning of a song.
                    if (capture?.IsCapturing != true)
                    {
                        capture?.Dispose();
                        capture = VoicemeeterCapture.TryStartDefaultOutput();
                    }
                    if (!_spectrumMediaActive && !remoteActive)
                    {
                        await _spectrumChanged.WaitAsync(TimeSpan.FromMilliseconds(250), token);
                        continue;
                    }
                    var levels = capture?.BuildCloudLevels();
                    var bars = new byte[8];
                    if (levels is not null && output?.Muted != true)
                        for (int i = 0; i < 8; i++)
                            bars[i] = Math.Max(Math.Max(levels[i*2], levels[i*2+1]), Math.Max(levels[16+i*2], levels[17+i*2]));
                    using var send = CancellationTokenSource.CreateLinkedTokenSource(token);
                    send.CancelAfter(TimeSpan.FromMilliseconds(800));
                    using var reply = await PostAuthenticatedAsync("/nplevels", new() { ["levels"] = Convert.ToHexString(bars) }, send.Token);
                    reply.EnsureSuccessStatusCode();
                    await _spectrumChanged.WaitAsync(TimeSpan.FromMilliseconds(125), token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
                {
                    // A busy clock or a brief Wi-Fi interruption must not restart
                    // loopback capture; the next request uses fresh audio samples.
                    if (DateTime.UtcNow >= nextError)
                    {
                        AppLog.Write($"[NOW PLAYING SPECTRUM] Temporary connection error: {error.Message}");
                        nextError = DateTime.UtcNow.AddSeconds(30);
                    }
                    await Task.Delay(250, token);
                }
                catch (Exception error)
                {
                    if (DateTime.UtcNow >= nextError)
                    {
                        AppLog.Write($"[NOW PLAYING SPECTRUM] {error.Message}");
                        nextError = DateTime.UtcNow.AddSeconds(30);
                    }
                    enabled = false; capture?.Dispose(); capture = null;
                    nextState = DateTime.MinValue;
                    await Task.Delay(1000, token);
                }
            }
        }
        finally { capture?.Dispose(); }
    }
}
