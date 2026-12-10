using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private int _cloudPaw;
    private DispatcherTimer? _cloudEffectsTimer;
    private readonly CloudEffectPreview _cloudEffects = new();
    private readonly System.Diagnostics.Stopwatch _cloudEffectsTime = System.Diagnostics.Stopwatch.StartNew();
    private void RenderCloudEffects()
    {
        if(_configuration?.Studio.Supported==true){UpdateStudioPreview();return;}
        var theme = _configuration?.OledTheme ?? 0;
        if (!_isLoaded || !IsCloud || theme < 3) { _cloudEffectsTimer?.Stop();return; }
        if (theme==9) {
            if (CloudThemeCanvas.Children.FirstOrDefault() is not TextBlock) {
                CloudThemeCanvas.Children.Clear();
                CloudThemeCanvas.Children.Add(new TextBlock { FontFamily=new FontFamily("Consolas"),FontSize=22,Foreground=new SolidColorBrush(Microsoft.UI.Colors.White),Width=128,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,3,0,0) });
            }
            ((TextBlock)CloudThemeCanvas.Children[0]).Text = _serial.IsConnected ? DateTime.Now.ToString("HH:mm:ss") : "--:--:--";
        } else {
            if (CloudThemeCanvas.Children.FirstOrDefault() is not Image image || image.Source != _cloudEffects.Bitmap) {
                CloudThemeCanvas.Children.Clear();
                CloudThemeCanvas.Children.Add(new Image { Width=128,Height=32,Source=_cloudEffects.Bitmap,Stretch=Stretch.Fill });
            }
            _cloudEffects.Render(theme,_cloudEffectsTime.Elapsed.TotalSeconds % 3600);
        }
    }
    private void OnCloudBongoFrame(int frame) => DispatcherQueue.TryEnqueue(() =>
    {
        if (_isLoaded && IsCloud && _configuration?.Studio.Supported != true && _configuration?.OledTheme == 1)
            RenderCloudThemePreview(null);
    });
    private TranslateTransform? _cloudTabTranslation;
    private Storyboard? _cloudTabAnimation;
    private int _cloudPreviewTheme = -1;

    private void RenderCloudThemePreview(string? slot)
    {
        if(_configuration?.Studio.Supported==true){
            if(_cloudEffectsTimer is null){_cloudEffectsTimer=new DispatcherTimer();_cloudEffectsTimer.Tick+=(_,_)=>RenderCloudEffects();}
            if(!_cloudEffectsTimer.IsEnabled){_cloudEffectsTimer.Interval=TimeSpan.FromMilliseconds(33);_cloudEffectsTimer.Start();UpdateStudioPreview();}return;
        }
        var theme = _configuration?.OledTheme ?? 0;
        CloudThemePreview.Opacity = 1;
        CloudOledClassic.Visibility = theme == 0 ? Visibility.Visible : Visibility.Collapsed;
        CloudThemePreview.Visibility = theme == 0 ? Visibility.Collapsed : Visibility.Visible;
        var previousOffset = _cloudTabTranslation?.X ?? 0;
        _cloudTabAnimation?.Stop(); _cloudTabAnimation = null;
        CloudThemeCanvas.Children.Clear();
        if(theme<3) _cloudEffectsTimer?.Stop();
        if (theme == 0) { _cloudPreviewTheme = theme; return; }
        var white = new SolidColorBrush(Microsoft.UI.Colors.White);
        var black = new SolidColorBrush(Microsoft.UI.Colors.Black);
        if (theme == 1)
        {
            var frame = _serial.OledFrame >= 0 ? _serial.OledFrame : slot is null ? 2 : _cloudPaw++ % 2;
            CloudThemeCanvas.Children.Add(new Image { Width=128,Height=32,Source=CloudBongoFrames.Get(frame),Stretch=Stretch.Fill });
        }
        else if(theme>=3)
        {
            if(_cloudEffectsTimer is null) {
                _cloudEffectsTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(50) };
                _cloudEffectsTimer.Tick += (_,_) => RenderCloudEffects();
            }
            _cloudEffectsTimer.Interval=TimeSpan.FromMilliseconds(theme==9 ? 1000 : 50);
            _cloudEffectsTimer.Start();RenderCloudEffects();
        }
        else
        {
            var count = _configuration?.TabCount ?? 1;
            var target = -40 * (count <= 3 ? 0 : Math.Clamp(_selectedTab-2,0,count-3));
            var track = new Canvas { Width = 216, Height = 32 };
            var translation = _cloudTabTranslation = new TranslateTransform { X = target };
            track.RenderTransform = translation;
            CloudThemeCanvas.Children.Add(track);
            for(var i=0;i<Math.Max(count,3);i++)
            {
                var selected = i+1 == _selectedTab;
                var box = new Border {Width=32,Height=24,CornerRadius=new CornerRadius(5),BorderThickness=new Thickness(1),BorderBrush=white,Background=selected?white:black};
                Canvas.SetLeft(box,8+i*40);Canvas.SetTop(box,4);track.Children.Add(box);
                if(i<count) box.Child=new TextBlock {Text=(i+1).ToString(),FontFamily=new FontFamily("Consolas"),FontSize=20,Foreground=selected?black:white,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                else {
                    var hatch=new Canvas {Width=26,Height=18,Clip=new RectangleGeometry {Rect=new Rect(0,0,26,18)},HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                    for(var x=-18;x<26;x+=6) hatch.Children.Add(new Line {X1=x,Y1=18,X2=x+18,Y2=0,Stroke=white,StrokeThickness=1});
                    box.Child=hatch;
                }
            }
            if(_cloudPreviewTheme==theme && count>3 && Math.Abs(previousOffset-target)>0.1)
            {
                var animation=new DoubleAnimation {From=previousOffset,To=target,Duration=new Duration(TimeSpan.FromMilliseconds(220)),EasingFunction=new CubicEase {EasingMode=EasingMode.EaseOut}};
                Storyboard.SetTarget(animation,translation);Storyboard.SetTargetProperty(animation,"X");
                _cloudTabAnimation=new Storyboard();_cloudTabAnimation.Children.Add(animation);_cloudTabAnimation.Begin();
            }
        }
        _cloudPreviewTheme=theme;
    }
}
