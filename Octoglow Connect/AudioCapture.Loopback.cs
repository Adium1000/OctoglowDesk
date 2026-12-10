using System.Runtime.InteropServices;
namespace OctoglowSender;
internal sealed partial class AudioCapture {
    internal static string DefaultOutputKey() {
        var com=CoInitializeEx(0,CoinitMultithreaded);IMMDeviceEnumerator? enumerator=null;IMMDevice? device=null;
        try {ThrowOnFailure(CoCreateInstance(ClsidMMDeviceEnumerator,0,ClsctxAll,IidMMDeviceEnumerator,out var pointer));enumerator=Wrap<IMMDeviceEnumerator>(pointer);enumerator.GetDefaultAudioEndpoint(0,1,out device);device.GetId(out var id);try{return Marshal.PtrToStringUni(id)??"";}finally{Marshal.FreeCoTaskMem(id);}}
        catch{return "";}finally{Release(device);Release(enumerator);if(com>=0)CoUninitialize();}
    }
    internal static AudioCapture? StartDefaultOutput(){
        var com=CoInitializeEx(0,CoinitMultithreaded);IMMDeviceEnumerator? enumerator=null;IMMDevice? device=null;
        try{ThrowOnFailure(CoCreateInstance(ClsidMMDeviceEnumerator,0,ClsctxAll,IidMMDeviceEnumerator,out var pointer));enumerator=Wrap<IMMDeviceEnumerator>(pointer);enumerator.GetDefaultAudioEndpoint(0,1,out device);return Open(device,true);}
        catch{return null;}finally{Release(device);Release(enumerator);if(com>=0)CoUninitialize();}
    }
}
