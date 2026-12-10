namespace OctoglowSender;
// Portable audio analysis for the Cloud's native OLED visualizers.
internal static class CloudAudioAnalysis
{
    private static readonly float[] Window=Enumerable.Range(0,512).Select(i=>.5f-.5f*MathF.Cos(2*MathF.PI*i/511)).ToArray();
    internal static byte[] Build(float[] left,float[] right,int sampleRate){
        if(left.Length!=512||right.Length!=512||sampleRate<8000)throw new ArgumentException("Invalid audio window.");
        var result=new byte[96];
        for(int band=0;band<16;band++){
            var frequency=70*Math.Pow(Math.Min(12000,sampleRate*.45)/70,band/15.0);
            var coefficient=2*Math.Cos(2*Math.PI*frequency/sampleRate);
            for(int channel=0;channel<2;channel++){
                var samples=channel==0?left:right;double previous=0,previous2=0;
                for(int i=0;i<512;i++){var value=samples[i]*Window[i]+coefficient*previous-previous2;previous2=previous;previous=value;}
                var magnitude=Math.Sqrt(Math.Max(0,previous*previous+previous2*previous2-coefficient*previous*previous2))*2/256;
                result[channel*16+band]=(byte)Math.Clamp((int)(Math.Sqrt(magnitude)*230),0,255);
            }
        }
        for(int i=0;i<32;i++){
            result[32+i]=(byte)Math.Clamp(128+(int)(left[384+i*4]*110),0,255);
            result[64+i]=(byte)Math.Clamp(128+(int)(right[384+i*4]*110),0,255);
        }
        return result;
    }
}
