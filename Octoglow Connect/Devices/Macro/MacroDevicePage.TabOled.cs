using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender.Devices.Macro;
public sealed partial class MacroDevicePage
{
    private FrameworkElement BuildTabOled(int tab){
        var config=_configuration!;
        var options=new List<(string,int)>{(M("Tema implicită","Default theme"),255),(M("Clasic","Classic"),0),("Bongo Cat",1),(M("Taburi","Tabs"),2),(M("Minge săltăreață","Bouncing Ball"),3),(M("Ploaie Matrix","Matrix Rain"),4),(M("Câmp de stele","Starfield"),5),(M("Valuri","Wave Pattern"),6),(M("Plasmă","Plasma"),8)};
        if(config.InternetAccess)options.Add((M("Oră","Clock"),9));
        options.AddRange([(M("Topografie","Topography"),10),(M("Licurici","Fireflies"),11),(M("Ninsoare","Snow"),12),(M("Orbite","Orbit"),13),("Radar",14),(M("Unde concentrice","Ripples"),15),(M("Desen","Canvas"),16),(M("Animație proprie","Custom animation"),17),("Media Player",18),(M("Notificări","Notifications"),19),("Voicemeeter",20)]);
        if(!config.InternetAccess && config.TabOledThemes[tab-1]==9)options.Add((M("Oră · integrare oprită","Clock · integration disabled"),9));
        if(config.SupportsTileManager)options.RemoveAll(item=>item.Item2>=18&&item.Item2!=255);
        var choice=Choices(options.ToArray(),config.TabOledThemes[tab-1]);
        choice.SelectionChanged+=async(_,_)=>{
            if(!choice.IsEnabled)return;choice.IsEnabled=false;var old=config.TabOledThemes[tab-1];
            try{var theme=Selected(choice);await StudioSave($"TABOLED {tab} {theme}");config.TabOledThemes[tab-1]=theme;_serial.SetStudioState(config);UpdateCloudOled();}
            catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);choice.SelectedItem=choice.Items.OfType<ComboBoxItem>().FirstOrDefault(i=>(int)i.Tag==old);}
            finally{choice.IsEnabled=true;}
        };
        var rows=new StackPanel{Padding=new Thickness(16)};
        rows.Children.Add(SettingCard("\uE7F4",M("Temă pentru acest tab","Theme for this tab"),M("Se aplică automat când tabul devine activ. Setările temei se schimbă din Ecran.","Applied automatically when this tab becomes active. Edit theme options under Display."),choice));return rows;
    }
}
