namespace OctoglowSender;
internal static class DuoTelemetryMath
{
    internal static uint Hsv(double hue,double saturation)
    {
        hue=(hue%1+1)%1;var x=1-Math.Abs(hue*6%2-1);var(r,g,b)=(int)(hue*6) switch{0=>(1d,x,0d),1=>(x,1d,0d),2=>(0d,1d,x),3=>(0d,x,1d),4=>(x,0d,1d),_=>(1d,0d,x)};
        int R=(int)Math.Round((r*saturation+1-saturation)*255),G=(int)Math.Round((g*saturation+1-saturation)*255),B=(int)Math.Round((b*saturation+1-saturation)*255);return(uint)(R<<16|G<<8|B);
    }
    internal static string Hex(uint color)=>"#"+color.ToString("X6",System.Globalization.CultureInfo.InvariantCulture);
}
