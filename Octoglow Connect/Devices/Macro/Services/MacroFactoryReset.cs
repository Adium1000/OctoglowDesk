using OctoglowSender.Devices.Macro.Models;

namespace OctoglowSender.Devices.Macro.Services;

internal static class MacroFactoryReset
{
    // Keep host application paths and device integrations. Clear only cached
    // device-specific appearance and tone overrides that could otherwise be
    // copied back to the Macro after its firmware has been reset.
    internal static void ClearDeviceOverrides(MacroHostSettings settings, string deviceKey, string? deviceId = null)
    {
        if (!string.IsNullOrEmpty(deviceKey)) settings.ToneNames.Remove(deviceKey);
        if (!string.IsNullOrEmpty(deviceId)) settings.DeviceTabs?.Remove(deviceId);
        if (deviceId is null || MacroSerialBus.PresentCount <= 1)
        {
            settings.LastTabCount = 1;
            settings.TabAppearances.Clear();
            settings.PendingTabAppearanceSync = false;
        }
    }

    internal static bool MatchesDefaults(MacroConfiguration c, bool cloud = false)
    {
        if(c.Studio.FontSizesSupported&&!c.Studio.FontSizes.SelectMany(a=>a).SequenceEqual(new[]{16,7,18,7,18,7}))return false;
        if(c.SupportsTileManager && c.PriorityTileMask!=7)return false;
        if(c.Studio.AppearanceSupported&&(c.Studio.Icons.Any(i=>i!=0)||c.Studio.Appearance.Where((v,i)=>!v.SequenceEqual(new[]{i is 18 or 19?3:0,0,1,28,0,50})).Any()))return false;
        if(c.Studio.ManagerSupported&&(c.Studio.TilePresence!=7||!c.Studio.TileOrder.SequenceEqual(new[]{2,1,4})||c.Studio.MediaSensitivity!=50||c.Studio.VoiceSensitivity!=50))return false;
        if(c.SupportsCloudPlus && c.TabOledThemes.Any(t=>t!=255))return false;
        if(c.Studio.Supported && (c.Studio.Brightness!=100 || c.Studio.Mask!=0 || c.Studio.FrameCount!=1 || c.Studio.Delay!=200 || c.Studio.Frames.Any(f=>f.Any(b=>b!=0)) || c.Studio.Options.Where((o,i)=>o[0]!=100 || o[1]!=0 || o[2]!=(i==3?1:0) || o[3]!=0).Any()))return false;
        if(c.SupportsSeparateColors && Enumerable.Range(1,5).Any(t=>c.GetExternalColor(t)!=MacroRgbColor.Default))return false;
        if (c.SupportsOled && (c.OledTheme != 0 || !c.OledPixelShift || c.InternetAccess)) return false;
        if (c.TabCount != 1 || c.ActiveTab != 1 || c.LedEffect != 0 ||
            c.LightingEnabled != (!c.HasLightingCapabilities || c.HasExternalOutput || c.HasAddressableLeds) || !c.BuzzerEnabled || c.BuzzerVolume != 100 ||
            c.LedBrightness != 100 || c.AddressableBrightness != 100 ||
            c.LedOutputMode != (c.HasLightingCapabilities ? (c.HasAddressableLeds ? (c.HasExternalOutput ? MacroLedOutputMode.Combined : MacroLedOutputMode.AddressableOnly) : MacroLedOutputMode.ExternalOnly) : (cloud ? MacroLedOutputMode.ExternalOnly : MacroLedOutputMode.Combined)) || c.TonePack != 0)
            return false;

        for (var tab = 1; tab <= MacroConfiguration.MaxTabs; tab++)
        {
            if (c.GetTabColor(tab) != MacroRgbColor.Default || c.GetTabEffect(tab) != 0 ||
                c.GetTabRgbEffect(tab) != 0 || c.GetTabTonePack(tab) != 0 ||
                c.GetTabIcon(tab) != 0 || c.GetTabName(tab).Length != 0) return false;

            foreach (var slot in MacroConfiguration.Slots)
            {
                MacroAction expected = default;
                if (tab == 1)
                    expected = slot switch
                    {
                        "b1" => new(MacroActionType.Media, Value: 0xB6),
                        "b2" => new(MacroActionType.Media, Value: 0xCD),
                        "b3" => new(MacroActionType.Media, Value: 0xB5),
                        "b4" when !cloud => new(MacroActionType.Key, Modifiers: 8, Key1: 15),
                        "b5" when !cloud => new(MacroActionType.Key, Modifiers: 8, Key1: 70),
                        "b6" when !cloud => new(MacroActionType.Key, Modifiers: 3, Key1: 41),
                        "b7" when !cloud => new(MacroActionType.Key, Modifiers: 8, Key1: 7),
                        "knob" when c.HasEncoder => new(MacroActionType.Media, Value: 0xE2),
                        "cw" when c.HasEncoder => new(MacroActionType.Media, Value: 0xE9),
                        "ccw" when c.HasEncoder => new(MacroActionType.Media, Value: 0xEA),
                        _ => default
                    };
                if (c.Get(tab, slot) != expected) return false;
                if (c.SupportsHoldActions && MacroConfiguration.Slots.Take(8).Contains(slot))
                {
                    var systemHold = slot == "b7" || (slot == "knob" && c.HasEncoder);
                    if (c.GetHold(tab, slot) != new MacroAction(systemHold ? MacroActionType.SystemHold : MacroActionType.None))
                        return false;
                }
            }
        }

        for (var pack = 1; pack <= MacroConfiguration.CustomTonePacks; pack++)
        {
            if (c.GetCustomToneName(pack).Length != 0) return false;
            for (var tone = 0; tone < MacroConfiguration.ToneEvents; tone++)
                if (c.GetCustomTone(pack, tone) != 0) return false;
        }
        return true;
    }
}
