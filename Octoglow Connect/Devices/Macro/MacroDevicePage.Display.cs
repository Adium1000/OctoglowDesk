using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender.Devices.Macro;
public sealed partial class MacroDevicePage
{
    private void RenderDisplaySettings(){
        ContentHost.Children.Add(Heading(M("Ecran OLED","OLED display")));
        var config=_configuration;if(config?.SupportsOled!=true){ContentHost.Children.Add(Explanation(M("Actualizează firmware-ul Cloud pentru setările OLED.","Update Cloud firmware for OLED settings.")));return;}
        var st=config.Studio;
        if(st.Supported)ContentHost.Children.Add(StudioSlider(M("Luminozitate","Brightness"),M("Intensitatea ecranului OLED. 0 oprește ecranul.","OLED brightness. 0 turns the display off."),st.Brightness,0,100,1,async v=>{await StudioSave($"OBRIGHT {v}");st.Brightness=v;}));
        var shift=new ToggleSwitch{IsOn=config.OledPixelShift,OnContent="",OffContent=""};
        shift.Toggled+=async(_,_)=>{if(!shift.IsEnabled)return;shift.IsEnabled=false;try{await _serial.SaveOledAsync(config.OledTheme,shift.IsOn);config.OledPixelShift=shift.IsOn;}catch(Exception e){shift.IsOn=config.OledPixelShift;ShowMacroMessage(InfoBarSeverity.Error,e.Message);}finally{shift.IsEnabled=true;}};
        ContentHost.Children.Add(SettingCard("\uE7F4",M("Deplasare pixeli","Pixel shifting"),M("Mută imaginea cu 1 px în fiecare minut pentru reducerea uzurii OLED.","Moves the image by 1 px every minute to reduce OLED wear."),shift));
        ContentHost.Children.Add(Heading(M("Afișare", "Display content")));
        ContentHost.Children.Add(IntegrationLink("\uECA5",M("Manager de tile-uri","Tile Manager"),IntegrationPage.TileManager));
    }
    private void RenderCloudTileManager(){
        var config=_configuration;if(config is null)return;var st=config.Studio;
        if(_cloudManagerPage is not null){RenderCloudManagerSubPage();return;}
        RenderCloudAppearanceSection();
        IntegrationContent.Children.Add(Heading(M("Tile principal","Main tile")));
        var choices=new List<(string,int)>{(M("Clasic","Classic"),0),("Bongo Cat",1),(M("Taburi","Tabs"),2)};
        if(config.OledMaxTheme>=9){choices.AddRange([(M("Minge săltăreață","Bouncing Ball"),3),(M("Ploaie Matrix","Matrix Rain"),4),(M("Câmp de stele","Starfield"),5),(M("Valuri","Wave Pattern"),6),(M("Plasmă","Plasma"),8)]);if(config.InternetAccess)choices.Add((M("Oră","Clock"),9));}
        if(st.Supported)choices.AddRange([(M("Topografie","Topography"),10),(M("Licurici","Fireflies"),11),(M("Ninsoare","Snow"),12),(M("Orbite","Orbit"),13),("Radar",14),(M("Unde concentrice","Ripples"),15),(M("Desen","Canvas"),16),(M("Animație proprie","Custom animation"),17),(DeviceSettingsLabels.NowPlaying,18),(M("Notificări","Notifications"),19),("Voicemeeter",20)]);
        if(config.SupportsTileManager)choices.RemoveAll(item=>item.Item2>=18);
        var selected=config.OledTheme==7?0:config.OledTheme;var theme=Choices(choices.ToArray(),selected);
        theme.SelectionChanged+=async(_,_)=>{if(!theme.IsEnabled)return;theme.IsEnabled=false;try{await _serial.SaveOledAsync(Selected(theme),config.OledPixelShift);config.OledTheme=Selected(theme);_serial.SetStudioState(config);UpdateCloudOled();if(_macroPanel is not null)RebuildMacroPanel();else RenderMacroSection();}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}finally{theme.IsEnabled=true;}};
        var mainControls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var mainSettings = ClockNativeSettingsPage.TransparentIconButton("\uE713", 16);
        ToolTipService.SetToolTip(mainSettings, M("Setările tile-ului principal", "Main tile settings"));
        mainSettings.Click += async (_, _) => {
            if (config.OledTheme is 16 or 17) await EditOledFramesAsync(config.OledTheme == 17);
            else await ShowCloudDialogAsync(CloudThemeTitle(config.OledTheme), "\uECA5", BuildCloudMainTileEditor());
        };
        mainControls.Children.Add(theme); mainControls.Children.Add(mainSettings);
        IntegrationContent.Children.Add(SettingCard("\uECA5",M("Tile principal","Main tile"),M("Alege aspectul afișajului.","Choose the display appearance."),mainControls));
        if(config.SupportsTileManager){
            RenderCloudPrioritySection();

        }else IntegrationContent.Children.Add(Explanation(M("Încarcă firmware-ul nou pentru tile-uri prioritare.","Upload the new firmware for priority tiles.")));
    }
    private FrameworkElement BuildCloudMainTileEditor() {
        var config = _configuration!; var st = config.Studio;
        var content = new StackPanel { Spacing = 6 };
        if(!st.Supported){content.Children.Add(Explanation(M("Încarcă firmware-ul nou pentru opțiuni pe temă și editorul de cadre.","Upload the new firmware for per-theme options and the frame editor.")));return content;}
        var th=config.OledTheme;var options=st.Options[th];
        async Task SaveOption(int index,int value){
            await _cloudAppearanceSaveGate.WaitAsync();
            try { var next=(int[])options.Clone();next[index]=value;await StudioSave($"OPTS {th} {string.Join(' ',next)}");next.CopyTo(options,0); }
            finally { _cloudAppearanceSaveGate.Release(); }
        }
        if(th is >=3 and <=8 or >=10 and <=15)content.Children.Add(StudioSlider(M("Viteză","Speed"),"%",options[0],10,200,10,v=>SaveOption(0,v)));
        if(th==8){var invert=new ToggleSwitch{IsOn=options[1]!=0,OnContent="",OffContent=""};invert.Toggled+=async(_,_)=>{try{await SaveOption(1,invert.IsOn?1:0);}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}};content.Children.Add(SettingCard("\uE793",M("Inversează culorile","Invert colors"),"",invert));}
        void Choice(string title,int index,(string,int)[] values){var box=Choices(values,options[index]);box.SelectionChanged+=async(_,_)=>{try{await SaveOption(index,Selected(box));}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}};content.Children.Add(SettingCard("\uE8D2",title,"",box));}
        if(th==3)Choice(M("Număr de mingi","Ball count"),2,[("1",1),("2",2),("3",3)]);
        if(th==9){if(!st.AppearanceSupported)Choice("Font",2,[(M("Pixel","Pixel"),0),("Sans",1),("Mono",2)]);Choice(M("Afișare","Layout"),3,[("HH:MM:SS",0),("HH:MM",1),(M("Oră și dată","Time and date"),2)]);}
        if(th is 16 or 17){var edit=new Button{Content=M("Deschide editorul","Open editor")};edit.Click+=async(_,_)=>await EditOledFramesAsync(th==17);content.Children.Add(SettingCard("\uE70F",th==16?M("Canvas","Canvas"):M("Animație proprie","Custom animation"),M("128 × 32 pixeli. Până la 4 cadre, salvate pe placă.","128 × 32 pixels. Up to 4 frames, saved on the board."),edit));}
        if(th>=18)content.Children.Add(Explanation(M("Activează integrarea corespunzătoare în Integrări. Connect trebuie să ruleze; fără date apare mesajul de așteptare.","Enable the matching integration under Integrations. Connect must be running; a waiting message appears when no data arrives.")));
        content.Children.Add(CloudTilePreview(config.OledTheme));
        return content;
    }
}
