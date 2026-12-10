using Microsoft.UI.Xaml.Controls;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private void BuildVolumeContent(ClockDeviceState state)
    {
        var duration = NewSlider(1, 10, Math.Clamp(state.Int("volumeDuration", 3), 1, 10), 180);
        duration.StepFrequency = 1;
        duration.IsEnabled = state.Has("volumeDuration");
        duration.ValueChanged += (_, args) => QueueSetting("volumeDuration", Str((int)Math.Round(args.NewValue)), 200);
        Add(SettingsCard("\uE823", L("Timp afișare", "Display time"),
            L("Cât timp rămâne volumul pe ecran după ultima schimbare.", "How long the volume stays on screen after the last change."),
            SliderWithValue(duration, v => $"{Math.Round(v)} s")));
        var adaptive = Toggle(state.Bool("volumeAdaptiveIcon", true));
        adaptive.Toggled += (_, _) => QueueSetting("volumeAdaptiveIcon", adaptive.IsOn ? "1" : "0");
        Add(SettingsCard("\uE767", L("Iconiță după ieșirea audio", "Follow the audio output icon"),
            L("Alege iconița în funcție de ieșirea audio.", "Choose the icon for the audio output."), adaptive));
    }
}
