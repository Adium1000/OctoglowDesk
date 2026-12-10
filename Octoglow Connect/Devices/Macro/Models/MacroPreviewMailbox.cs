namespace OctoglowSender.Devices.Macro.Models;
// Latest-value mailbox: the UI consumes one snapshot per frame, never a queue of gestures.
internal sealed class MacroPreviewMailbox {
    private readonly object gate=new();private int rotation,keys=-1;private readonly HashSet<string> pulses=new();
    internal void Keys(int value){lock(gate){keys=value;pulses.Clear();}}
    internal void Input(string slot,bool physical){lock(gate){if(slot is "cw" or "ccw")rotation=Math.Clamp(rotation+(slot=="cw"?1:-1),-6,6);else if(!physical)pulses.Add(slot);}}
    internal (int Rotation,int Keys,string[] Pulses) Drain(){lock(gate){var result=(rotation,keys,pulses.ToArray());rotation=0;keys=-1;pulses.Clear();return result;}}
}
