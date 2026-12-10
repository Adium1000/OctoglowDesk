using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private int _duoNotificationCategory=-1;
    private static string NotificationTitle(int index)=>index switch{0=>L("Sistem","System"),1=>L("Social","Social"),2=>L("Mesaje și e-mail","Messages and email"),3=>L("Media","Media"),_=>L("Alte notificări","Other notifications")};
    private static string NotificationGlyph(int index)=>index switch{0=>"\uE770",1=>"\uE716",2=>"\uE715",3=>PriorityGlyph("nowplaying"),_=>PriorityGlyph("notif")};
    private void SaveDuoExtra(string field,string value,int delay=150)=>QueueSave("duo:extra:"+field,async token=>{await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/options",new Dictionary<string,string>{{field,value}},token);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);},delay);
    private void BuildDuoMonitorIntegration()
    {
        AddSection(L("Sursă de culoare","Color source"));var options=new List<(string,string)>{(L("Monitor principal","Primary monitor"),"0")};
        for(int i=1;i<=Math.Max(DuoMonitor.Count(),DuoIntegration.MonitorSource);i++)options.Add(("Monitor "+i,i.ToString(Inv)));
        var source=ChoiceBox(options.ToArray(),DuoIntegration.MonitorSource.ToString(Inv));source.SelectionChanged+=(_,_)=>{SaveDuoIntegration(s=>{s.MonitorSource=int.Parse(ChoiceValue(source),Inv);s.MonitorSourceMigrated=true;});LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);};
        Add(SettingsCard("\uE7F4",L("Monitor","Monitor"),L("Alege ecranul analizat de acest calculator pentru Light Duo.","Choose the screen this PC analyzes for Light Duo."),source));
        Add(SettingsCard("\uE946",L("Captură locală","Local capture"),L("Se trimite numai culoarea calculată, fără imagini. Adaptarea și reacția la audio se configurează în Telemetry Manager.","Only the calculated color is sent, without images. Configure adaptation and audio response in Telemetry Manager.")));
    }
    private void BuildDuoMonitorControls(DuoTelemetry config)
    {
        var options=config.Options;AddSection(L("Culori live","Live colors"));
        var adapt=Toggle(options.MonitorAdapt);var intensity=Toggle(options.MonitorIntensity);
        var intensityCard=SettingsCard("\uE706",L("Intensitatea sursei","Source intensity"),L("Aplică luminozitatea scenei peste culoarea detectată.","Apply scene brightness to the detected color."),intensity);intensityCard.Visibility=adapt.IsOn?Visibility.Collapsed:Visibility.Visible;
        adapt.Toggled+=(_,_)=>{intensityCard.Visibility=adapt.IsOn?Visibility.Collapsed:Visibility.Visible;SaveDuoExtra("monitorAdapt",adapt.IsOn?"1":"0");};intensity.Toggled+=(_,_)=>SaveDuoExtra("monitorIntensity",intensity.IsOn?"1":"0");
        Add(SettingsCard("\uE790",L("Adaptare automată pentru bandă","Automatic strip adaptation"),L("Păstrează nuanțele întunecate vizibile și adaptează automat intensitatea sursei.","Keep dark hues visible and automatically adapt source intensity."),adapt));Add(intensityCard);
    }
    private void BuildDuoMonitorAudio(DuoTelemetry config,ComboBox modulation)
    {
        var options=config.Options;var host=new StackPanel{Spacing=4};Add(host);var old=_buildTarget;_buildTarget=host;
        try
        {
            AddSection(L("Reacție la audio","Audio response"));
            void Single(string field,string title,int value,int min,int max){var slider=NewSlider(min,max,value,220);slider.ValueChanged+=(_,_)=>SaveDuoExtra(field,((int)slider.Value).ToString(Inv),200);Add(SettingsCard(field.EndsWith("Sensitivity")?"\uE767":"\uE9D9",title,null,SliderWithValue(slider,v=>$"{v:0}%")));}
            Single("monitorAudioSensitivity",L("Sensibilitate","Sensitivity"),options.MonitorAudioSensitivity,10,300);
            var baseline=NewSlider(0,100,options.MonitorAudioBase,220);var maximum=NewSlider(0,100,options.MonitorAudioMax,220);bool updating=false;
            void Save(bool fromBase){if(updating)return;updating=true;try{if(baseline.Value>maximum.Value){if(fromBase)maximum.Value=baseline.Value;else baseline.Value=maximum.Value;}var values=new Dictionary<string,string>{{"monitorAudioBase",((int)baseline.Value).ToString(Inv)},{"monitorAudioMax",((int)maximum.Value).ToString(Inv)}};QueueSave("duo:monitor-range",async token=>{await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/options",values,token);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);},200);}finally{updating=false;}}
            baseline.ValueChanged+=(_,_)=>Save(true);maximum.ValueChanged+=(_,_)=>Save(false);
            Add(SettingsCard("\uE706",L("Luminozitate de bază","Base brightness"),L("Nivelul în liniște, raportat la luminozitatea benzii.","The quiet level, relative to strip brightness."),SliderWithValue(baseline,v=>$"{v:0}%")));
            Add(SettingsCard("\uE706",L("Luminozitate maximă","Maximum brightness"),L("Limita la vârfurile audio.","The limit at audio peaks."),SliderWithValue(maximum,v=>$"{v:0}%")));
            Single("monitorAudioSmoothing",L("Netezire","Smoothing"),options.MonitorAudioSmoothing,0,100);
        }
        finally{_buildTarget=old;}
        void Visible()=>host.Visibility=ChoiceValue(modulation)=="1"?Visibility.Visible:Visibility.Collapsed;modulation.SelectionChanged+=(_,_)=>Visible();Visible();
    }
    private Action BuildDuoNotificationProfiles(DuoTelemetry? config=null)
    {
        var cancellation=new CancellationTokenSource();var body=new StackPanel{Spacing=4};Add(body);
        async Task Read(){try{var leds=DuoLeds.Read(await LightDuoDeviceApi.GetAsync(DuoDevice,"/led/state",cancellation.Token));var options=config?.Options??DuoOptions.Read(await LightDuoDeviceApi.GetAsync(DuoDevice,"/telemetry/options",cancellation.Token));if(cancellation.IsCancellationRequested)return;var old=_buildTarget;_buildTarget=body;try{if(_duoNotificationCategory<0)RenderDuoNotificationProfiles(leds,options);else{bool separate=config is not null&&(config.SeparateMask&4)!=0;var outputs=leds.NotifyTarget=="a"?new[]{0}:leds.NotifyTarget=="b"?new[]{1}:separate?new[]{0,1}:new[]{0};foreach(int output in outputs){int bank=separate?output:0;var selected=bank==1?config?.Secondary?.Options??options:options;string label=leds.NotifyTarget=="both"&&!separate?"":output==0?L("Ieșirea A","Output A"):L("Ieșirea B","Output B");RenderDuoNotificationProfiles(leds,selected,bank,label);}AddDuoProfilePreview();}}finally{_buildTarget=old;}}catch(OperationCanceledException){}catch(Exception e){if(!cancellation.IsCancellationRequested)body.Children.Add(SettingsCard("\uE946",L("Notificări indisponibile","Notifications unavailable"),FriendlyError(e)));}}
        _=Read();return()=>cancellation.Cancel();
    }
    private void RenderDuoNotificationProfiles(DuoLeds leds,DuoOptions options,int output=0,string label="")
    {
        if(_duoNotificationCategory<0)
        {
            var target=ChoiceBox([(L("Ambele","Both"),"both"),(StripName(leds,0),"a"),(StripName(leds,1),"b")],leds.NotifyTarget);target.SelectionChanged+=(_,_)=>QueueSave("duo:notify-target",t=>LightDuoDeviceApi.UpdateLedsAsync(DuoDevice,x=>x.NotifyTarget=ChoiceValue(target),true,t),100);Add(SettingsCard("\uEA80",L("Ieșiri","Outputs"),null,target));
            var enabled=Toggle(leds.NotifyEnabled);enabled.Toggled+=(_,_)=>QueueSave("duo:notify-enabled",t=>LightDuoDeviceApi.UpdateLedsAsync(DuoDevice,x=>x.NotifyEnabled=enabled.IsOn,true,t),100);Add(SettingsCard(PriorityGlyph("notif"),L("Efecte de notificare","Notification effects"),null,enabled));
            AddSection(L("Tipuri de notificări","Notification types"));
            for(int i=0;i<5;i++){int index=i;Add(NavCard(NotificationGlyph(i),NotificationTitle(i),L("Culoare, fade și menținere","Color, fade and hold"),()=>{var page=new ClockNativeSettingsPage{_device=DuoDevice,_panelOwner=_panelOwner??this,_duoTelemetryKey="notifications",_duoNotificationCategory=index,_duoEditOutput=_duoEditOutput,_duoSeparateMask=_duoSeparateMask};page.OpenPanel(ClockSettingsSection.DuoTelemetry);}));}return;
        }
        int category=_duoNotificationCategory;var profile=options.Profiles[category];Surface.Title.Text=NotificationTitle(category);AddSection(label.Length>0?label:L("Setări notificare","Notification settings"));
        void Save(string field,string value){var values=DuoOutputValues(new(){{"category",category.ToString(Inv)},{field,value}},output);QueueSave("duo:profile:"+output+":"+category+":"+field,async token=>{await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/options",values,token);},150);}
        var on=Toggle(profile.Enabled);on.Toggled+=(_,_)=>{profile.Enabled=on.IsOn;Save("enabled",on.IsOn?"1":"0");};Add(SettingsCard(NotificationGlyph(category),L("Activează efectul","Enable effect"),null,on));
        Add(SettingsCard("\uE790",L("Culoare","Color"),null,DuoColorButton(profile.Color,c=>{profile.Color=c;Save("color",c);})));
        foreach(var value in new[]{("fadeIn",L("Apariție","Fade in"),profile.FadeIn),("hold",L("Menținere","Hold"),profile.Hold),("fadeOut",L("Dispariție","Fade out"),profile.FadeOut)}){var slider=NewSlider(0,5000,value.Item3,220);slider.StepFrequency=50;slider.ValueChanged+=(_,_)=>{int v=(int)slider.Value;if(value.Item1=="fadeIn")profile.FadeIn=v;else if(value.Item1=="hold")profile.Hold=v;else profile.FadeOut=v;Save(value.Item1,v.ToString(Inv));};Add(SettingsCard("\uE9D9",value.Item2,null,SliderWithValue(slider,v=>$"{v:0} ms")));}
    }
    private void AddDuoProfilePreview(){var test=ActionButton(L("Testează","Test"),"\uE768");test.Click+=async(_,_)=>await RunActionAsync(test,async token=>{await WaitForDuoWritesAsync();var result=JsonNode.Parse(await LightDuoDeviceApi.PostAsync(DuoDevice,"/led/notify",new Dictionary<string,string>{{"category",_duoNotificationCategory.ToString(Inv)}},token));if(result?["suppressed"]?.GetValue<bool>()==true)throw new InvalidOperationException(L("Efectul sau benzile sunt oprite.","The effect or strips are off."));});Add(test);}
}
