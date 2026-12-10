namespace OctoglowSender;

public sealed partial class DeviceHubService
{
    // Light Duo stores its own encrypted native sessions. It never replaces
    // the Clock's account, settings, session or running telemetry backend.
    public void RememberLightDuo(DeviceDescriptor device)
    {
        if (device.Kind != DeviceKind.LightDuo || string.IsNullOrWhiteSpace(device.Address)) return;
        ConfigStore.Update(config =>
        {
            var saved = config.LightDuoDevices.FirstOrDefault(light => light.Id == device.Id);
            if (saved is null)
            {
                saved = new LightDuoSavedDevice { Id = device.Id };
                config.LightDuoDevices.Add(saved);
            }
            saved.Address = device.Address;
            saved.Port = device.Port;
        });
        lock (_gate)
        {
            _devices[device.Id] = device;
            _nearbyClocks.Remove(device.Id);
            _unconfiguredClocks.Remove(device.Id);
        }
        DevicesChanged?.Invoke(this, EventArgs.Empty);
        CandidatesChanged?.Invoke(this, EventArgs.Empty);
        _ = RefreshAsync();
    }

    public async Task<DeviceDescriptor> ResolveManualAsync(DeviceDescriptor device)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            var endpoint = await _clockDiscovery.ProbeAddressAsync(device.Address ?? "", device.Port, timeout.Token);
            return endpoint?.Kind == DeviceKind.LightDuo ? DescribeLight(endpoint) : device;
        }
        catch (OperationCanceledException) { return device; }
    }

    private void RememberSavedLights(AppConfig config)
    {
        lock (_gate)
        {
            foreach (var saved in config.LightDuoDevices)
            {
                if (config.HideDisconnectedWifiDevices || _devices.ContainsKey(saved.Id)) continue;
                _devices[saved.Id] = DeviceDescriptor.LightDuo(saved.Id.Replace("light-duo:", ""),
                    saved.Address, saved.Port, false, $"{saved.Address}:{saved.Port}");
            }
        }
    }

    private void ApplyLightDuoResults(AppConfig config, IReadOnlyList<DeskClockEndpoint> endpoints, bool fullScan)
    {
        var remembered = config.LightDuoDevices.ToDictionary(light => light.Id, StringComparer.OrdinalIgnoreCase);
        var changed = false;
        var moved = new List<(LightDuoSavedDevice Saved, DeskClockEndpoint Found)>();
        lock (_gate)
        {
            foreach (var saved in config.LightDuoDevices)
            {
                var found = endpoints.FirstOrDefault(endpoint => string.Equals(endpoint.Id, saved.Id, StringComparison.OrdinalIgnoreCase));
                if (found is not null)
                {
                    _clockMissCounts[saved.Id] = 0;
                    var descriptor = DescribeLight(found);
                    if (!_devices.TryGetValue(saved.Id, out var old) || old.Detail != descriptor.Detail || old.IsOnline != descriptor.IsOnline)
                        changed = true;
                    _devices[saved.Id] = descriptor;
                    if (saved.Address != found.Address || saved.Host != (found.HostName ?? "")) moved.Add((saved, found));
                }
                else
                {
                    var misses = _clockMissCounts.GetValueOrDefault(saved.Id) + 1;
                    _clockMissCounts[saved.Id] = misses;
                    if (misses < ClockMissesBeforeOffline) continue;
                    if (config.HideDisconnectedWifiDevices) changed |= _devices.Remove(saved.Id);
                    else if (_devices.TryGetValue(saved.Id, out var previous) && previous.IsOnline)
                    {
                        _devices[saved.Id] = previous with { IsOnline = false };
                        changed = true;
                    }
                }
            }
            if (fullScan)
            {
                foreach (var found in endpoints.Where(endpoint => !remembered.ContainsKey(endpoint.Id)))
                {
                    // Unconfigured Light Duos also open: their real OOBE is
                    // handled natively by LightDuoPage instead of a Clock login dialog.
                    _nearbyClocks[found.Id] = DescribeLight(found);
                }
            }
        }
        if (moved.Count > 0)
        {
            ConfigStore.Update(latest =>
            {
                foreach (var (saved, found) in moved)
                {
                    var current = latest.LightDuoDevices.FirstOrDefault(light => light.Id == saved.Id);
                    if (current is null || current.Address != saved.Address) continue;
                    current.Address = found.Address;
                    current.Port = found.Port;
                    current.Host = found.HostName ?? "";
                }
            });
        }
        if (changed) DevicesChanged?.Invoke(this, EventArgs.Empty);
        if (fullScan) CandidatesChanged?.Invoke(this, EventArgs.Empty);
    }

    private static DeviceDescriptor DescribeLight(DeskClockEndpoint endpoint) =>
        DeviceDescriptor.LightDuo(endpoint.DeviceId ?? $"{endpoint.Address}:{endpoint.Port}", endpoint.Address, endpoint.Port,
            true, $"{endpoint.HostName ?? "Octoglow Light Duo"} · {endpoint.Address}:{endpoint.Port}");
}
