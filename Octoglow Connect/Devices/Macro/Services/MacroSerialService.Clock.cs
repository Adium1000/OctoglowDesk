namespace OctoglowSender.Devices.Macro.Services;

internal sealed partial class MacroSerialService
{
    // Runs independently of the visible page. Configuration is read again after
    // resets/imports and synchronization never writes the board's EEPROM.
    private async Task SyncCloudClockAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!_restoring)
                {
                    var config = await ReadConfigurationAsync(token);
                    if (config.InternetAccess) await SendClockTimeAsync(token);
                }
                await Task.Delay(TimeSpan.FromSeconds(30), token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception error)
            {
                AppLog.Write($"[CLOUD CLOCK] {error.Message}");
                try { await Task.Delay(TimeSpan.FromSeconds(30),token); }
                catch (OperationCanceledException) { break; }
            }
        }
    }
    private Task<IReadOnlyList<string>> SendClockTimeAsync(CancellationToken token)
    {
        var now=DateTime.Now;
        if(_cloudState?.Studio.Supported==true) {
            var localEpoch=new DateTimeOffset(DateTime.SpecifyKind(now,DateTimeKind.Utc)).ToUnixTimeSeconds();
            return CommandAsync($"OTIME {localEpoch}",token);
        }
        return CommandAsync($"TIME {now.Hour} {now.Minute} {now.Second}",token);
    }
    internal async Task SaveInternetAccessAsync(bool enabled)
    {
        await CommandAsync($"INTERNET {(enabled ? 1 : 0)}",_stop.Token);
        if (enabled) {
            try { await SendClockTimeAsync(_stop.Token); }
            catch(Exception error) { AppLog.Write($"[CLOUD CLOCK] Sync will retry: {error.Message}"); }
        }
    }
}
