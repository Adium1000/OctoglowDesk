using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace OctoglowSender;
public sealed partial class ClockNativeSettingsPage
{
    private string? _duoTelemetryKey;private int _duoEditOutput;private int _duoSeparateMask;
    private Dictionary<string,string> DuoOutputValues(Dictionary<string,string> values,int? output=null){if((output??_duoEditOutput)==1&&_duoTelemetryKey is "nowplaying" or "input" or "notifications")values["output"]="b";return values;}
    private sealed record DuoTelemetryRow(Border Warning,Border Modulation,FontIcon ModulationIcon,TextBlock Subtitle,TextBlock Failure,Border LiveMarker);
    private static string TelemetryTitle(string key)=>key switch{"focus"=>L("Mod concentrare","Focus Mode"),"nowplaying"=>DeviceSettingsLabels.NowPlaying,"notifications"=>PriorityName("notif"),"input"=>L("Comenzi tastatură/controller","Keyboard/Controller Input"),"monitor"=>L("Culoarea dominantă a monitorului","Monitor dominant color"),_=>L("Telemetrie","Telemetry")};
    private static string TelemetryGlyph(string key)=>key switch{"focus"=>"\uE708","nowplaying"=>PriorityGlyph("nowplaying"),"notifications"=>PriorityGlyph("notif"),"input"=>"\uE765","monitor"=>"\uE7F4",_=>"\uE8D6"};
    private static string TelemetryDescription(string key)=>key switch
    {
        "focus"=>L("Suspendă telemetria manual sau după program.","Pause telemetry manually or on a schedule."),
        "nowplaying"=>L("Lumini după sunetul redat pe calculator","Lighting from the audio playing on your computer"),
        "notifications"=>L("Fade la notificările Windows","Fade for Windows notifications"),
        "input"=>L("Reacție la tastatură și controller","React to keyboard and controller input"),
        "monitor"=>L("Culoarea dominantă a ecranului ales","Dominant color of your selected screen"),
        _=>"",
    };
    private Action BuildDuoTelemetryPage()
    {
        var cancellation=new CancellationTokenSource();var body=new StackPanel{Spacing=4};Add(body);Action? cleanup=null;
        async Task Read()
        {
            try
            {
                var config=await DuoTelemetry.LoadAsync(DuoDevice,cancellation.Token);_duoSeparateMask=config.SeparateMask;
                if(cancellation.IsCancellationRequested)return;
                var previous=_buildTarget;_buildTarget=body;
                try
                {
                    if(_duoTelemetryKey is{} key){Surface.Title.Text=TelemetryTitle(key);Surface.Description.Text=TelemetryDescription(key);cleanup=BuildDuoTelemetryOutputSettings(config,key);}
                    else cleanup=BuildDuoTelemetryList(config);
                }
                finally{_buildTarget=previous;}
            }
            catch(OperationCanceledException)when(cancellation.IsCancellationRequested){}
            catch(Exception error){if(!cancellation.IsCancellationRequested)body.Children.Add(SettingsCard("\uE946",L("Telemetrie indisponibilă","Telemetry unavailable"),error is HttpRequestException{StatusCode:System.Net.HttpStatusCode.NotFound}?L("Actualizează firmware-ul Light Duo la 0.1.9 pentru noile setări.","Update Light Duo firmware to 0.1.9 for the new settings."):FriendlyError(error)));}
        }
        _=Read();return()=>{cancellation.Cancel();cleanup?.Invoke();};
    }
    private Action BuildDuoTelemetryList(DuoTelemetry config)
    {
        var refreshFocus=BuildDuoFocusRow(config.Options);
        AddSection(L("Acțiuni","Actions"));
        Add(Secondary(L("Prima sursă activă din listă are prioritate pentru ieșirea ei. Notificările apar peste efect.","The first active source in the list has priority for its outputs. Notifications overlay the effect.")));
        var list=new DuoManagerList();var add=ManagerAddButton(L("Adaugă o acțiune","Add an Action"));
        var actions=new List<(FrameworkElement Settings,FrameworkElement Remove,FrameworkElement Toggle)>();
        var statuses=new Dictionary<string,DuoTelemetryRow>();
        void Save()
        {
            config.Order=[..list.Order,..config.Order.Where(k=>!config.Present.Contains(k))];var form=config.Form().Where(x=>!x.Key.StartsWith("t",StringComparison.Ordinal)).ToList();
            QueueSave("duo:telemetry",async token=>{await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/settings",form,token);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);},120);
            add.IsEnabled=config.Present.Count<DuoTelemetry.Keys.Length;SetActionButton(add,add.IsEnabled?L("Adaugă o acțiune","Add an Action"):L("Toate acțiunile sunt adăugate","All actions have been added"),"\uE710");
        }
        void RefreshStatus(string key,DuoTelemetry current)
        {
            if(!statuses.TryGetValue(key,out var row))return;
            double opacity=current.IsHighlighted(key)?1:0;if(row.LiveMarker.Opacity!=opacity)row.LiveMarker.Opacity=opacity;
            var status=DuoTelemetryStatus.For(current,key,AppStrings.IsEnglish);
            string description=status.Message.Length>0&&!status.Error?status.Message:key=="nowplaying"&&current.MediaTitle.Length>0?current.MediaTitle:TelemetryDescription(key);
            if(row.Subtitle.Text!=description)row.Subtitle.Text=description;
            if(row.Failure.Text!=status.Message)row.Failure.Text=status.Message;
            row.Failure.Visibility=row.Warning.Visibility=status.Error?Visibility.Visible:Visibility.Collapsed;
            row.Subtitle.Visibility=status.Error?Visibility.Collapsed:Visibility.Visible;
            ToolTipService.SetToolTip(row.Warning,status.Error?status.Message:null);
            int modulation=key=="monitor"?current.Number("monitorMod"):0;
            row.Modulation.Visibility=!status.Error&&modulation!=0?Visibility.Visible:Visibility.Collapsed;
            string glyph=modulation==1?"\uE767":"\uE765";if(row.ModulationIcon.Glyph!=glyph)row.ModulationIcon.Glyph=glyph;
            ToolTipService.SetToolTip(row.Modulation,modulation==1?L("Luminozitate după audio","Audio brightness"):L("Luminozitate după input","Input brightness"));
        }
        void Append(string key)
        {
            var grid=ManagerGrid();var warning=ManagerWarningBadge();var modulationIcon=GlyphIcon("\uE767",9);modulationIcon.Foreground=new SolidColorBrush(Microsoft.UI.Colors.White);
            var modulation=new Border{Width=14,Height=14,CornerRadius=new CornerRadius(7),Background=new SolidColorBrush(Windows.UI.Color.FromArgb(255,28,133,67)),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,-6,-5),Visibility=Visibility.Collapsed,Child=modulationIcon};
            var icon=new Grid{VerticalAlignment=VerticalAlignment.Center,Children={GlyphIcon(TelemetryGlyph(key)),warning,modulation}};Grid.SetColumn(icon,1);grid.Children.Add(icon);
            var title=TelemetryTitle(key);var label=new StackPanel{Spacing=1,VerticalAlignment=VerticalAlignment.Center};label.Children.Add(new TextBlock{Text=title,TextWrapping=TextWrapping.Wrap});var sub=Secondary(TelemetryDescription(key));var failure=ManagerErrorLine();label.Children.Add(sub);label.Children.Add(failure);Grid.SetColumn(label,2);grid.Children.Add(label);var liveMarker=Themed<Border>($"<Border {XamlNs} Width='3' CornerRadius='1.5' HorizontalAlignment='Left' IsHitTestVisible='False' Background='{{ThemeResource AccentFillColorDefaultBrush}}'/>");liveMarker.Opacity=0;liveMarker.Margin=new Thickness(-10,2,0,2);if(AnimationsEnabled)liveMarker.OpacityTransition=new ScalarTransition{Duration=TimeSpan.FromMilliseconds(200)};Grid.SetColumnSpan(liveMarker,4);grid.Children.Add(liveMarker);statuses[key]=new(warning,modulation,modulationIcon,sub,failure,liveMarker);RefreshStatus(key,config);
            var settings=TransparentIconButton("\uE713",16);AutomationProperties.SetName(settings,L("Setări pentru ","Settings for ")+title);settings.Click+=(_,_)=>OpenDuoTelemetrySettings(key);
            var remove=TransparentIconButton("\uE74D",16);AutomationProperties.SetName(remove,L("Scoate din listă: ","Remove from the list: ")+title);
            remove.Click+=async(_,_)=>{if(await ConfirmAsync(L("Scoți această acțiune?","Remove this action?"),title+"\n"+L("Acțiunea va fi oprită și poate fi adăugată din nou.","The action will be turned off and can be added again."),L("Scoate","Remove"))){config.Present.Remove(key);config.Enabled.Remove(key);statuses.Remove(key);list.Remove(key);}};
            var toggle=Toggle(config.Enabled.Contains(key));toggle.Margin=new Thickness(8,0,-12,0);AutomationProperties.SetName(toggle,title);toggle.Toggled+=(_,_)=>{if(toggle.IsOn)config.Enabled.Add(key);else config.Enabled.Remove(key);Save();};
            actions.Add((settings,remove,toggle));var trailing=new StackPanel{Orientation=Orientation.Horizontal,Spacing=4,VerticalAlignment=VerticalAlignment.Center};trailing.Children.Add(settings);trailing.Children.Add(remove);trailing.Children.Add(toggle);Grid.SetColumn(trailing,3);grid.Children.Add(trailing);
            var row=ManagerBorder(grid);AutomationProperties.SetName(row,title);list.Add(key,row,grid);
        }
        foreach(var key in config.Order.Where(config.Present.Contains))Append(key);list.Changed=Save;Add(list.Host);Add(add);add.IsEnabled=config.Present.Count<DuoTelemetry.Keys.Length;
        add.Click+=async(_,_)=>
        {
            var choices=new StackPanel{Spacing=4,Padding=new Thickness(0,0,14,0)};ContentDialog? dialog=null;
            foreach(var key in config.Order.Where(k=>!config.Present.Contains(k)).ToList())
            {
                Button? button=null;button=ManagerPickerCard(TelemetryGlyph(key),TelemetryTitle(key),TelemetryDescription(key),()=>{config.Present.Add(key);config.Enabled.Add(key);Append(key);Save();choices.Children.Remove(button);if(config.Present.Count==DuoTelemetry.Keys.Length)dialog?.Hide();});choices.Children.Add(button);
            }
            var root=XamlRoot??_panelOwner?.XamlRoot;if(root is null)return;
            dialog=new ContentDialog{XamlRoot=root,Title=DialogHeading.Create("\uE710",L("Adaugă o acțiune","Add an Action")),Content=new ScrollViewer{MaxHeight=Math.Max(200,root.Size.Height-260),Content=choices},CloseButtonText=L("Gata","Done"),DefaultButton=ContentDialogButton.Close,RequestedTheme=ThemeSource.ActualTheme};
            try{await dialog.ShowAsync();}catch(System.Runtime.InteropServices.COMException){}
        };
        bool reading=false,disposed=false;var timer=DispatcherQueue.CreateTimer();timer.Interval=TimeSpan.FromSeconds(1);
        timer.Tick+=async(_,_)=>
        {
            if(reading)return;reading=true;
            try{var current=DuoTelemetry.Read(await LightDuoDeviceApi.GetAsync(DuoDevice,"/telemetry/state",CancellationToken.None));current.Options=DuoOptions.Read(await LightDuoDeviceApi.GetAsync(DuoDevice,"/telemetry/options",CancellationToken.None));if(disposed)return;refreshFocus(current.Options);foreach(var key in statuses.Keys)RefreshStatus(key,current);}
            catch{foreach(var row in statuses.Values)row.LiveMarker.Opacity=0;}finally{reading=false;}
        };timer.Start();return()=>{disposed=true;timer.Stop();};
    }
    private void OpenDuoTelemetrySettings(string key)
    {
        var page=new ClockNativeSettingsPage{_device=DuoDevice,_panelOwner=_panelOwner??this,_duoTelemetryKey=key};page.OpenPanel(ClockSettingsSection.DuoTelemetry);
    }
    private void SaveTelemetryValue(string key,string value,int delay=150,int? output=null){var values=new Dictionary<string,string>{{key,value}};if(!key.StartsWith("t",StringComparison.Ordinal))DuoOutputValues(values,output);QueueSave("duo:telemetry:"+(output??_duoEditOutput)+":"+key,async token=>{await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/settings",values,token);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);},delay);}
    private async Task WaitForDuoWritesAsync(){while(_pendingSaves.Count>0||_savesRunning>0)await Task.Delay(40);}
    private Action? BuildDuoTelemetryOutputSettings(DuoTelemetry config,string key){
        int bit=key=="nowplaying"?1:key=="input"?2:key=="notifications"?4:0;if(bit==0){_duoEditOutput=0;return BuildDuoTelemetrySettings(config,key);}
        bool separate=(config.SeparateMask&bit)!=0;if(!separate)_duoEditOutput=0;
        var shared=Toggle(!separate);shared.Toggled+=async(_,_)=>{shared.IsEnabled=false;try{await WaitForDuoWritesAsync();await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/outputs",new Dictionary<string,string>{{"source",key},{"shared",shared.IsOn?"1":"0"}},CancellationToken.None);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);Reload(Surface);}catch(Exception e){ShowError(FriendlyError(e));}finally{shared.IsEnabled=true;}};
        Add(SettingsCard("\uE71B",L("Aceleași setări pentru ambele ieșiri","Use the same settings for both outputs"),null,shared));
        _duoEditOutput=0;
        if(key=="notifications")return BuildDuoNotificationProfiles(config);
        AddDuoTelemetryTarget(config,key);var target=config.Targets[key];
        var outputs=target=="a"?new[]{0}:target=="b"?new[]{1}:separate?new[]{0,1}:new[]{0};
        var sections=new List<List<List<UIElement>>>();
        foreach(int output in outputs){
            int bank=separate?output:0;var view=config.ForOutput(key,bank);view.Targets=config.Targets;
            string suffix=target=="both"&&!separate?"":" · "+(output==0?L("Ieșirea A","Output A"):L("Ieșirea B","Output B"));
            var host=new StackPanel();var previous=_buildTarget;_buildTarget=host;
            try{BuildDuoTelemetrySettings(view,key,false,bank,suffix);}finally{_buildTarget=previous;}
            var groups=new List<List<UIElement>>();
            foreach(var element in host.Children.ToList()){
                bool heading=element is TextBlock text&&Equals(text.Tag,SectionTag)||element is Panel panel&&panel.Children.OfType<TextBlock>().Any(t=>Equals(t.Tag,SectionTag));
                if(heading||groups.Count==0)groups.Add(new());host.Children.Remove(element);groups[^1].Add(element);
            }
            sections.Add(groups);
        }
        for(int category=0;category<sections.Max(g=>g.Count);category++)foreach(var groups in sections)if(category<groups.Count)foreach(var element in groups[category])Add(element);
        return null;
    }
    private void AddDuoTelemetryTarget(DuoTelemetry config,string key){var target=ChoiceBox([(L("Ambele ieșiri","Both outputs"),"both"),(L("Ieșirea A","Output A"),"a"),(L("Ieșirea B","Output B"),"b")],config.Targets[key]);target.SelectionChanged+=async(_,_)=>{target.IsEnabled=false;await WaitForDuoWritesAsync();await LightDuoDeviceApi.PostAsync(DuoDevice,"/telemetry/settings",new Dictionary<string,string>{{"t"+DuoTelemetry.SourceIndex(key),ChoiceValue(target)=="a"?"1":ChoiceValue(target)=="b"?"2":"0"}},CancellationToken.None);LightDuoRuntime.InvalidateTelemetry(DuoDevice.Id);Reload(Surface);};Add(SettingsCard("\uEA80",L("Ieșiri","Outputs"),null,target));}

    private Action? BuildDuoTelemetrySettings(DuoTelemetry config,string key,bool showTarget=true,int bank=0,string sectionSuffix="")
    {
        if(key=="focus")return BuildDuoFocusSettings(config.Options);
        
        if(key=="notifications")return BuildDuoNotificationProfiles(config);

        if(showTarget)AddDuoTelemetryTarget(config,key);
        ComboBox Choice(string field,string glyph,string ro,string en,(string,string)[] options)
        {var box=ChoiceBox(options,config.Number(field).ToString(Inv));box.SelectionChanged+=(_,_)=>SaveTelemetryValue(field,ChoiceValue(box),output:bank);Add(SettingsCard(glyph,L(ro,en),null,box));return box;}
        void Slider(string field,string glyph,string ro,string en,int min,int max,int fallback,string suffix="%")
        {var slider=NewSlider(min,max,config.Number(field,fallback),220);slider.ValueChanged+=(_,_)=>SaveTelemetryValue(field,((int)slider.Value).ToString(Inv),200,bank);Add(SettingsCard(glyph,L(ro,en),null,SliderWithValue(slider,v=>$"{v:0}{suffix}")));}
        FrameworkElement Color(string field)
        {var card=SettingsCard("\uE790",L("Culoare","Color"),null,DuoColorButton(DuoTelemetryMath.Hex((uint)config.Number(field,0x00bfff)),value=>SaveTelemetryValue(field,Convert.ToUInt32(value[1..],16).ToString(Inv),output:bank)));Add(card);return card;}
        if(key=="nowplaying")
        {
            AddSection(L("Sursă","Source")+sectionSuffix);Choice("mediaKind",PriorityGlyph("nowplaying"),"Surse media","Media sources",[(L("Toate playerele","All players"),"0"),(L("Doar muzică","Music only"),"1"),(L("Doar video","Video only"),"2")]);
            AddSection(L("Aspect","Appearance")+sectionSuffix);var mode=Choice("audioMode","\uE790","Mod de iluminare","Lighting mode",[(L("Culoare fixă","Solid color"),"0"),(L("Curcubeu","Rainbow"),"1"),(L("Spectru audio","Audio spectrum"),"2")]);var color=Color("audioColor");color.Visibility=ChoiceValue(mode)=="0"?Visibility.Visible:Visibility.Collapsed;mode.SelectionChanged+=(_,_)=>color.Visibility=ChoiceValue(mode)=="0"?Visibility.Visible:Visibility.Collapsed;
            AddSection(L("Reacție","Reaction")+sectionSuffix);Slider("audioSensitivity","\uE767","Sensibilitate","Sensitivity",10,300,100);Slider("audioSmoothing","\uE9D9","Netezire","Smoothing",0,100,65);
            BuildDuoAudioRange(config,"now",bank,sectionSuffix);BuildDuoSpectrum(config,mode,bank,sectionSuffix);
        }
        else if(key=="input")
        {
            AddSection(L("Comenzi","Input")+sectionSuffix);
            Choice("inputDevices","\uE765","Dispozitive","Devices",[(L("Tastatură și controller","Keyboard and controller"),"3"),(L("Tastatură","Keyboard"),"1"),("Controller","2")]);
            Choice("inputMode","\uE9D9","Reacție","Reaction",[(L("Flash la apăsare","Flash on press"),"0"),(L("Cât timp este apăsat","While held"),"1"),(L("Intensitate cumulată","Build intensity"),"2")]);
            Slider("inputKeys","\uE765","Taste/butoane simultane","Simultaneous keys/buttons",1,10,1,"");Slider("inputSensitivity","\uE767","Sensibilitate","Sensitivity",10,300,100);Slider("inputDecay","\uE823","Durată de stingere","Release time",50,5000,500," ms");var inputColor=Color("inputColor");BuildDuoInputAppearance(config,inputColor,bank,sectionSuffix);

        }
        else if(key=="monitor")
        {
            var modulation=Choice("monitorMod","\uE767","Luminozitate sincronizată","Brightness modulation",[(L("Oprită","Off"),"0"),(L("Audio PC","PC audio"),"1"),("Keyboard/Controller Input","2")]);
            BuildDuoMonitorAudio(config,modulation);DuoTuningSlider(config.Tuning,"monitorSmoothing",L("Netezire culoare","Color smoothing"),0,100);BuildDuoMonitorControls(config);
            return BuildDuoMonitorPreview(false);
        }

        return null;
    }
}
