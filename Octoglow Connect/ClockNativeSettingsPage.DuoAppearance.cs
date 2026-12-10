using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private void SaveDuoTuning(Dictionary<string,string> values,string key,int delay=180,int? output=null){values=DuoOutputValues(values,output);QueueSave("duo:tuning:"+(output??_duoEditOutput)+":"+key,async token=>{await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/tuning",values,token);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);},delay);}
    private void DuoTuningSlider(DuoTuning tuning,string key,string title,int min,int max,int? output=null)
    {var slider=NewSlider(min,max,tuning.Number(key),220);slider.ValueChanged+=(_,_)=>SaveDuoTuning(new(){{key,((int)slider.Value).ToString(Inv)}},key,output:output);Add(SettingsCard(key.EndsWith("Sensitivity")?"\uE767":"\uE9D9",title,null,SliderWithValue(slider,v=>$"{v:0}%")));}
    private void BuildDuoAudioRange(DuoTelemetry config,string prefix,int bank=0,string suffix="")
    {
        AddSection(L("Luminozitate audio","Audio brightness")+suffix);var tuning=config.Tuning;var baseline=NewSlider(0,100,tuning.Number(prefix+"Base"),220);var maximum=NewSlider(0,100,tuning.Number(prefix+"Max"),220);bool updating=false;
        void Save(bool fromBase){if(updating)return;updating=true;try{if(baseline.Value>maximum.Value){if(fromBase)maximum.Value=baseline.Value;else baseline.Value=maximum.Value;}SaveDuoTuning(new(){{prefix+"Base",((int)baseline.Value).ToString(Inv)},{prefix+"Max",((int)maximum.Value).ToString(Inv)}},prefix+"Range",output:bank);}finally{updating=false;}}
        baseline.ValueChanged+=(_,_)=>Save(true);maximum.ValueChanged+=(_,_)=>Save(false);Add(SettingsCard("\uE706",L("Luminozitate de bază","Base brightness"),null,SliderWithValue(baseline,v=>$"{v:0}%")));Add(SettingsCard("\uE706",L("Luminozitate maximă","Maximum brightness"),null,SliderWithValue(maximum,v=>$"{v:0}%")));
        
    }
    private void BuildDuoSpectrum(DuoTelemetry config,ComboBox mode,int bank=0,string suffix="")
    {
        var host=new StackPanel{Spacing=4};Add(host);var old=_buildTarget;_buildTarget=host;try{AddSection(L("Culorile spectrului","Spectrum colors")+suffix);foreach(var field in new[]{("bass",L("Joase · Bass","Bass")),("mid",L("Medii · Mid","Mid")),("high",L("Înalte · High","High"))}){string key=field.Item1;Add(SettingsCard("\uE790",field.Item2,null,DuoColorButton(DuoTelemetryMath.Hex((uint)config.Tuning.Number(key)),hex=>SaveDuoTuning(new(){{key,Convert.ToUInt32(hex[1..],16).ToString(Inv)}},key,output:bank))));}}finally{_buildTarget=old;}
        void Visible()=>host.Visibility=ChoiceValue(mode)=="2"?Visibility.Visible:Visibility.Collapsed;mode.SelectionChanged+=(_,_)=>Visible();Visible();
    }
    private void BuildDuoInputAppearance(DuoTelemetry config,FrameworkElement color,int bank=0,string suffix="")
    {
        AddSection(L("Tranziție de culoare","Color response")+suffix);var mode=ChoiceBox([(L("Culoare fixă","Fixed color"),"0"),(L("Alb peste culoarea curentă","White boost of current color"),"1"),(L("Fade spre culoarea aleasă","Fade to selected color"),"2")],config.Tuning.InputAppearance.ToString(Inv));mode.MinWidth=260;
        void Visible()=>color.Visibility=ChoiceValue(mode)=="1"?Visibility.Collapsed:Visibility.Visible;mode.SelectionChanged+=(_,_)=>{SaveDuoTuning(new(){{"inputAppearance",ChoiceValue(mode)}},"inputAppearance",output:bank);Visible();};Add(SettingsCard("\uE790",L("Comportament culoare","Color behavior"),null,mode));DuoTuningSlider(config.Tuning,"inputSmoothing",L("Netezire","Smoothing"),0,100,bank);Visible();
    }
}
