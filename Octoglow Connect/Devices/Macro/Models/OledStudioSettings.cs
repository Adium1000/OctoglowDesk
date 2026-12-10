namespace OctoglowSender.Devices.Macro.Models;
internal sealed class OledStudioSettings
{
    public bool Supported {get;private set;}
    public void EnableDefaults()=>Supported=true;
    public int Brightness=100, Mask, Bus, Mode, FrameCount=1, Delay=200;
    public bool ManagerSupported, AppearanceSupported, FontSizesSupported;
    public int[][] FontSizes = [[16,7],[18,7],[18,7]];
    public int[][] Appearance=Enumerable.Range(0,21).Select(i=>new[]{i is 18 or 19?3:0,0,1,28,0,50}).ToArray();
    public int[] Icons=[0,0,0];
    public int TilePresence=7, MediaSensitivity=50, VoiceSensitivity=50;
    public int[] TileOrder=[2,1,4];
    public string ManagerCommand=>$"OMANAGER {TilePresence} {string.Join(' ',TileOrder)} {MediaSensitivity} {VoiceSensitivity}";
    public int[][] Options=Enumerable.Range(0,21).Select(i=>new[]{100,0,i==3?1:0,0}).ToArray();
    public byte[][] Frames=Enumerable.Range(0,4).Select(_=>new byte[512]).ToArray();
    private readonly HashSet<string> seen=[];
    public bool Parse(string[] p){
        if(p[0] is not ("OSTUDIO" or "OPTS" or "OFRAME" or "OMANAGER" or "OAPPEAR" or "OICONS" or "OFONTS"))return false;
        int N(int i,int lo,int hi){if(i>=p.Length||!int.TryParse(p[i],out var v)||v<lo||v>hi)throw new InvalidDataException("Invalid OLED studio settings.");return v;}
        string key;
        if(p[0]=="OFONTS"){
            if(p.Length!=7)throw new InvalidDataException("Invalid font sizes.");key=p[0];
            FontSizes=[[N(1,5,28),N(2,5,14)],[N(3,5,28),N(4,5,14)],[N(5,5,28),N(6,5,14)]];FontSizesSupported=true;
        }else if(p[0]=="OAPPEAR"){
            if(p.Length!=8)throw new InvalidDataException("Invalid appearance.");var theme=N(1,0,20);key=$"OAPPEAR {theme}";
            Appearance[theme]=[N(2,0,3),N(3,0,1),N(4,0,3),N(5,10,100),N(6,0,9),N(7,10,100)];AppearanceSupported=true;
        }else if(p[0]=="OICONS"){
            if(p.Length!=4)throw new InvalidDataException("Invalid icons.");key=p[0];Icons=[N(1,0,20),N(2,0,20),N(3,0,20)];AppearanceSupported=true;
        }else if(p[0]=="OMANAGER"){
            if(p.Length!=7)throw new InvalidDataException("Invalid OLED manager header.");
            key=p[0];TilePresence=N(1,0,7);TileOrder=[N(2,1,4),N(3,1,4),N(4,1,4)];
            if(!TileOrder.Order().SequenceEqual(new[]{1,2,4}))throw new InvalidDataException("Invalid priority order.");
            MediaSensitivity=N(5,0,100);VoiceSensitivity=N(6,0,100);ManagerSupported=true;
        }
        else if(p[0]=="OSTUDIO") {if(p.Length!=7)throw new InvalidDataException("Invalid OLED studio header.");key=p[0];Brightness=N(1,0,100);Mask=N(2,0,7);Bus=N(3,0,2);Mode=N(4,0,7);FrameCount=N(5,1,4);Delay=N(6,50,1000);if(Delay%50!=0)throw new InvalidDataException("Invalid frame delay.");Supported=true;}
        else if(p[0]=="OPTS"){if(p.Length!=6)throw new InvalidDataException("Invalid theme options.");var th=N(1,0,20);key=$"OPTS {th}";Options[th]=[N(2,10,200),N(3,0,1),N(4,0,3),N(5,0,2)];}
        else {if(p.Length!=4)throw new InvalidDataException("Invalid OLED frame.");var f=N(1,0,3);var c=N(2,0,7);key=$"OFRAME {f} {c}";if(p[3].Length!=128)throw new InvalidDataException("Invalid frame length.");try{Convert.FromHexString(p[3]).CopyTo(Frames[f],c*64);}catch(FormatException e){throw new InvalidDataException("Invalid pixels.",e);}}
        if(!seen.Add(key))throw new InvalidDataException("Duplicate OLED settings.");return true;
    }
    public void Validate(){if(seen.Count!=0 && (!Supported||seen.Count!=(54+(ManagerSupported?1:0)+(AppearanceSupported?22:0)+(FontSizesSupported?1:0))))throw new InvalidDataException("Incomplete OLED studio settings.");}
    public IEnumerable<string> Commands(){
        if(FontSizesSupported)yield return "OFONTS " + string.Join(' ',FontSizes.SelectMany(v=>v));
        if(ManagerSupported)yield return ManagerCommand;
        if(AppearanceSupported){yield return $"OICONS {string.Join(' ',Icons)}";for(int i=0;i<21;i++)yield return $"OAPPEAR {i} {string.Join(' ',Appearance[i])}";}
        yield return $"OBRIGHT {Brightness}";yield return $"OINTEGRATIONS {Mask} {Bus} {Mode}";yield return $"OANIM {FrameCount} {Delay}";
        for(var i=0;i<21;i++)yield return $"OPTS {i} {string.Join(' ',Options[i])}";
        for(var f=0;f<4;f++)for(var c=0;c<8;c++)yield return $"OFRAME {f} {c} {Convert.ToHexString(Frames[f],c*64,64)}";
    }
}
