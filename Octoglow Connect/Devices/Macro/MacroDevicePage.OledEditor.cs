using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private async Task EditOledFramesAsync(bool animated)
    {
        if (_cloudDialog is not null || XamlRoot is not {} xamlRoot) return;
        var config = _configuration!; var studio = config.Studio;
        var document = new OledPixelDocument(studio.Frames, studio.FrameCount);
        var scale = Math.Clamp((int)((xamlRoot.Size.Width - 130) / 128), 2, 7);
        var bitmap = new WriteableBitmap(128 * scale, 32 * scale);
        // Reuse the raster during pointer movement rather than allocating a
        // large bitmap-sized array for every input event.
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        var picture = new Image { Source = bitmap, Width = 128 * scale, Height = 32 * scale, Stretch = Stretch.None };
        var drawing = new Border { Child = picture, Background = new SolidColorBrush(ColorHelper.FromArgb(255,32,34,39)),
            CornerRadius = new CornerRadius(6), Width = picture.Width, Height = picture.Height };
        var status = new TextBlock { Opacity = .72, TextWrapping = TextWrapping.Wrap };
        var errors = new InfoBar { IsOpen = false, IsClosable = true, Severity = InfoBarSeverity.Error };
        var tabs = new TabView { IsAddTabButtonVisible = animated, CanReorderTabs = false, TabWidthMode = TabViewWidthMode.SizeToContent };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
        var tools = new Dictionary<OledPixelDocument.Tool, ToggleButton>();
        var selected = OledPixelDocument.Tool.Pen;
        var strokeTool = selected;
        bool drawingNow = false, rebuilding = false, playing = false;
        byte[] stamp = CloudIconCatalog.Get(1); int stampWidth = 24, stampHeight = 32;
        string stampText = "Octoglow";
        byte[] textRaster = OledPixelFont.Raster(stampText, out int textWidth, out int textHeight);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(studio.Delay) };
        Button IconButton(string glyph, string label)
        {
            var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 17 }, Padding = new Thickness(9), MinWidth=36 };
            ToolTipService.SetToolTip(button,label);AutomationProperties.SetName(button,label);return button;
        }
        void Separator() => toolbar.Children.Add(new Border { Width=1, Height=24, Margin=new Thickness(6,0,6,0),
            Background=(Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"], VerticalAlignment=VerticalAlignment.Center });
        var undo=IconButton("\uE7A7",M("Anulează (Ctrl+Z)","Undo (Ctrl+Z)"));
        var redo=IconButton("\uE7A6",M("Refă (Ctrl+Y)","Redo (Ctrl+Y)"));
        var play=IconButton("\uE768",M("Redă / oprește animația","Play / stop animation"));
        void StopPlayback(){playing=false;timer.Stop();play.Content=new FontIcon{Glyph="\uE768",FontSize=17};}
        void Refresh()
        {
            for(int y=0;y<32;y++)for(int x=0;x<128;x++)
            {
                bool lit=OledPixelDocument.Pixel(document.Current,x,y);
                for(int dy=0;dy<scale;dy++)for(int dx=0;dx<scale;dx++)
                {
                    int i=((y*scale+dy)*bitmap.PixelWidth+x*scale+dx)*4;
                    byte shade=lit?(byte)245:(byte)(scale>=5&&(dx==scale-1||dy==scale-1)?45:30);
                    pixels[i]=pixels[i+1]=pixels[i+2]=shade;pixels[i+3]=255;
                }
            }
            using(var stream=bitmap.PixelBuffer.AsStream()){stream.Position=0;stream.Write(pixels);}
            bitmap.Invalidate();undo.IsEnabled=document.CanUndo;redo.IsEnabled=document.CanRedo;
            status.Text=M($"128 × 32 pixeli · Cadrul {document.Index+1} · Shift: forme regulate / linie la 45° · Clic dreapta: radieră",
                $"128 × 32 pixels · Frame {document.Index+1} · Shift: regular shapes / 45° line · Right-click: erase");
        }
        void RebuildTabs()
        {
            rebuilding=true;tabs.TabItems.Clear();
            for(int i=0;i<(animated?document.Count:1);i++)tabs.TabItems.Add(new TabViewItem{Header=M($"Cadru {i+1}",$"Frame {i+1}"),IsClosable=animated&&document.Count>1});
            tabs.IsAddTabButtonVisible=animated&&document.Count<4;tabs.SelectedIndex=document.Index;rebuilding=false;Refresh();
        }
        void SelectTool(OledPixelDocument.Tool tool)
        {
            StopPlayback();selected=tool;
            foreach(var (key,button) in tools)
            {
                button.IsChecked=key==tool;
                button.Background=key==tool?new SolidColorBrush(ColorHelper.FromArgb(255,0,120,212)):(Brush)Application.Current.Resources["ControlFillColorDefaultBrush"];
                button.Foreground=key==tool?new SolidColorBrush(Colors.White):(Brush)Application.Current.Resources["TextFillColorPrimaryBrush"];
            }
        }
        ToggleButton ToolButton(OledPixelDocument.Tool tool,string glyph,string label)
        {
            var button=new ToggleButton{Content=new FontIcon{Glyph=glyph,FontSize=17},Padding=new Thickness(9),MinWidth=36};
            ToolTipService.SetToolTip(button,label);AutomationProperties.SetName(button,label);
            button.Click+=(_,_)=>SelectTool(tool);tools.Add(tool,button);toolbar.Children.Add(button);return button;
        }
        ToolButton(OledPixelDocument.Tool.Pen,"\uED63",M("Pix (P)","Pen (P)"));
        ToolButton(OledPixelDocument.Tool.Eraser,"\uE75C",M("Radieră (E)","Eraser (E)"));
        ToolButton(OledPixelDocument.Tool.Rectangle,"\uE739",M("Dreptunghi / pătrat (R)","Rectangle / square (R)"));
        ToolButton(OledPixelDocument.Tool.Circle,"\uEA3A",M("Cerc (C)","Circle (C)"));
        ToolButton(OledPixelDocument.Tool.Ellipse,"\uE91F",M("Oval (O)","Ellipse (O)"));
        ToolButton(OledPixelDocument.Tool.Line,"\uE738",M("Linie (L)","Line (L)"));
        Separator();toolbar.Children.Add(undo);toolbar.Children.Add(redo);Separator();
        var textTool=ToolButton(OledPixelDocument.Tool.Text,"\uE8D2",M("Text (T)","Text (T)"));
        var textInput=new TextBox{Header=M("Text de plasat","Text to place"),Text=stampText,MaxLength=21,Width=250};
        var textHint=new TextBlock{Text=M("Alege textul, apoi apasă pe canvas unde îl dorești.","Choose text, then click the canvas to place it."),MaxWidth=250,TextWrapping=TextWrapping.Wrap};
        textInput.TextChanged+=(_,_)=>{stampText=textInput.Text;textRaster=OledPixelFont.Raster(stampText,out textWidth,out textHeight);};
        var textFlyout=new Flyout{Content=new StackPanel{Spacing=8,Children={textInput,textHint}}};textTool.Click+=(_,_)=>textFlyout.ShowAt(textTool);
        var stampTool=ToolButton(OledPixelDocument.Tool.Stamp,"\uE8B9",M("Ștampilă (S)","Stamp (S)"));
        var stampGrid=new Grid{ColumnSpacing=6,RowSpacing=6};
        for(int i=0;i<5;i++)stampGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        for(int i=0;i<4;i++)stampGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var stampFlyout=new Flyout{Content=stampGrid};stampTool.Click+=(_,_)=>stampFlyout.ShowAt(stampTool);
        for(int id=1;id<=20;id++)
        {
            var iconId=id;var button=new Button{Content=CloudIconImage(id,24,32),Padding=new Thickness(8)};
            ToolTipService.SetToolTip(button,CloudIconNames()[id]);AutomationProperties.SetName(button,CloudIconNames()[id]);
            Grid.SetRow(button,(id-1)/5);Grid.SetColumn(button,(id-1)%5);stampGrid.Children.Add(button);
            button.Click+=(_,_)=>{stamp=CloudIconCatalog.Get(iconId);SelectTool(OledPixelDocument.Tool.Stamp);stampFlyout.Hide();};
        }
        Separator();
        var clear=IconButton("\uE74D",M("Șterge cadrul","Clear frame"));toolbar.Children.Add(clear);
        var confirmClear=new Button{Content=M("Șterge cadrul","Clear frame"),HorizontalAlignment=HorizontalAlignment.Right};
        var clearFlyout=new Flyout{Content=new StackPanel{Spacing=12,Children={new TextBlock{Text=M("Ștergi toți pixelii din cadrul curent? Poți reveni cu Anulează.","Clear every pixel in this frame? You can undo this action."),TextWrapping=TextWrapping.Wrap,MaxWidth=270},confirmClear}}};
        clear.Flyout=clearFlyout;confirmClear.Click+=(_,_)=>{StopPlayback();document.Clear();Refresh();clearFlyout.Hide();};
        Separator();
        var export=IconButton("\uEDE1",M("Exportă octeții C++","Export C++ bytes"));toolbar.Children.Add(export);
        var exportText=new TextBox{AcceptsReturn=true,IsReadOnly=true,TextWrapping=TextWrapping.NoWrap,FontFamily=new FontFamily("Consolas"),Width=400,Height=240};
        var copy=new Button{Content=M("Copiază","Copy")};
        copy.Click+=(_,_)=>{var data=new DataPackage();data.SetText(exportText.Text);Clipboard.SetContent(data);};
        var exportFlyout=new Flyout{Content=new StackPanel{Spacing=8,Children={exportText,copy}}};export.Flyout=exportFlyout;
        exportFlyout.Opening+=(_,_)=>exportText.Text=document.Export();
        var import=IconButton("\uE8B5",M("Importă octeți","Import bytes"));toolbar.Children.Add(import);
        var importText=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,PlaceholderText="0x80, 0x00, …",FontFamily=new FontFamily("Consolas"),MaxLength=32768,Width=400,Height=180};
        var importError=new TextBlock{TextWrapping=TextWrapping.Wrap,MaxWidth=400};
        var importApply=new Button{Content=M("Încarcă în cadrul curent","Load into current frame")};
        var importFlyout=new Flyout{Content=new StackPanel{Spacing=8,Children={new TextBlock{Text=M("512 octeți · 128 × 32 · rânduri de la stânga la dreapta","512 bytes · 128 × 32 · rows from left to right")},importText,importError,importApply}}};
        import.Flyout=importFlyout;
        importApply.Click+=(_,_)=>{try{var bytes=OledPixelDocument.ParseBytes(importText.Text);StopPlayback();document.Replace(bytes);Refresh();importError.Text="";importFlyout.Hide();}catch(Exception e)when(e is FormatException or OverflowException){importError.Text=M("Introdu exact 512 octeți valizi, între 0x00 și 0xFF. Cadrul nu a fost modificat.","Enter exactly 512 valid bytes, from 0x00 to 0xFF. The frame has not changed.");}};
        undo.Click+=(_,_)=>{StopPlayback();document.Undo();RebuildTabs();};redo.Click+=(_,_)=>{StopPlayback();document.Redo();RebuildTabs();};
        tabs.SelectionChanged+=(_,_)=>{if(!rebuilding&&tabs.SelectedIndex>=0){document.Commit();document.Index=tabs.SelectedIndex;Refresh();}};
        tabs.AddTabButtonClick+=(_,_)=>{StopPlayback();document.AddFrame();RebuildTabs();};
        tabs.TabCloseRequested+=(_,e)=>{StopPlayback();document.RemoveFrame(tabs.TabItems.IndexOf(e.Tab));RebuildTabs();};
        timer.Tick+=(_,_)=>{document.Index=(document.Index+1)%document.Count;tabs.SelectedIndex=document.Index;Refresh();};
        play.Click+=(_,_)=>{if(playing)StopPlayback();else{document.Commit();playing=true;timer.Start();play.Content=new FontIcon{Glyph="\uE769",FontSize=17};}};
        var duration=new Slider{Minimum=50,Maximum=1000,StepFrequency=50,Value=studio.Delay,Width=180};
        var timing=new TextBlock{Text=$"{studio.Delay} ms",VerticalAlignment=VerticalAlignment.Center};
        duration.ValueChanged+=(_,_)=>{timer.Interval=TimeSpan.FromMilliseconds(duration.Value);timing.Text=$"{duration.Value:0} ms";};
        var animationControls=new StackPanel{Orientation=Orientation.Horizontal,Spacing=12,Visibility=animated?Visibility.Visible:Visibility.Collapsed,Children={play,duration,timing}};
        static bool Shift()=>InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        void Draw(PointerRoutedEventArgs e)
        {
            var point=e.GetCurrentPoint(drawing).Position;
            document.Draw(strokeTool,(int)(point.X/scale),(int)(point.Y/scale),Shift(),strokeTool==OledPixelDocument.Tool.Text?textRaster:stamp,
                strokeTool==OledPixelDocument.Tool.Text?textWidth:stampWidth,strokeTool==OledPixelDocument.Tool.Text?textHeight:stampHeight);Refresh();
        }
        drawing.PointerPressed+=(_,e)=>{if(playing)return;var p=e.GetCurrentPoint(drawing);strokeTool=p.Properties.IsRightButtonPressed?OledPixelDocument.Tool.Eraser:selected;
            document.Begin((int)(p.Position.X/scale),(int)(p.Position.Y/scale));drawingNow=drawing.CapturePointer(e.Pointer);Draw(e);e.Handled=true;};
        drawing.PointerMoved+=(_,e)=>{if(drawingNow){Draw(e);e.Handled=true;}};
        drawing.PointerReleased+=(_,e)=>{if(!drawingNow)return;Draw(e);document.Commit();drawingNow=false;drawing.ReleasePointerCapture(e.Pointer);Refresh();};
        drawing.PointerCaptureLost+=(_,_)=>{if(drawingNow){drawingNow=false;document.Commit();Refresh();}};
        var root=new StackPanel{Spacing=14,Children={errors,tabs,new ScrollViewer{Content=toolbar,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollMode=ScrollMode.Disabled},
            new ScrollViewer{Content=drawing,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled},animationControls,status}};
        root.KeyDown+=(_,e)=>{
            if(FocusManager.GetFocusedElement(xamlRoot) is TextBox)return;
            bool control=InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
            if(control&&(e.Key==VirtualKey.Z||e.Key==VirtualKey.Y)){StopPlayback();if(e.Key==VirtualKey.Z&&!Shift())document.Undo();else document.Redo();RebuildTabs();e.Handled=true;return;}
            var tool=e.Key switch{VirtualKey.P=>OledPixelDocument.Tool.Pen,VirtualKey.E=>OledPixelDocument.Tool.Eraser,VirtualKey.R=>OledPixelDocument.Tool.Rectangle,VirtualKey.C=>OledPixelDocument.Tool.Circle,VirtualKey.O=>OledPixelDocument.Tool.Ellipse,VirtualKey.L=>OledPixelDocument.Tool.Line,VirtualKey.T=>OledPixelDocument.Tool.Text,VirtualKey.S=>OledPixelDocument.Tool.Stamp,_=>(OledPixelDocument.Tool?)null};
            if(!control&&tool is {} t){SelectTool(t);e.Handled=true;}
        };
        SelectTool(selected);RebuildTabs();
        var host=new ContentControl{Content=root};
        var dialog=new ContentDialog{XamlRoot=xamlRoot,RequestedTheme=ActualTheme,Title=DialogHeading.Create("\uE70F",animated?M("Editor de animații OLED","OLED animation editor"):M("Desen OLED","OLED canvas")),
            Content=new ScrollViewer{Content=host,MaxHeight=Math.Max(240,xamlRoot.Size.Height-230)},PrimaryButtonText=M("Aplică","Apply"),CloseButtonText=M("Anulează","Cancel"),DefaultButton=ContentDialogButton.None};
        dialog.Resources["ContentDialogMaxWidth"]=picture.Width+80;
        dialog.PrimaryButtonClick+=async(_,e)=>{
            var deferral=e.GetDeferral();StopPlayback();document.Commit();host.IsEnabled=false;dialog.IsPrimaryButtonEnabled=false;
            var upload=document.Frames.Select(f=>(byte[])f.Clone()).ToArray();
            try{await _serial.SaveStudioFramesAsync(upload,document.Count,(int)duration.Value);studio.Frames=upload;studio.FrameCount=document.Count;studio.Delay=(int)duration.Value;_serial.SetStudioState(config);}
            catch(Exception error){e.Cancel=true;errors.Message=error.Message;errors.IsOpen=true;}
            finally{host.IsEnabled=true;dialog.IsPrimaryButtonEnabled=true;deferral.Complete();}
        };
        _cloudDialog=dialog;
        try{await dialog.ShowAsync();}finally{timer.Stop();_cloudDialog=null;}
    }
}
