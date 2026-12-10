using System.Globalization;
using System.Text.RegularExpressions;

namespace OctoglowSender.Devices.Macro;

// A framework-independent, bounded document. One gesture is one undo step,
// including a shape preview, frame insertion/removal or byte import.
internal sealed class OledPixelDocument
{
    internal enum Tool { Pen, Eraser, Rectangle, Circle, Ellipse, Line, Text, Stamp }
    private sealed record Snapshot(byte[][] Frames, int Count, int Index);
    private readonly List<Snapshot> _undo = [], _redo = [];
    private Snapshot? _gesture;
    private int _startX, _startY, _lastX, _lastY;
    internal byte[][] Frames { get; private set; }
    internal int Count { get; private set; }
    internal int Index { get; set; }
    internal byte[] Current => Frames[Index];
    internal bool CanUndo => _undo.Count > 0;
    internal bool CanRedo => _redo.Count > 0;

    internal OledPixelDocument(byte[][] frames, int count)
    {
        if (frames.Length != 4 || frames.Any(f => f.Length != 512) || count is < 1 or > 4)
            throw new ArgumentException("Invalid OLED frames.");
        Frames = frames.Select(f => (byte[])f.Clone()).ToArray(); Count = count;
    }
    private Snapshot Capture() => new(Frames.Select(f => (byte[])f.Clone()).ToArray(), Count, Index);
    private void Restore(Snapshot s) { Frames = s.Frames.Select(f => (byte[])f.Clone()).ToArray(); Count=s.Count; Index=s.Index; }
    private void Record(Snapshot before)
    {
        if (before.Count == Count && before.Frames.SelectMany(f=>f).SequenceEqual(Frames.SelectMany(f=>f))) return;
        _undo.Add(before); if (_undo.Count > 64) _undo.RemoveAt(0); _redo.Clear();
    }
    internal void Undo() { CancelGesture(); if(!CanUndo)return;_redo.Add(Capture());var s=_undo[^1];_undo.RemoveAt(_undo.Count-1);Restore(s); }
    internal void Redo() { CancelGesture(); if(!CanRedo)return;_undo.Add(Capture());var s=_redo[^1];_redo.RemoveAt(_redo.Count-1);Restore(s); }
    internal void Clear() { var old=Capture();Array.Clear(Current);Record(old); }
    internal void AddFrame() { if(Count>=4)return;var old=Capture();Frames[Count]=(byte[])Current.Clone();Index=Count++;Record(old); }
    internal void RemoveFrame(int at)
    {
        if(Count<=1 || at<0 || at>=Count)return;
        var old=Capture();for(int i=at;i<Count-1;i++)Frames[i]=Frames[i+1];Frames[--Count]=new byte[512];Index=Math.Min(Index,Count-1);Record(old);
    }
    internal void Replace(byte[] bytes) { if(bytes.Length!=512)throw new ArgumentException("Expected 512 bytes.");var old=Capture();Frames[Index]=(byte[])bytes.Clone();Record(old); }
    internal static bool Pixel(byte[] bytes,int x,int y) => x>=0&&x<128&&y>=0&&y<32&&(bytes[y*16+x/8]&(128>>(x%8)))!=0;
    private void Dot(int x,int y,bool value=true)
    {
        if(x<0||x>=128||y<0||y>=32)return;
        ref byte b=ref Current[y*16+x/8];byte mask=(byte)(128>>(x%8));if(value)b|=mask;else b&=(byte)~mask;
    }
    private void Line(int x0,int y0,int x1,int y1,bool value=true)
    {
        int dx=Math.Abs(x1-x0),sx=x0<x1?1:-1,dy=-Math.Abs(y1-y0),sy=y0<y1?1:-1,err=dx+dy;
        while(true){Dot(x0,y0,value);if(x0==x1&&y0==y1)break;int e=err*2;if(e>=dy){err+=dy;x0+=sx;}if(e<=dx){err+=dx;y0+=sy;}}
    }
    internal void Begin(int x,int y) { CancelGesture();_gesture=Capture();_startX=_lastX=Math.Clamp(x,0,127);_startY=_lastY=Math.Clamp(y,0,31); }
    internal void Draw(Tool tool,int x,int y,bool constrain=false,byte[]? stamp=null,int stampWidth=0,int stampHeight=0)
    {
        if(_gesture is null)return;
        x=Math.Clamp(x,0,127);y=Math.Clamp(y,0,31);
        if(tool is Tool.Pen or Tool.Eraser){Line(_lastX,_lastY,x,y,tool==Tool.Pen);_lastX=x;_lastY=y;return;}
        Array.Copy(_gesture.Frames[Index],Current,512);
        int sx=_startX,sy=_startY;
        if(tool==Tool.Circle||constrain&&tool is Tool.Rectangle or Tool.Ellipse){int d=Math.Min(Math.Abs(x-sx),Math.Abs(y-sy));x=sx+Math.Sign(x-sx)*d;y=sy+Math.Sign(y-sy)*d;}
        if(tool==Tool.Line){if(constrain){int dx=x-sx,dy=y-sy;if(Math.Abs(dx)>2*Math.Abs(dy))y=sy;else if(Math.Abs(dy)>2*Math.Abs(dx))x=sx;else{int d=Math.Min(Math.Abs(dx),Math.Abs(dy));x=sx+Math.Sign(dx)*d;y=sy+Math.Sign(dy)*d;}}Line(sx,sy,x,y);}
        else if(tool==Tool.Rectangle){Line(sx,sy,x,sy);Line(x,sy,x,y);Line(x,y,sx,y);Line(sx,y,sx,sy);}
        else if(tool is Tool.Circle or Tool.Ellipse)
        {
            double rx=Math.Abs(x-sx)/2d,ry=Math.Abs(y-sy)/2d,cx=(sx+x)/2d,cy=(sy+y)/2d;
            if(rx==0||ry==0){Line(sx,sy,x,y);return;}
            int steps=Math.Max(24,(int)Math.Ceiling(2*Math.PI*Math.Max(rx,ry)*2));
            int px=(int)Math.Round(cx+rx),py=(int)Math.Round(cy);
            for(int i=1;i<=steps;i++){double a=i*2*Math.PI/steps;int nx=(int)Math.Round(cx+rx*Math.Cos(a)),ny=(int)Math.Round(cy+ry*Math.Sin(a));Line(px,py,nx,ny);px=nx;py=ny;}
        }
        else if(stamp is not null&&stampWidth>0&&stampHeight>0)
        {
            int stride=(stampWidth+7)/8;
            if(stamp.Length<stride*stampHeight)throw new ArgumentException("Invalid stamp.");
            for(int row=0;row<stampHeight;row++)for(int col=0;col<stampWidth;col++)
                if((stamp[row*stride+col/8]&(128>>(col%8)))!=0)Dot(x+col,y+row);
        }
    }
    internal void Commit() { if(_gesture is not {} old)return;_gesture=null;Record(old); }
    internal void CancelGesture() { if(_gesture is not {} old)return;_gesture=null;Restore(old); }
    internal string Export() => "const uint8_t oled_frame[512] PROGMEM = {\n" + string.Join("\n",Current.Chunk(16).Select(row=>"    "+string.Join(", ",row.Select(b=>$"0x{b:X2}"))+",")) + "\n};";
    internal static byte[] ParseBytes(string source)
    {
        if(source.Length>32768)throw new FormatException("Expected 512 bytes.");
        source=Regex.Replace(source,@"/\*.*?\*/|//[^\r\n]*","",RegexOptions.Singleline);
        var open=source.IndexOf('{');var close=source.LastIndexOf('}');
        if(open>=0){if(close<=open)throw new FormatException("Invalid array.");source=source[(open+1)..close];}
        var tokens=Regex.Split(source.Trim(),@"[\s,]+").Where(t=>t.Length>0).ToArray();
        if(tokens.Length!=512)throw new FormatException("Expected exactly 512 bytes (128 × 32 pixels).");
        return tokens.Select(t=>t.StartsWith("0x",StringComparison.OrdinalIgnoreCase)&&t.Length is >=3 and <=4
            ? byte.Parse(t[2..],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture)
            : byte.Parse(t,NumberStyles.None,CultureInfo.InvariantCulture)).ToArray();
    }
}
