using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private void BindCommittedVolume(Slider slider, TextBlock label, Func<int, Task> send, Action<int> preview)
    {
        var config = _configuration;
        var confirmed = (int)slider.Value;
        var pointerDown = false;
        var running = false;
        var pending = false;
        var timer = DispatcherQueue.CreateTimer();
        timer.IsRepeating = false;
        timer.Interval = TimeSpan.FromMilliseconds(250);
        async void Commit()
        {
            timer.Stop();
            if (pointerDown || !_isLoaded || !ReferenceEquals(config, _configuration)) return;
            pending = true;
            if (running) return;
            running = true;
            try
            {
                while (pending && !pointerDown && ReferenceEquals(config, _configuration))
                {
                    pending = false;
                    var value = (int)Math.Round(slider.Value);
                    if (value == confirmed) continue;
                    await send(value);
                    confirmed = value;
                }
            }
            catch (Exception error)
            {
                slider.Value = confirmed;
                label.Text = $"{confirmed}%";
                preview(confirmed);
                pending = false;
                ShowMacroMessage(InfoBarSeverity.Error, error.Message);
            }
            finally { running = false; }
        }
        timer.Tick += (_, _) => Commit();
        slider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) =>
        { pointerDown = true; timer.Stop(); }), true);
        slider.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) =>
        { pointerDown = false; Commit(); }), true);
        slider.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) =>
        { pointerDown = false; Commit(); }), true);
        slider.ValueChanged += (_, _) =>
        {
            var value = (int)Math.Round(slider.Value);
            label.Text = $"{value}%";
            preview(value);
            if (!pointerDown) { timer.Stop(); timer.Start(); }
        };
        slider.Unloaded += (_, _) => timer.Stop();
    }

    private void AnimateLightingOptions()
    {
        if (!MotionSettings.AnimationsEnabled) return;
        // Keep the output picker still; animate only the dependent controls.
        foreach (var child in ContentHost.Children.OfType<FrameworkElement>().Skip(2))
        {
            child.Opacity = 0;
            child.Translation = new Vector3(0, 12, 0);
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!_isLoaded || !ContentHost.Children.Contains(child)) return;
                child.OpacityTransition = new ScalarTransition { Duration = ClockNativeSettingsPage.NavigationAnimation };
                child.TranslationTransition = new Vector3Transition { Duration = ClockNativeSettingsPage.NavigationAnimation };
                child.Opacity = 1;
                child.Translation = Vector3.Zero;
            });
        }
    }

    private async Task FadeLightingOptionsAsync()
    {
        if (!MotionSettings.AnimationsEnabled) return;
        foreach (var child in ContentHost.Children.OfType<FrameworkElement>().Skip(2))
        {
            child.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(120) };
            child.Opacity = 0;
        }
        await Task.Delay(120);
    }
}
