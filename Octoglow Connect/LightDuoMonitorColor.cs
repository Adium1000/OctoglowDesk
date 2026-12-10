namespace OctoglowSender;

internal readonly record struct DuoMonitorAnalysis(uint Detected,double Hue,double Saturation,double Value,double WhiteCoverage,bool HasColor,bool Black);
internal enum DuoMonitorMode { Disabled, Color, Neutral, WhitePending, White, Black, Unavailable }
internal sealed record DuoMonitorPreview(uint Detected,uint Output,int Level,DuoMonitorMode Mode,long At);

// Continuous hue estimation, not a nearest-preset palette. Neutral UI/chrome and
// black letterboxing don't compete with the image's chromatic content.
internal static class DuoMonitorColor
{
    private const int Bins=48;
    internal static (double Hue,double Saturation,double Value) Hsv(uint color)
    {
        double r=(color>>16&255)/255d,g=(color>>8&255)/255d,b=(color&255)/255d;
        double max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),delta=max-min,h=0;
        if(delta>0)h=max==r?(g-b)/delta:max==g?(b-r)/delta+2:(r-g)/delta+4;
        return((h/6+1)%1,max==0?0:delta/max,max);
    }
    internal static DuoMonitorAnalysis Analyze(ReadOnlySpan<byte> pixels)
    {
        Span<double> votes=stackalloc double[Bins],red=stackalloc double[Bins],green=stackalloc double[Bins],blue=stackalloc double[Bins];
        votes.Clear();red.Clear();green.Clear();blue.Clear();
        int count=pixels.Length/4,colored=0,white=0;double sumR=0,sumG=0,sumB=0,sumV=0;
        if(count==0)return new(0,0,0,0,0,false,true);
        for(int i=0;i+3<pixels.Length;i+=4)
        {
            int r=pixels[i+2],g=pixels[i+1],b=pixels[i];var(h,s,v)=Hsv((uint)(r<<16|g<<8|b));
            sumR+=r;sumG+=g;sumB+=b;sumV+=v;
            if(Math.Min(r,Math.Min(g,b))>=240&&Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<=12)white++;
            if(v<.04||s<.18||v*s<.035)continue;
            colored++;double weight=(.35+.65*s)*(.25+.75*Math.Sqrt(v));int bin=(int)(h*Bins)%Bins;
            votes[bin]+=weight;red[bin]+=r*weight;green[bin]+=g*weight;blue[bin]+=b*weight;
        }
        int best=0;double bestScore=-1;
        for(int i=0;i<Bins;i++)
        {double score=votes[i]+.65*(votes[(i+1)%Bins]+votes[(i+Bins-1)%Bins])+.2*(votes[(i+2)%Bins]+votes[(i+Bins-2)%Bins]);if(score>bestScore){best=i;bestScore=score;}}
        bool hasColor=colored>=Math.Max(2,(int)Math.Ceiling(count*.003))&&bestScore>0;
        uint detected;double hue=0,saturation=0,value=sumV/count;
        if(hasColor)
        {
            double r=0,g=0,b=0,w=0;
            for(int offset=-2;offset<=2;offset++){int bin=(best+Bins+offset)%Bins;w+=votes[bin];r+=red[bin];g+=green[bin];b+=blue[bin];}
            detected=(uint)((int)Math.Round(r/w)<<16|(int)Math.Round(g/w)<<8|(int)Math.Round(b/w));(hue,saturation,value)=Hsv(detected);
        }
        else detected=(uint)((int)(sumR/count)<<16|(int)(sumG/count)<<8|(int)(sumB/count));
        return new(detected,hue,saturation,value,white/(double)count,hasColor,!hasColor&&sumV/count<.03);
    }
}

internal sealed class DuoMonitorFilter
{
    private bool _hasHue,_white,_hasRaw;private double _rawR,_rawG,_rawB;
    private double _hue,_saturation=1,_gain;private bool _gainReady;
    private long _lastAt=-1,_whiteSince=-1;
    internal DuoMonitorPreview Update(DuoMonitorAnalysis frame,long now,int modulation=100,bool adapt=true,bool sourceIntensity=true,int smoothing=24)
    {
        double dt=_lastAt<0?100:Math.Clamp(now-_lastAt,0,1000);_lastAt=now;
        bool whiteCandidate=!frame.HasColor&&frame.WhiteCoverage>=.97;
        if(whiteCandidate){if(_whiteSince<0)_whiteSince=now;if(now-_whiteSince>=400)_white=true;}
        else{_whiteSince=-1;_white=false;}
        DuoMonitorMode mode;uint output=0;double gain=0;
        if(frame.Black){mode=DuoMonitorMode.Black;_white=false;_whiteSince=-1;}
        else if(_white){mode=DuoMonitorMode.White;output=0xffffff;gain=Math.Sqrt(frame.Value);}
        else
        {
            if(frame.HasColor)
            {
                double delta=(frame.Hue-_hue+1.5)%1-.5;
                if(!_hasHue)_hue=frame.Hue;
                else _hue=(_hue+delta*(smoothing<=0?1:1-Math.Exp(-dt/(Math.Clamp(smoothing,1,100)*5d)))+1)%1;
                _saturation+= (Math.Max(.78,frame.Saturation)-_saturation)*(smoothing<=0?1:1-Math.Exp(-dt/(Math.Clamp(smoothing,1,100)*5d)));_hasHue=true;
            }
            mode=whiteCandidate?DuoMonitorMode.WhitePending:frame.HasColor?DuoMonitorMode.Color:DuoMonitorMode.Neutral;
            if(_hasHue){output=DuoTelemetryMath.Hsv(_hue,_saturation);gain=Math.Sqrt(frame.Value);}
        }
        if(!adapt){uint rgb=frame.Black?0:frame.Detected;double alpha=!_hasRaw||smoothing<=0?1:1-Math.Exp(-dt/(Math.Clamp(smoothing,1,100)*5d));if(frame.Black)alpha=1;_rawR+=(((rgb>>16)&255)-_rawR)*alpha;_rawG+=(((rgb>>8)&255)-_rawG)*alpha;_rawB+=((rgb&255)-_rawB)*alpha;_hasRaw=true;output=(uint)Math.Round(_rawR)<<16|(uint)Math.Round(_rawG)<<8|(uint)Math.Round(_rawB);gain=frame.Black?0:sourceIntensity?Math.Sqrt(frame.Value):1;}
        if(adapt){double alpha=!_gainReady||smoothing<=0||frame.Black?1:1-Math.Exp(-dt/(Math.Clamp(smoothing,1,100)*5d));_gain+=(gain-_gain)*alpha;_gainReady=true;gain=_gain;}
        int level=(int)Math.Round(Math.Clamp(gain,0,1)*Math.Clamp(modulation,0,100));
        return new(frame.Detected,output,level,mode,now);
    }
}
