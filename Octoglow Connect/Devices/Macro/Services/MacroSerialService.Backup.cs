using OctoglowSender.Devices.Macro.Models;

namespace OctoglowSender.Devices.Macro.Services;

internal sealed partial class MacroSerialService
{
    internal bool SupportsBackupRestore => Volatile.Read(ref _protocolLevel) >= 12;

    internal async Task<MacroBackupDocument> ExportBackupAsync(string deviceKey)
    {
        var lines = await CommandAsync("DUMP", _stop.Token);
        MacroConfigurationParser.Parse(lines);
        return new MacroBackupDocument { DeviceModel = IsCloud ? "cloud" : "macro", DeviceKey = deviceKey, DeviceConfiguration = lines.ToList(),
            FirmwareVersion = FirmwareVersion, Host = MacroHostStore.Snapshot(), PreviewFraction = ConfigStore.Load().MacroPreviewFraction };
    }

    internal async Task<MacroConfiguration> FactoryResetAsync(string deviceKey, string recoveryPath)
    {
        if (!SupportsBackupRestore) throw new InvalidOperationException(AppStrings.IsEnglish
            ? "Update the Macro firmware for safe factory reset."
            : "Actualizează firmware-ul Macro pentru resetarea sigură.");
        await _commandGate.WaitAsync(_stop.Token);
        _restoring = true;
        var began = false;
        var commitAttempted = false;
        var hostChanged = false;
        MacroHostSettings? previousHost = null;
        try
        {
            var previousLines = await CommandCoreAsync("DUMP", _stop.Token);
            MacroConfigurationParser.Parse(previousLines);
            previousHost = MacroHostStore.Snapshot();
            var recovery = new MacroBackupDocument { DeviceModel = IsCloud ? "cloud" : "macro", DeviceKey = deviceKey, FirmwareVersion = FirmwareVersion,
                DeviceConfiguration = previousLines.ToList(), Host = previousHost,
                PreviewFraction = ConfigStore.Load().MacroPreviewFraction };
            Directory.CreateDirectory(Path.GetDirectoryName(recoveryPath)!);
            // The recovery copy must exist before the device is changed.
            await File.WriteAllTextAsync(recoveryPath, MacroBackup.Encode(recovery), _stop.Token);

            await CommandCoreAsync("BEGINCFG", _stop.Token);
            began = true;
            await CommandCoreAsync("RESET", _stop.Token);
            var verified = MacroConfigurationParser.Parse(await CommandCoreAsync("DUMP", _stop.Token));
            if (!MacroFactoryReset.MatchesDefaults(verified, IsCloud))
                throw new InvalidDataException(AppStrings.IsEnglish
                    ? "The device did not report factory defaults."
                    : "Dispozitivul nu a raportat valorile implicite.");

            var resetHost = MacroHostStore.Snapshot();
            MacroFactoryReset.ClearDeviceOverrides(resetHost, deviceKey, DeviceId);
            MacroHostStore.Restore(resetHost);
            hostChanged = true;
            commitAttempted = true;
            await CommandCoreAsync("COMMITCFG", _stop.Token);
            if(IsCloud)_cloudState=verified;
            return verified;
        }
        catch (Exception error)
        {
            if (commitAttempted)
                throw new IOException((AppStrings.IsEnglish
                    ? "The reset could not be confirmed. Reconnect Macro and check its settings. Recovery backup: "
                    : "Resetarea nu a putut fi confirmată. Reconectează Macro și verifică setările. Backup de recuperare: ") + recoveryPath, error);
            if (hostChanged && previousHost is not null) MacroHostStore.Restore(previousHost);
            if (began)
            {
                try { await CommandCoreAsync("ABORTCFG", _stop.Token); }
                catch { /* Firmware rolls back after timeout or power cycle. */ }
            }
            throw;
        }
        finally { _restoring = false; _commandGate.Release(); }
    }

