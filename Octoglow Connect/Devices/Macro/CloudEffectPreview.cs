using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
namespace OctoglowSender.Devices.Macro;

// Small reusable monochrome surface; no per-pixel XAML objects or background UI work.
internal sealed class CloudEffectPreview
{
    internal WriteableBitmap Bitmap { get; } = new(128,32);
    private readonly byte[] pixels = new byte[128*32*4];
    private void Pixel(int x,int y) { if(x<0||x>=128||y<0||y>=32)return;var i=(y*128+x)*4;pixels[i]=pixels[i+1]=pixels[i+2]=pixels[i+3]=255; }
    private void Line(int x,int y,int xx,int yy) {
        var dx=Math.Abs(xx-x);var sx=x<xx?1:-1;var dy=-Math.Abs(yy-y);var sy=y<yy?1:-1;var e=dx+dy;
        while(true){Pixel(x,y);if(x==xx&&y==yy)break;var e2=2*e;if(e2>=dy){e+=dy;x+=sx;}if(e2<=dx){e+=dx;y+=sy;}}
    }
    internal void Render(int theme,double t) {
        Array.Clear(pixels);
        if(theme==3) for(var i=11;i>=0;i--){var age=Math.Max(0,t-i*.045);var phase=age*43%240;var x=(int)(4+(phase<=120?phase:240-phase));var f=age%1.35/1.35;var y=(int)(28-100*f*(1-f));var r=i==0?3:i<6?1:0;for(var yy=-r;yy<=r;yy++)for(var xx=-r;xx<=r;xx++)if(xx*xx+yy*yy<=r*r)Pixel(x+xx,y+yy);}
        else if(theme==4) for(var col=0;col<21;col++){var head=((int)(t*(12+col*7%19))+col*19)%70-16;for(var row=0;row<5;row++){var y=head-row*8;var seed=33+(col*17+row*13+(int)(t*3))%60;for(var yy=0;yy<6;yy++)for(var xx=0;xx<4;xx++)if(((seed>>(xx%4))+(yy*seed)%7)%2==0)Pixel(col*6+xx,y+yy);}}
        else if(theme==5) for(var i=0;i<48;i++){var z=1-(t*.35+i*.618034)%1;var a=i*2.399963;var r=2+i*13%19;var x=(int)(64+Math.Cos(a)*r/z);var y=(int)(16+Math.Sin(a)*r*.45/z);if(x>=0&&x<128&&y>=0&&y<32)Line((int)(64+Math.Cos(a)*r/(z+.045)),(int)(16+Math.Sin(a)*r*.45/(z+.045)),x,y);}
        else if(theme==6) for(var x=0;x<128;x++)for(var w=0;w<4;w++)Pixel(x,(int)(16+8*Math.Sin(x*.075+t*1.7+w*.7)+5*Math.Sin(x*.13-t*1.1+w)));
        else if(theme==7) for(var ring=0;ring<10;ring++){var z=.15+(ring*.1-t*.18+1000)%1;var a=t*.7+z*1.8;var px=0;var py=0;for(var side=0;side<=8;side++){var aa=a+side*.785398;var x=(int)(64+Math.Cos(aa)*12/z);var y=(int)(16+Math.Sin(aa)*6/z);if(side>0)Line(px,py,x,y);px=x;py=y;}}
        else if(theme==8){int[] dither=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5];for(var y=0;y<32;y++)for(var x=0;x<128;x++){var v=Math.Sin(x*.065+t)+Math.Sin(y*.19-t*1.3)+Math.Sin((x+y)*.08+t*.7);if((v+3)*2.666>dither[y%4*4+x%4])Pixel(x,y);}}
        using var stream=Bitmap.PixelBuffer.AsStream();stream.Write(pixels);Bitmap.Invalidate();
    }
}
