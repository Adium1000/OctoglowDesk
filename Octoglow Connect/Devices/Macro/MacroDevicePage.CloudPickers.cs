using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Path = Microsoft.UI.Xaml.Shapes.Path;
using Windows.Foundation;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    // Samples are rasterized from the very same GFX font glyphs used by Cloud.
    // They are local and never change the selected device theme or send preview traffic.
    private FrameworkElement CloudFontPicker(ComboBox picker)
    {
        var sample = new Path { Fill = (Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"] };
        var swatch = new Button { Content = sample };
        void Refresh()
        {
            var raster = CloudFontSamples.Get(Selected(picker), false);
            sample.Data = CloudFontGeometry(raster);
            var scale = Math.Min(28d / raster.Width, 20d / raster.Height);
            sample.Width = raster.Width * scale; sample.Height = raster.Height * scale; sample.Stretch = Stretch.Fill;
        }
        picker.SelectionChanged += (_, _) => Refresh(); Refresh();
        var label = M("Previzualizare font", "Font preview");
        ToolTipService.SetToolTip(swatch, label); AutomationProperties.SetName(swatch, label);
        swatch.Click += async (_, _) => await ShowCloudFontPreviewAsync(picker);
        return ClockNativeSettingsPage.PreviewPicker(picker, swatch);
    }

    private static GeometryGroup CloudFontGeometry(CloudFontSamples.Sample sample)
    {
        var geometry = new GeometryGroup();
        for (var y = 0; y < sample.Height; y++) for (var x = 0; x < sample.Width; x++)
            if (sample.Pixel(x, y)) geometry.Children.Add(new RectangleGeometry { Rect = new Rect(x, y, 1, 1) });
        return geometry;
    }

    private async Task ShowCloudFontPreviewAsync(ComboBox source)
    {
        if (_cloudDialog is not null) return;
        var fonts = Choices(CloudFontChoices(), Selected(source));
        fonts.Header = M("Font", "Font"); fonts.Width = double.NaN; fonts.HorizontalAlignment = HorizontalAlignment.Stretch;
        var sample = new Path { Fill = (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"], Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 430, Margin = new Thickness(0, 20, 0, 12) };
        var content = new StackPanel { Spacing = 8, Children = { fonts, sample,
            Explanation(M("Mostră din fontul OLED. Previzualizarea nu modifică setările.", "A sample of the OLED font. Previewing does not change settings.")) } };
        void Refresh()
        {
            var raster = CloudFontSamples.Get(Selected(fonts), true);
            sample.Data = CloudFontGeometry(raster);
            var scale = Math.Min(2d, 430d / raster.Width); sample.Width = raster.Width * scale; sample.Height = raster.Height * scale;
        }
        fonts.SelectionChanged += (_, _) => Refresh(); Refresh();
        await ShowCloudDialogAsync(M("Previzualizare font", "Font preview"), "\uE8D2", content,
            applyText: M("Folosiți", "Use"), apply: () => SelectCloudChoice(source, Selected(fonts)));
    }

    private static void SelectCloudChoice(ComboBox box, int value) =>
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(item => (int)item.Tag == value);

    private FrameworkElement CloudScrollPicker(ComboBox picker, int theme)
    {
        var preview = new Button { Content = new FontIcon { Glyph = "\uE768", FontSize = 16,
            Foreground = (Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"] } };
        var label = M("Previzualizare scroll", "Scroll preview");
        ToolTipService.SetToolTip(preview, label); AutomationProperties.SetName(preview, label);
        preview.Click += async (_, _) => await ShowCloudScrollPreviewAsync(picker, theme);
        return ClockNativeSettingsPage.PreviewPicker(picker, preview);
    }

    private async Task ShowCloudScrollPreviewAsync(ComboBox source, int theme)
    {
        if (_cloudDialog is not null) return;
        var appearance = _configuration!.Studio.Appearance[theme];
        var choices = Choices(CloudScrollChoices(), Selected(source));
        choices.Header = M("Tip scroll", "Scroll Type"); choices.Width = double.NaN;
        var speed = new TextBlock { Text = M($"Viteză scroll: {appearance[3]} px/s", $"Scroll speed: {appearance[3]} px/s"), Opacity = .72 };
        var bitmap = new WriteableBitmap(128, 32);
        var image = new Image { Source = bitmap, Width = 384, Height = 96, MaxWidth = 430, Stretch = Stretch.Uniform };
        var content = new StackPanel { Spacing = 12, Children = { choices, speed,
            new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8),
                Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"], Child = image } } };
        var sample = CloudFontSamples.Get(appearance[0], true);
        var bytes = new byte[128 * 32 * 4];
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        void Draw()
        {
            Array.Clear(bytes);
            var mode = Selected(choices);
            var icon = appearance[1] == 0;
            var inset = icon ? 26 : 0;
            var movingIcon = mode >= 2;
            var width = sample.Width + (movingIcon ? inset : 0);
            var viewport = movingIcon ? 128 : 128 - inset;
            var travel = Math.Max(0, (elapsed.Elapsed.TotalMilliseconds - 1000) * appearance[3] / 1000);
            var distance = Math.Max(0, width - viewport);
            var phase = (int)travel % (distance * 2 + 56);
            var bounce = phase < distance ? phase : phase < distance + 28 ? distance : phase < distance * 2 + 28 ? distance * 2 + 28 - phase : 0;
            var offset = distance == 0 ? 0 : mode % 2 == 1 ? (int)travel % (width + 32) : bounce;
            void Pixel(int x, int y)
            {
                if (x is < 0 or >= 128 || y is < 0 or >= 32) return;
                var p = (y * 128 + x) * 4; bytes[p] = bytes[p + 1] = bytes[p + 2] = bytes[p + 3] = 255;
            }
            var textX = inset - offset;
            void Text(int left)
            {
                for (var y = 0; y < sample.Height; y++) for (var x = 0; x < sample.Width; x++)
                    if (sample.Pixel(x, y) && (movingIcon || left + x >= inset)) Pixel(left + x, (32 - sample.Height) / 2 + y);
            }
            Text(textX);
            if (mode % 2 == 1 && offset > 0) Text(textX + width + 32);
            if (icon)
            {
                var left = movingIcon ? -offset : 0;
                for (var y = 7; y < 25; y++) for (var x = 7; x <= 7 + Math.Min(y - 7, 24 - y); x++) Pixel(left + x, y);
            }
            using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(bytes);
            bitmap.Invalidate();
        }
        choices.SelectionChanged += (_, _) => elapsed.Restart();
        timer.Tick += (_, _) => Draw(); Draw(); timer.Start();
        try
        {
            await ShowCloudDialogAsync(M("Previzualizare scroll", "Scroll preview"), "\uE8AB", content,
                M("Previzualizarea nu modifică setările.", "Previewing does not change settings."), M("Folosiți", "Use"),
                () => SelectCloudChoice(source, Selected(choices)));
        }
        finally { timer.Stop(); }
    }
}
