using OctoglowSender.Devices.Macro.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Notifications.Management;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private void RefreshCloudManager(){if(_macroPanel is not null)RebuildMacroPanel();else RenderMacroSection();}
    private readonly SemaphoreSlim _cloudManagerSaveGate = new(1, 1);
    private async Task SaveCloudManagerAsync(int? presence=null,int[]? order=null,int? media=null,int? voice=null){
        await _cloudManagerSaveGate.WaitAsync();
        try {
            // Merge only after earlier commands commit, so adjacent sliders or
            // a reorder cannot restore an older value in another field.
            var st=_configuration!.Studio;
            var p=presence??st.TilePresence;var o=order??st.TileOrder;var m=media??st.MediaSensitivity;var v=voice??st.VoiceSensitivity;
            await StudioSave($"OMANAGER {p} {string.Join(' ',o)} {m} {v}");
            st.TilePresence=p;st.TileOrder=o;st.MediaSensitivity=m;st.VoiceSensitivity=v;
        } finally { _cloudManagerSaveGate.Release(); }
    }
    private async Task SetCloudTileEnabledAsync(int bit,bool enabled){
        var config=_configuration!;var st=config.Studio;
        if(bit==2&&enabled&&await UserNotificationListener.Current.RequestAccessAsync()!=UserNotificationListenerAccessStatus.Allowed)
            throw new InvalidOperationException(M("Windows nu a acordat acces la notificări.","Windows did not grant notification access."));
        await _cloudManagerSaveGate.WaitAsync();
        try {
            var mask=enabled?st.Mask|bit:st.Mask&~bit;
            await StudioSave($"OINTEGRATIONS {mask} {st.Bus} {st.Mode}");st.Mask=mask;
            var tiles=enabled?config.PriorityTileMask|bit:config.PriorityTileMask&~bit;
            await StudioSave($"OTILES {tiles}");config.PriorityTileMask=tiles;
        } finally { _cloudManagerSaveGate.Release(); }
    }
    private FrameworkElement CloudPriorityRow(string glyph,string title,string description,FrameworkElement actions){
        var grid=new Grid{ColumnSpacing=12,MinHeight=40};
        foreach(var width in new[]{GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})grid.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
        var grip=new FontIcon{Glyph="\uE76F",FontSize=14,Opacity=.5,VerticalAlignment=VerticalAlignment.Center};ToolTipService.SetToolTip(grip,M("Trage ca să muți","Drag to move"));grid.Children.Add(grip);
        var icon=new FontIcon{Glyph=glyph,FontSize=20,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(icon,1);grid.Children.Add(icon);
        var text=new StackPanel{Spacing=1,VerticalAlignment=VerticalAlignment.Center};text.Children.Add(new TextBlock{Text=title,TextWrapping=TextWrapping.Wrap});text.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,Opacity=.72,Style=(Style)Application.Current.Resources["CaptionTextBlockStyle"]});Grid.SetColumn(text,2);grid.Children.Add(text);
        Grid.SetColumn(actions,3);grid.Children.Add(actions);var card=Card();card.Padding=new Thickness(10,8,16,8);card.Child=grid;return card;
    }
    private void RenderCloudPrioritySection(){
        var config=_configuration!;var st=config.Studio;
        IntegrationContent.Children.Add(Heading(M("Tile-uri prioritare","Priority tiles")));
        IntegrationContent.Children.Add(Explanation(M("Trage tile-urile pentru a schimba prioritatea. Prima activitate disponibilă apare peste tile-ul principal.","Drag tiles to change priority. The first available activity appears over the main tile.")));
        // Keep every row in layout during dragging, as in Clock's tile manager.
        // ListView's built-in reorder template collapses its measured height.
        var list = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
        int? dragging = null;
        var markers = new List<FrameworkElement>();
        void HideMarkers() { foreach (var marker in markers) marker.Visibility = Visibility.Collapsed; }
        var reorderBusy = false;
        foreach(var bit in st.TileOrder){
            if((st.TilePresence&bit)==0)continue;
            var page=bit==1?IntegrationPage.Media:bit==2?IntegrationPage.Notifications:IntegrationPage.Voice;
            var h=IntegrationHeader(page);var title=bit==1?DeviceSettingsLabels.NowPlaying:h.Title;
            var controls=new StackPanel{Orientation=Orientation.Horizontal,Spacing=4,VerticalAlignment=VerticalAlignment.Center};
            var toggle=new ToggleSwitch{MinWidth=0,Margin=new Thickness(8,0,-12,0),IsOn=(st.Mask&config.PriorityTileMask&bit)!=0,OnContent="",OffContent=""};
            toggle.Toggled+=async(_,_)=>{if(!toggle.IsEnabled)return;toggle.IsEnabled=false;try{await SetCloudTileEnabledAsync(bit,toggle.IsOn);}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}finally{RefreshCloudManager();}};

            var remove=ClockNativeSettingsPage.TransparentIconButton("\uE74D",16);remove.IsEnabled=st.ManagerSupported;
            ToolTipService.SetToolTip(remove,M("Șterge tile-ul","Remove tile"));
            remove.Click+=async(_,_)=>{
                if (!await ConfirmCloudTileRemovalAsync(title)) return;
                remove.IsEnabled=false;
                try{await SetCloudTileEnabledAsync(bit,false);await SaveCloudManagerAsync(presence:st.TilePresence&~bit);RefreshCloudManager();}
                catch(Exception e){remove.IsEnabled=true;ShowMacroMessage(InfoBarSeverity.Error,e.Message);}
            };
            var settings=ClockNativeSettingsPage.TransparentIconButton("\uE713",16);
            ToolTipService.SetToolTip(settings,M("Setări","Settings"));settings.Click+=async(_,_)=>await ShowCloudTileSettingsAsync(bit);
            if(bit!=2)controls.Children.Add(settings);controls.Children.Add(remove);controls.Children.Add(toggle);
            FrameworkElement row;
            if(bit==2)row=CloudPriorityRow(h.Glyph,title,M("Notificările recente din Windows.","Recent Windows notifications."),controls);
            else row=CloudPriorityRow(h.Glyph,title,M("Se afișează automat când are activitate.","Shown automatically while active."),controls);
            var before = ClockNativeSettingsPage.DropMarker(VerticalAlignment.Top);
            var after = ClockNativeSettingsPage.DropMarker(VerticalAlignment.Bottom);
            markers.Add(before); markers.Add(after);
            if (row is Border { Child: Grid layout }) { layout.Children.Add(before); layout.Children.Add(after); }
            row.Tag=bit; row.CanDrag=st.ManagerSupported; row.AllowDrop=st.ManagerSupported;
            row.Transitions = new Microsoft.UI.Xaml.Media.Animation.TransitionCollection { new Microsoft.UI.Xaml.Media.Animation.RepositionThemeTransition() };
            row.DragStarting += (_, e) => {
                if (reorderBusy) { e.Cancel = true; return; }
                dragging = bit; row.Opacity = .5;
                e.AllowedOperations = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move;
                e.Data.RequestedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move;
                e.Data.SetText("octoglow-cloud-tile:" + bit);
            };
            row.DropCompleted += (_, _) => { dragging = null; row.Opacity = 1; HideMarkers(); };
            row.DragLeave += (_, _) => HideMarkers();
            row.DragOver += (_, e) => {
                HideMarkers();
                if (dragging is null || dragging == bit || reorderBusy) return;
                (e.GetPosition(row).Y >= row.ActualHeight / 2 ? after : before).Visibility = Visibility.Visible;
                e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move;
                e.DragUIOverride.Caption = M("Mută tile-ul aici", "Move tile here");
                e.Handled = true;
            };
            row.Drop += async (_, e) => {
                if (dragging is not int source || source == bit || reorderBusy) return;
                e.Handled = true; reorderBusy = true; HideMarkers();
                var order = list.Children.Cast<FrameworkElement>().Select(r => (int)r.Tag).ToList();
                order.Remove(source);
                var at = order.IndexOf(bit) + (e.GetPosition(row).Y >= row.ActualHeight / 2 ? 1 : 0);
                order.Insert(at, source);
                var moved = list.Children.Cast<FrameworkElement>().First(r => (int)r.Tag == source);
                list.Children.Remove(moved); list.Children.Insert(at, moved); moved.Opacity = 1;
                try { await SaveCloudManagerAsync(order: order.Concat(st.TileOrder.Where(b => (st.TilePresence & b) == 0)).ToArray()); }
                catch(Exception error) { ShowMacroMessage(InfoBarSeverity.Error, error.Message); }
                finally { reorderBusy = false; RefreshCloudManager(); }
            };
            list.Children.Add(row);
        }
        IntegrationContent.Children.Add(list);
        IntegrationContent.Children.Add(CloudAddTileButton());
        if(!st.ManagerSupported)IntegrationContent.Children.Add(Explanation(M("Încarcă firmware-ul Cloud nou pentru ștergere, reordonare și sensibilitate.","Upload the new Cloud firmware for removal, reordering and sensitivity.")));
    }
    private FrameworkElement CloudTilePreview(int theme,int sampleKind=0){
        var bitmap=new Microsoft.UI.Xaml.Media.Imaging.WriteableBitmap(128,32);
        var image=new Image{Source=bitmap,Width=256,Height=64,Stretch=Stretch.Fill};
        var panel=new StackPanel{Spacing=8,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,12,0,12)};
        panel.Children.Add(new TextBlock{Text=M("Previzualizare cu date demonstrative","Preview with sample data"),HorizontalAlignment=HorizontalAlignment.Center});
        panel.Children.Add(new Border{CornerRadius=new CornerRadius(8),Padding=new Thickness(8),Background=(Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],Child=image});
        var owner = new object();
        var frame = new OledPreviewFrame();
        var caption = (TextBlock)panel.Children[0];
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        bool pending = false, loaded = false, retrying = false;
        int generation = 0;
        bool IsCurrent(int request) => request == generation && loaded && _isLoaded &&
            _serial.IsConnected && ReferenceEquals(_cloudEditorPreviewOwner, owner);
        timer.Tick += async (_, _) =>
        {
            int request = generation;
            if (pending || !IsCurrent(request) || image.ActualHeight == 0) return;
            pending = true;
            try
            {
                var data = await _serial.TryReadOledPixelsAsync(theme, sampleKind);
                if (data is null || !IsCurrent(request)) return;
                PaintOledBitmap(bitmap, frame, data);
                if (retrying)
                {
                    caption.Text = M("Previzualizare cu date demonstrative", "Preview with sample data");
                    timer.Interval = TimeSpan.FromMilliseconds(100);
                    retrying = false;
                }
            }
            catch (Exception error)
            {
                if (!IsCurrent(request)) return;
                if (!retrying)
                {
                    caption.Text = M("Previzualizarea se reîncearcă…", "Retrying preview…");
                    timer.Interval = TimeSpan.FromMilliseconds(500);
                    retrying = true;
                }
                System.Diagnostics.Debug.WriteLine(error.Message);
            }
            finally { pending = false; }
        };
        panel.Loaded += (_, _) => { ++generation; loaded = true; _cloudEditorPreviewOwner = owner; timer.Start(); };
        panel.Unloaded += (_, _) =>
        {
            ++generation;
            loaded = false;
            if (ReferenceEquals(_cloudEditorPreviewOwner, owner)) _cloudEditorPreviewOwner = null;
            timer.Stop();
        };
        return panel;
    }
    private FrameworkElement CloudPriorityEditor(int bit){
        if(bit==2)return CloudTilePreview(19);
        var st=_configuration!.Studio;var content=new StackPanel{Spacing=8,HorizontalAlignment=HorizontalAlignment.Stretch};
        async Task Option(int index,int value){
            await _cloudAppearanceSaveGate.WaitAsync();
            try { var next=(int[])st.Options[18].Clone();next[index]=value;await StudioSave($"OPTS 18 {string.Join(' ',next)}");next.CopyTo(st.Options[18],0); }
            finally { _cloudAppearanceSaveGate.Release(); }
        }
        FrameworkElement? sensitivity=null;ToggleSwitch? miniToggle=null;
        if(bit==1){
            var mini=ClockNativeSettingsPage.Toggle(st.Options[18][2]==1);
            miniToggle=mini;
            content.Children.Add(ClockNativeSettingsPage.SettingsCard("\uE9D9",DeviceSettingsLabels.MiniVisualizer,DeviceSettingsLabels.AudioLevelsDescription,mini));
            var styles=Choices([(M("Bare","Bars"),0),(M("Oglindă","Mirror"),1),(M("Puncte","Dots"),2)],st.Options[18][3]);
            var styleRow=ClockNativeSettingsPage.SettingsCard("\uE9D9",DeviceSettingsLabels.VisualizerStyle,"",styles);styleRow.Visibility=mini.IsOn?Visibility.Visible:Visibility.Collapsed;content.Children.Add(styleRow);
            mini.Toggled+=async(_,_)=>{try{await Option(2,mini.IsOn?1:0);styleRow.Visibility=mini.IsOn?Visibility.Visible:Visibility.Collapsed;if(sensitivity is not null)sensitivity.Visibility=styleRow.Visibility;}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}};
            styles.SelectionChanged+=async(_,_)=>{try{await Option(3,Selected(styles));}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}};
        }else{
            var styles=Choices([(M("Bare spectrale","Spectrum bars"),0),(M("Oglindă","Mirror"),1),(M("Osciloscop","Oscilloscope"),2),(M("Inele pulsante","Pulse rings"),3),(M("Panglici stereo","Stereo ribbons"),4),(M("Munți stereo","Stereo mountains"),5),(M("Particule","Particles"),6),(M("Nivel stereo","Stereo meters"),7)],st.Mode);
            styles.SelectionChanged+=async(_,_)=>{try{await StudioSave($"OINTEGRATIONS {st.Mask} {st.Bus} {Selected(styles)}");st.Mode=Selected(styles);}catch(Exception e){ShowMacroMessage(InfoBarSeverity.Error,e.Message);}};
            content.Children.Add(ClockNativeSettingsPage.SettingsCard("\uE9D9",M("Vizualizare","Visualization"),"",styles));
        }
        if(st.ManagerSupported){sensitivity=StudioSlider(DeviceSettingsLabels.Sensitivity,DeviceSettingsLabels.AudioSensitivityDescription,bit==1?st.MediaSensitivity:st.VoiceSensitivity,0,100,1,v=>bit==1?SaveCloudManagerAsync(media:v):SaveCloudManagerAsync(voice:v),"\uE767");sensitivity.Visibility=miniToggle is null||miniToggle.IsOn?Visibility.Visible:Visibility.Collapsed;content.Children.Add(sensitivity);}
        if(st.ManagerSupported)content.Children.Add(CloudTilePreview(bit==1?18:20));
        return content;
    }
}
