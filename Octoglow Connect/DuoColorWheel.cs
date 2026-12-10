using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace OctoglowSender;

// Render the wheel once. A pointer move only moves the marker and publishes RGB;
// it never regenerates the spectrum, creates controls or sends a device request.
internal sealed partial class DuoColorWheel : Grid
{
    private const int Size=280,PixelSize=840;
    private const double Center=140,Radius=128;
    private static readonly Lazy<byte[]> Pixels=new(BuildPixels);
    private readonly Canvas _markerLayer=new(){IsHitTestVisible=false};
    private readonly Grid _marker=new(){Width=22,Height=22,IsHitTestVisible=false};
    private bool _drag;
    internal Color Color{get;private set;}
    internal event Action<Color>? Changed;
    internal DuoColorWheel(Color initial)
    {
        Width=Height=Size;HorizontalAlignment=HorizontalAlignment.Center;Background=new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var spectrum=new Image{Width=Size,Height=Size};Children.Add(spectrum);_=LoadPixels(spectrum);
        _marker.Children.Add(new Ellipse{Stroke=new SolidColorBrush(Microsoft.UI.Colors.Black),StrokeThickness=5,Opacity=.35});
        _marker.Children.Add(new Ellipse{Stroke=new SolidColorBrush(Microsoft.UI.Colors.White),StrokeThickness=3});_markerLayer.Children.Add(_marker);Children.Add(_markerLayer);
        SetColor(initial);
        PointerPressed+=(_,e)=>{_drag=true;CapturePointer(e.Pointer);Pick(e.GetCurrentPoint(this).Position.X,e.GetCurrentPoint(this).Position.Y);e.Handled=true;};
        PointerMoved+=(_,e)=>{if(!_drag)return;Pick(e.GetCurrentPoint(this).Position.X,e.GetCurrentPoint(this).Position.Y);e.Handled=true;};
        PointerReleased+=(_,e)=>{if(!_drag)return;Pick(e.GetCurrentPoint(this).Position.X,e.GetCurrentPoint(this).Position.Y);_drag=false;ReleasePointerCapture(e.Pointer);e.Handled=true;};
        PointerCanceled+=(_,_)=>_drag=false;PointerCaptureLost+=(_,_)=>_drag=false;
        IsTabStop=true;KeyDown+=(_,e)=>
        {
            var(h,s)=Position(Color);switch(e.Key){case Windows.System.VirtualKey.Left:h-=1/180d;break;case Windows.System.VirtualKey.Right:h+=1/180d;break;case Windows.System.VirtualKey.Up:s+=.02;break;case Windows.System.VirtualKey.Down:s-=.02;break;default:return;}
            SetColor(FromRgb(DuoTelemetryMath.Hsv(h,Math.Clamp(s,0,1))));Changed?.Invoke(Color);e.Handled=true;
        };
    }
    private static async Task LoadPixels(Image target){var data=await Task.Run(()=>Pixels.Value);var bitmap=new WriteableBitmap(PixelSize,PixelSize);using(var stream=bitmap.PixelBuffer.AsStream())stream.Write(data);bitmap.Invalidate();target.Source=bitmap;}
    private static Color FromRgb(uint rgb)=>Color.FromArgb(255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
    internal void SetColor(Color value)
    {
        Color=value;var(h,s)=Position(value);double angle=h*Math.PI*2;
        Canvas.SetLeft(_marker,Center+Math.Cos(angle)*s*Radius-11);Canvas.SetTop(_marker,Center+Math.Sin(angle)*s*Radius-11);
    }
    private void Pick(double x,double y)
    {
        double dx=x-Center,dy=y-Center;var value=FromRgb(DuoTelemetryMath.Hsv(Math.Atan2(dy,dx)/(Math.PI*2),Math.Clamp(Math.Sqrt(dx*dx+dy*dy)/Radius,0,1)));
        if(value==Color)return;SetColor(value);Changed?.Invoke(value);
    }
    private static(double Hue,double Saturation) Position(Color c)
    {
        double r=c.R/255d,g=c.G/255d,b=c.B/255d,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),delta=max-min,h=0;
        if(delta>0)h=max==r?(g-b)/delta:max==g?(b-r)/delta+2:(r-g)/delta+4;
        return((h/6+1)%1,max==0?0:delta/max);
    }
    private static byte[] BuildPixels()
    {
        var pixels=new byte[PixelSize*PixelSize*4];
        for(int y=0;y<PixelSize;y++)for(int x=0;x<PixelSize;x++)
        {double dx=(x+.5)*Size/PixelSize-Center,dy=(y+.5)*Size/PixelSize-Center,distance=Math.Sqrt(dx*dx+dy*dy);if(distance>Radius+.5)continue;uint rgb=DuoTelemetryMath.Hsv(Math.Atan2(dy,dx)/(Math.PI*2),Math.Min(1,distance/Radius));int at=(y*PixelSize+x)*4;pixels[at]=(byte)rgb;pixels[at+1]=(byte)(rgb>>8);pixels[at+2]=(byte)(rgb>>16);pixels[at+3]=(byte)Math.Round(Math.Clamp(Radius+.5-distance,0,1)*255);}
        return pixels;
    }
}