    internal async Task<MacroConfiguration> RestoreBackupAsync(MacroBackupDocument backup, string deviceKey, string recoveryPath)
    {
        // Validate again at the write boundary, even when the caller already displayed a preview.
        backup = MacroBackup.Decode(MacroBackup.Encode(backup));
        if (backup.DeviceModel != (IsCloud ? "cloud" : "macro"))
            throw new InvalidDataException(AppStrings.IsEnglish ? "This backup belongs to a different Macro model." : "Această copie aparține altui model Macro.");
        var requested = MacroBackup.PrepareRestore(backup);
        if (!SupportsBackupRestore) throw new InvalidOperationException(AppStrings.IsEnglish ?
            "Install the new Macro 0.2 firmware with safe backup restore support first." :
            "Instalează mai întâi noul firmware Macro 0.2 cu suport pentru restaurare sigură.");
        await _commandGate.WaitAsync(_stop.Token);
        _restoring = true;
        var began = false;
        var commitAttempted = false;
        var hostChanged = false;
        MacroHostSettings? previousHost = null;
        var previousPreview = ConfigStore.Load().MacroPreviewFraction;
        try
        {
            var previousLines = await CommandCoreAsync("DUMP", _stop.Token);
            var previousConfig = MacroConfigurationParser.Parse(previousLines);
            if (requested.HasLightingCapabilities && previousConfig.HasLightingCapabilities &&
                (requested.HasSingleLed != previousConfig.HasSingleLed || requested.HasRgb5v != previousConfig.HasRgb5v || requested.HasAddressableLeds != previousConfig.HasAddressableLeds))
                throw new InvalidDataException(AppStrings.IsEnglish ? "The backup uses different lighting hardware." : "Copia folosește altă configurație hardware de iluminare.");
            if (requested.SupportsOled && !previousConfig.SupportsOled) throw new InvalidDataException("Update Cloud firmware before restoring OLED settings.");
            if (requested.OledMaxTheme > previousConfig.OledMaxTheme) throw new InvalidDataException("Update Cloud firmware before restoring new OLED themes.");
            if(requested.SupportsSeparateColors && !previousConfig.SupportsSeparateColors) throw new InvalidDataException("Update firmware before restoring separate colors.");
            if(requested.SupportsCloudPlus && !previousConfig.SupportsCloudPlus)throw new InvalidDataException("Update Cloud firmware before restoring per-tab OLED themes.");
            if(requested.SupportsTileManager&&!previousConfig.SupportsTileManager)throw new InvalidDataException(AppStrings.IsEnglish?"Update Cloud firmware before restoring priority tiles.":"Actualizează firmware-ul Cloud înainte de restaurarea tile-urilor prioritare.");
            if(previousConfig.SupportsTileManager&&!requested.SupportsTileManager){requested.SupportsTileManager=true;requested.PriorityTileMask=7;}
            if(requested.Studio.FontSizesSupported&&!previousConfig.Studio.FontSizesSupported)throw new InvalidDataException(AppStrings.IsEnglish ? "Update Cloud firmware before restoring font sizes." : "Actualizează firmware-ul Cloud înainte de restaurarea dimensiunilor fontului.");
            if(previousConfig.Studio.FontSizesSupported&&!requested.Studio.FontSizesSupported)requested.Studio.FontSizesSupported=true;
            if(requested.Studio.AppearanceSupported&&!previousConfig.Studio.AppearanceSupported)throw new InvalidDataException(AppStrings.IsEnglish ? "Update Cloud firmware before restoring display settings." : "Actualizează firmware-ul Cloud înainte de restaurarea setărilor de afișare.");
            if(previousConfig.Studio.AppearanceSupported&&!requested.Studio.AppearanceSupported){requested.Studio.AppearanceSupported=true;requested.Studio.Appearance[9][0]=requested.Studio.Options[9][2];}
            if(requested.Studio.ManagerSupported&&!previousConfig.Studio.ManagerSupported)throw new InvalidDataException(AppStrings.IsEnglish ? "Update Cloud firmware before restoring these tile settings." : "Actualizează firmware-ul Cloud înainte de restaurarea acestor setări de tile-uri.");
            if(previousConfig.Studio.ManagerSupported&&!requested.Studio.ManagerSupported)requested.Studio.ManagerSupported=true;
            if(requested.Studio.Mode>previousConfig.VoiceModeMax)throw new InvalidDataException(AppStrings.IsEnglish ? "Update Cloud firmware before restoring this audio visualization." : "Actualizează firmware-ul Cloud înainte de a restaura acest vizualizator audio.");
            requested.VoiceModeMax=previousConfig.VoiceModeMax;
            if(previousConfig.SupportsCloudPlus){requested.SupportsCloudPlus=true;requested.HasTouchSensor=previousConfig.HasTouchSensor;}
            // Upgrade legacy backups to the current device's optional fields.
            if(previousConfig.SupportsSeparateColors && !requested.SupportsSeparateColors){
                for(var t=1;t<=5;t++)requested.SetExternalColor(t,requested.GetTabColor(t));
                requested.SupportsSeparateColors=true;
            }
            if(previousConfig.Studio.Supported && !requested.Studio.Supported){
                requested.Studio.EnableDefaults();requested.SupportsOled=true;requested.OledMaxTheme=20;
                if(requested.OledTheme==7)requested.OledTheme=0;
            }
            if (previousConfig.HasEncoder != requested.HasEncoder)
                throw new InvalidDataException(AppStrings.IsEnglish ? "This backup is for a different Macro layout." : "Backup-ul aparține unui Macro cu altă configurație fizică de taste.");
            if (requested.SupportsHoldActions && !previousConfig.SupportsHoldActions)
                throw new InvalidDataException("Update the Macro firmware before restoring hold actions.");
            previousHost = MacroHostStore.Snapshot();
            var recovery = new MacroBackupDocument { DeviceModel = IsCloud ? "cloud" : "macro", DeviceKey = deviceKey, FirmwareVersion = FirmwareVersion,
                DeviceConfiguration = previousLines.ToList(), Host = previousHost, PreviewFraction = previousPreview };
            Directory.CreateDirectory(Path.GetDirectoryName(recoveryPath)!);
            // Do not touch the device if the recovery copy cannot be saved.
            await File.WriteAllTextAsync(recoveryPath, MacroBackup.Encode(recovery), _stop.Token);
            await CommandCoreAsync("BEGINCFG", _stop.Token);
            began = true;
            foreach (var command in MacroBackup.RestoreCommands(requested, previousConfig.SupportsHoldActions))
                await CommandCoreAsync(command, _stop.Token);
            var verified = MacroConfigurationParser.Parse(await CommandCoreAsync("DUMP", _stop.Token));
            if (!MacroBackup.RestoreCommands(requested, previousConfig.SupportsHoldActions).SequenceEqual(MacroBackup.RestoreCommands(verified, previousConfig.SupportsHoldActions)))
                throw new InvalidDataException("The staged configuration did not match the backup.");
            // Keep legacy per-device overrides usable when restoring onto a replacement board.
            if (backup.DeviceKey.Length != 0 && deviceKey.Length != 0 && backup.DeviceKey != deviceKey &&
                backup.Host.ToneNames.TryGetValue(backup.DeviceKey, out var names))
                backup.Host.ToneNames[deviceKey] = (string?[])names.Clone();
            MacroHostStore.Restore(backup.Host);
            hostChanged = true;
            ConfigStore.Update(config => config.MacroPreviewFraction = backup.PreviewFraction);
            commitAttempted = true;
            await CommandCoreAsync("COMMITCFG", _stop.Token);
            if(IsCloud)_cloudState=verified;
            return verified;
        }
        catch (Exception error)
        {
            if (commitAttempted)
                throw new IOException((AppStrings.IsEnglish ?
                    "The final save could not be confirmed. Reconnect Macro and check its settings before retrying. Recovery backup: " :
                    "Salvarea finală nu a putut fi confirmată. Reconectează Macro și verifică setările înainte să reîncerci. Backup de recuperare: ") + recoveryPath, error);
            if (hostChanged && previousHost is not null)
            {
                MacroHostStore.Restore(previousHost);
                ConfigStore.Update(config => config.MacroPreviewFraction = previousPreview);
            }
            if (began)
            {
                try { await CommandCoreAsync("ABORTCFG", _stop.Token); }
                catch { /* Firmware rolls back automatically after 30 seconds or a power cycle. */ }
            }
            throw;
        }
        finally { _restoring = false; _commandGate.Release(); }
    }
}
