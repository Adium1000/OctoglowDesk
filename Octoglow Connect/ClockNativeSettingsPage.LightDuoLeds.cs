using System.Collections.ObjectModel;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.ApplicationModel.DataTransfer;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    private static string StripName(DuoLeds leds, int i) => string.IsNullOrWhiteSpace(leds.Names[i]) ? L("Banda ", "Strip ") + (i == 0 ? "A" : "B") : leds.Names[i];
    private static string OutputName(DuoLeds leds, int i) => leds.Sync ? L("Ieșirea A și ieșirea B", "Output A and Output B") : L("Ieșirea ", "Output ") + (i == 0 ? "A" : "B");
    private static (string Ro, string En, string Glyph)[] DuoIcons =>
    [
        ("Inițiale", "Initials", ""),
        ("Bandă LED", "LED strip", "\uEA80"),
        ("Birou", "Desk", "\uE977"),
        ("Monitor", "Monitor", "\uE7F4"),
        ("Lampă", "Lamp", "\uE781"),
        ("Pat", "Bed", "\uE708"),
        ("Canapea", "Sofa", "\uF0E3"),
        ("Gaming", "Gaming", "\uE7FC"),
        ("Raft", "Shelf", "\uE8F1"),
        ("Profil", "Profile", "\uE77B"),
        ("Acasă", "Home", "\uE80F"),
        ("Muncă", "Work", "\uE821"),
        ("Consolă", "Console", "\uE756"),
        ("Noapte", "Night", "\uEC46"),
        ("Zi", "Day", "\uE706"),
        ("Muzică", "Music", "\uE8D6"),
        ("Favorit", "Favorite", "\uE734"),
        ("Inimă", "Heart", "\uEB51"),
        ("Călătorii", "Travel", "\uE709"),
        ("Învățare", "Study", "\uE82D"),
        ("Sport", "Sport", "\uE805"),
        ("Cafea", "Coffee", "\uEC32"),
        ("Mașină", "Car", "\uE804"),
        ("Nor", "Cloud", "\uE753"),
        ("Ceas", "Clock", "\uE823"),
        ("Calendar", "Calendar", "\uE787"),
        ("Notificări", "Notifications", "\uE7E7"),
        ("Calculator", "Computer", "\uE977"),
        ("Fotografie", "Photography", "\uE722"),
        ("Film", "Film", "\uE714"),
        ("Căști", "Headphones", "\uE7F6"),
        ("Natură", "Nature", "\uE8BE"),
        ("Setări", "Settings", "\uE713"),
    ];
    private static string StripGlyph(DuoLeds leds, int i) => DuoIcons[Math.Clamp(leds.Icons[i], 0, DuoIcons.Length - 1)].Glyph is { Length: > 0 } g ? g : "\uEA80";
    private void BuildDuoOutputs(DuoLeds leds)
    {
        var gear = TransparentIconButton("\uE713", 18);
        AutomationProperties.SetName(gear, L("Setări ieșiri", "Output settings")); ToolTipService.SetToolTip(gear, L("Setări ieșiri", "Output settings"));
        Add(SectionWithAction(L("Ieșiri", "Outputs"), gear));
        gear.Click += async (_, _) =>
        {
            var sync = Toggle(leds.Sync);
            var body = SettingsCard("\uE895", L("Sincronizează benzile", "Sync strips"), L("Ambele ieșiri folosesc setările benzii A", "Both outputs use strip A settings"), sync);
            if (await ShowDuoDialog("\uE713", L("Setări ieșiri", "Output settings"), body, L("Gata", "Done")) == ContentDialogResult.Primary)
            {
                await RunActionAsync(gear, t => LightDuoDeviceApi.UpdateLedsAsync(DuoDevice, x => x.Sync = sync.IsOn, true, t)); Reload(Surface);
            }
        };

        for (int i = 0; i < (leds.Sync ? 1 : 2); i++)
        {
            int strip = i; var band = leds.Strips[i]; var toggle = Toggle(band.Enabled);
            toggle.Toggled += (_, _) => SaveDuoStrip(strip, s => s.Enabled = toggle.IsOn, "enabled");
            var edit = TransparentIconButton("\uE70F", 16); AutomationProperties.SetName(edit, L("Personalizează ", "Customize ") + StripName(leds, i));
            edit.Click += async (_, _) => { await CustomizeDuoStrip(leds, strip); Reload(Surface); };
            var content = NavCard(StripGlyph(leds, i), StripName(leds, i), OutputName(leds, i) + " · " + DuoEffectName(band.Effect), Inline(edit, toggle), () =>
                OpenSubPage(StripName(leds, strip), OutputName(leds, strip), s => BuildDuoStrip(DuoLeds.Read(s.Object("led").Raw), strip), StripGlyph(leds, strip)));
            if (leds.Icons[i] == 0 && content.Content is Grid g) { g.Children.RemoveAt(0); g.Children.Insert(0,new TextBlock { Text=Initials(StripName(leds,i)), MinWidth=24, FontSize=16, VerticalAlignment=VerticalAlignment.Center }); }
            Add(content);
        }
        AddSection("Telemetry"); AddPanelCard(ClockSettingsSection.DuoTelemetry);
    }
    private static string DuoEffectName(string effect) => effect switch { "rainbow" => L("Curcubeu", "Rainbow"), "fade" => "Fade", "flash" => "Flash", _ => L("Culoare fixă", "Solid color") };
    private void SaveDuoStrip(int index, Action<DuoStrip> edit, string key, int delay = 0, bool live = false)
    {
        Surface.SectionChildren = null;
        Task Write(CancellationToken t, bool commit) => LightDuoDeviceApi.UpdateLedsAsync(DuoDevice, x => edit(x.Strips[x.Sync ? 0 : index]), commit, t);
        if (live) QueueSave($"duo:{index}:{key}:live", t => Write(t, false), 0);
        QueueSave($"duo:{index}:{key}", t => Write(t, true), live ? 500 : delay);
    }
    private Action? BuildDuoStrip(DuoLeds leds, int index)
    {
        var strip = leds.Strips[leds.Sync ? 0 : index];
        Surface.Title.Text = StripName(leds, index); Surface.Description.Text = OutputName(leds, index);
        var power = Toggle(strip.Enabled); power.Toggled += (_, _) => SaveDuoStrip(index, s => s.Enabled = power.IsOn, "enabled");
        var edit = TransparentIconButton("\uE70F", 16); AutomationProperties.SetName(edit, L("Personalizează banda", "Customize strip"));
        edit.Click += async (_, _) => { await CustomizeDuoStrip(leds, index); Reload(Surface); };
        var actions = Inline(edit, power);
        Grid? headerGrid = null; int column = -1;
        if (Surface.Title.Parent is FrameworkElement titleParent && titleParent.Parent is Grid grid)
        {
            headerGrid = grid; column = Grid.GetColumn(Surface.Refresh);
            foreach (var child in grid.Children.OfType<FrameworkElement>()) if (Grid.GetColumn(child) >= column) Grid.SetColumn(child, Grid.GetColumn(child) + 1);
            grid.ColumnDefinitions.Insert(column, new ColumnDefinition { Width = GridLength.Auto }); Grid.SetColumn(actions, column); grid.Children.Add(actions);
        }
        else Add(SettingsCard(StripGlyph(leds, index), StripName(leds, index), OutputName(leds, index), actions));
        AddSection(L("Efect", "Effect"));
        var effectGrid = new Grid { ColumnSpacing = 4 };
        var effects = new[] { ("solid", "\uE790"), ("rainbow", "\uE7C3"), ("fade", "\uE9D9"), ("flash", "\uE945") };
        StackPanel? effectDetails = null;
        void RenderEffectDetails()
        {
            if (effectDetails is null) return;
            effectDetails.Children.Clear(); var previousTarget = _buildTarget; _buildTarget = effectDetails;
            try { BuildDuoEffectDetails(strip,index); } finally { _buildTarget = previousTarget; }
        }
        var buttons = new List<ToggleButton>();
        for (int i = 0; i < effects.Length; i++)
        {
            var effect = effects[i]; effectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var button = new ToggleButton { HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 0, Padding = new Thickness(4, 14, 4, 14), IsChecked = strip.Effect == effect.Item1,
                Content = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Children = { GlyphIcon(effect.Item2, 24), new TextBlock { Text = DuoEffectName(effect.Item1), FontSize = 12 } } } };
            AutomationProperties.SetName(button, DuoEffectName(effect.Item1)); buttons.Add(button); Grid.SetColumn(button, i); effectGrid.Children.Add(button);
            button.Click += (_, _) =>
            {
                foreach (var b in buttons) b.IsChecked = b == button;
                if (strip.Effect == effect.Item1) return;
                strip.Effect = effect.Item1; RenderEffectDetails();
                SaveDuoStrip(index,s => s.Effect = effect.Item1,"effect");
            };
        }
        Add(effectGrid);
        AddSection(L("Luminozitate", "Brightness"));
        var brightness = NewSlider(0, 100, strip.Brightness, 220);
        brightness.ValueChanged += (_, _) => { int value = (int)brightness.Value; SaveDuoStrip(index, s => s.Brightness = value, "brightness", live: true); };
        Add(SettingsCard("\uE706", L("Nivel", "Level"), L("Cât de puternic luminează banda", "How bright the strip shines"), SliderWithValue(brightness, Percent)));
        var auto = Toggle(strip.AutoDim); auto.Toggled += (_, _) => { SaveDuoStrip(index, s => s.AutoDim = auto.IsOn, "dim"); if (auto.IsOn) _ = SyncDuoTime(); };
        var night = NewSlider(0, 100, strip.NightBrightness, 200);
        night.ValueChanged += (_, _) => { int v = (int)night.Value; SaveDuoStrip(index, s => s.NightBrightness = v, "night", 300); };
        var from = TimeBox($"{strip.DimFrom / 60:00}:{strip.DimFrom % 60:00}"); var to = TimeBox($"{strip.DimTo / 60:00}:{strip.DimTo % 60:00}");
        void SaveTimes()
        {
            int a = (int)from.Time.TotalMinutes, b = (int)to.Time.TotalMinutes;
            if (a == b) { ShowError(L("Orele de început și sfârșit trebuie să fie diferite.", "Start and end times must be different.")); return; }
            SaveDuoStrip(index, s => { s.DimFrom = a; s.DimTo = b; }, "dimtime"); _ = SyncDuoTime();
        }
        from.TimeChanged += (_, _) => SaveTimes(); to.TimeChanged += (_, _) => SaveTimes();
        Add(ToggleGroup("\uE708", L("Dim automat", "Auto Dim"), L("Reduce luminozitatea noaptea", "Reduce brightness at night"), auto,
            [SubRow(L("Interval", "Schedule"), null, Inline(from, new TextBlock { Text = "–", VerticalAlignment = VerticalAlignment.Center }, to)), SubRow(L("Luminozitate noapte", "Night brightness"), null, SliderWithValue(night, Percent))]));
        effectDetails = new StackPanel { Spacing = 4 }; Add(effectDetails); RenderEffectDetails();
        return () => { if (headerGrid is not null) { headerGrid.Children.Remove(actions); headerGrid.ColumnDefinitions.RemoveAt(column); foreach (var child in headerGrid.Children.OfType<FrameworkElement>()) if (Grid.GetColumn(child) > column) Grid.SetColumn(child, Grid.GetColumn(child) - 1); } };
    }
    private void BuildDuoEffectDetails(DuoStrip strip,int index)
    {
        if (strip.Effect != "rainbow")
        {
            AddSection(L("Culori", "Colors"));
            if (strip.Effect == "solid") Add(SettingsCard("\uE790", L("Culoare", "Color"), null, DuoColorButton(strip.SolidColor, c => { strip.SolidColor = c; SaveDuoStrip(index, s => s.SolidColor = c, "solid",live:true); })));
            else Add(NavCard("\uE790", L("Manager de culori", "Color Manager"), L("Până la 10 culori, în ordinea aleasă", "Up to 10 colors, in your chosen order"), () =>
                OpenSubPage(L("Culori ", "Colors · ") + DuoEffectName(strip.Effect), L("Trage culorile pentru a le reordona", "Drag colors to reorder them"), state => BuildDuoColorList(DuoLeds.Read(state.Object("led").Raw), index, strip.Effect), "\uE790")));
        }
        if (strip.Effect != "solid")
        {
            AddSection(L("Mișcare", "Motion"));
            var speed = NewSlider(1, 100, strip.Speed, 220);
            speed.ValueChanged += (_, _) => { int v = (int)speed.Value; strip.Speed = v; SaveDuoStrip(index, s => s.Speed = v, "speed", 180); };
            Add(SettingsCard("\uE9D9", strip.Effect == "flash" ? L("Rată clipire", "Flash rate") : L("Viteză", "Speed"), null, SliderWithValue(speed, Percent)));
            if (strip.Effect == "fade")
            {
                var off = Toggle(strip.FadeOff); off.Toggled += (_, _) => SaveDuoStrip(index, s => s.FadeOff = off.IsOn, "fadeOff");
                Add(SettingsCard("\uE708", L("Fade până la stingere", "Fade until LEDs are off"), null, off));
            }
        }
    }
    private async Task SyncDuoTime()
    {
        try { await LightDuoDeviceApi.PostAsync(DuoDevice, "/led/time", LightDuoTime.Form()); }
        catch (Exception error) { ShowError(FriendlyError(error)); }
    }
    private Action? BuildDuoColorList(DuoLeds leds,int index,string effect)
    {
        var band=leds.Strips[leds.Sync?0:index];var values=effect=="flash"?band.FlashColors:band.FadeColors;
        var list=new DuoManagerList();var colors=new Dictionary<string,string>();var labels=new Dictionary<string,TextBlock>();
        var add=ManagerAddButton(L("Adaugă o culoare","Add a Color"));
        void Save(){var ordered=list.Order.Select(k=>colors[k]).ToList();SaveDuoStrip(index,s=>{if(effect=="flash")s.FlashColors=ordered;else s.FadeColors=ordered;},"colors:"+effect,80,live:true);Refresh();}
        void Refresh(){for(int i=0;i<list.Order.Count;i++)labels[list.Order[i]].Text=L("Culoarea ","Color ")+(i+1);add.IsEnabled=list.Order.Count<10;}
        void Append(string color)
        {
            var key=Guid.NewGuid().ToString("N");colors[key]=color;var grid=ManagerGrid();
            var swatch=new Border{Width=24,Height=24,CornerRadius=new CornerRadius(4),Background=new SolidColorBrush(ParseDuoColor(color)),VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(swatch,1);grid.Children.Add(swatch);
            var title=new TextBlock{Text=L("Culoarea ","Color ")+(list.Order.Count+1),TextWrapping=TextWrapping.Wrap};labels[key]=title;
            var hex=Secondary(color.ToUpperInvariant());var text=new StackPanel{Spacing=1,VerticalAlignment=VerticalAlignment.Center,Children={title,hex}};Grid.SetColumn(text,2);grid.Children.Add(text);
            var settings=TransparentIconButton("\uE713",16);AutomationProperties.SetName(settings,L("Setările culorii","Color settings"));ToolTipService.SetToolTip(settings,L("Setările culorii","Color settings"));
            settings.Click+=async(_,_)=>{var selected=await PickDuoColor(colors[key],value=>{colors[key]=value;hex.Text=value;swatch.Background=new SolidColorBrush(ParseDuoColor(value));Save();});if(selected is null)return;colors[key]=selected;hex.Text=selected;swatch.Background=new SolidColorBrush(ParseDuoColor(selected));Save();};
            var remove=TransparentIconButton("\uE74D",16);AutomationProperties.SetName(remove,L("Șterge culoarea","Delete color"));ToolTipService.SetToolTip(remove,L("Șterge culoarea","Delete color"));
            remove.Click+=async(_,_)=>{if(list.Order.Count<=1){ShowError(L("Păstrează cel puțin o culoare.","Keep at least one color."));return;}if(await ConfirmAsync(L("Ștergi această culoare?","Delete this color?"),colors[key],L("Șterge","Delete")))list.Remove(key);};
            var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=4,VerticalAlignment=VerticalAlignment.Center,Children={settings,remove}};Grid.SetColumn(actions,3);grid.Children.Add(actions);
            var row=ManagerBorder(grid);AutomationProperties.SetName(row,title.Text);list.Add(key,row,grid);
        }
        foreach(var color in values)Append(color);list.Changed=Save;Add(list.Host);Add(add);Refresh();
        add.Click+=async(_,_)=>{if(list.Order.Count>=10)return;var color=await PickDuoColor("#FF0000");if(color is null)return;Append(color);Save();};return null;
    }
    private Button DuoColorButton(string hex, Action<string> changed)
    {
        var swatch = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(ParseDuoColor(hex)) };
        var text = new TextBlock { Text = hex.ToUpperInvariant(), VerticalAlignment = VerticalAlignment.Center };
        var button = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { swatch, text } } };
        AutomationProperties.SetName(button, L("Alege o culoare: ", "Pick a color: ") + hex);
        button.Click += async (_, _) =>
        {
            void Live(string value){swatch.Background=new SolidColorBrush(ParseDuoColor(value));text.Text=value;changed(value);}
            var selected = await PickDuoColor(text.Text,Live); if (selected is null) return;
            swatch.Background = new SolidColorBrush(ParseDuoColor(selected)); text.Text = selected; changed(selected);
        };
        return button;
    }
    private static Color ParseDuoColor(string hex)
    {
        if (hex.Length == 7 && uint.TryParse(hex.AsSpan(1), System.Globalization.NumberStyles.HexNumber, Inv, out var value)) return Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return Colors.White;
    }
    private async Task<string?> PickDuoColor(string hex,Action<string>? live=null)
    {
        var picker=new DuoColorWheel(ParseDuoColor(hex));AutomationProperties.SetName(picker,L("Alege o culoare","Pick a color"));
        var selectedHex=new TextBox{Text=hex.ToUpperInvariant(),MaxLength=7,MinWidth=120,HorizontalAlignment=HorizontalAlignment.Stretch};
        var swatchBrush=new SolidColorBrush(picker.Color);
        var selectedSwatch=new Border{Width=48,Height=48,CornerRadius=new CornerRadius(8),Background=swatchBrush,VerticalAlignment=VerticalAlignment.Center};
        var label=new StackPanel{Spacing=5,Children={Secondary(L("Culoare selectată","Selected color")),selectedHex}};
        var selectedRow=new Grid{ColumnSpacing=16};selectedRow.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});selectedRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});selectedRow.Children.Add(label);Grid.SetColumn(selectedSwatch,1);selectedRow.Children.Add(selectedSwatch);
        var selectedCard=CardBorder();selectedCard.Padding=new Thickness(16,12,16,12);selectedCard.Child=selectedRow;
        var invalidHex=Secondary(L("Introdu un cod #RRGGBB valid.","Enter a valid #RRGGBB code."));invalidHex.Visibility=Visibility.Collapsed;
        var presets=new Grid{ColumnSpacing=6,RowSpacing=8};
        var pure=new[]{"#FF0000","#FF8000","#FFFF00","#00FF00","#008080","#0000FF","#00FFFF","#FF00FF","#FF0080","#FFFFFF"};
        var checks=new List<(string Hex,FontIcon Check)>();bool updating=false,dirty=false;
        void Preview()
        {
            dirty=false;var c=picker.Color;var value=$"#{c.R:X2}{c.G:X2}{c.B:X2}";
            updating=true;if(selectedHex.Text!=value)selectedHex.Text=value;updating=false;swatchBrush.Color=c;invalidHex.Visibility=Visibility.Collapsed;
            foreach(var item in checks)item.Check.Opacity=item.Hex==value?1:0;live?.Invoke(value);
        }
        selectedHex.TextChanged+=(_,_)=>
        {
            if(updating)return;var value=selectedHex.Text.Trim();bool valid=value.Length==7&&value[0]=='#'&&uint.TryParse(value.AsSpan(1),System.Globalization.NumberStyles.HexNumber,Inv,out _);
            invalidHex.Visibility=valid?Visibility.Collapsed:Visibility.Visible;if(!valid)return;picker.SetColor(ParseDuoColor(value));swatchBrush.Color=picker.Color;live?.Invoke(value.ToUpperInvariant());foreach(var item in checks)item.Check.Opacity=string.Equals(item.Hex,value,StringComparison.OrdinalIgnoreCase)?1:0;
        };
        for(int i=0;i<5;i++)presets.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});presets.RowDefinitions.Add(new());presets.RowDefinitions.Add(new());
        foreach(var item in pure.Select((value,i)=>(value,i)))
        {
            var check=new FontIcon{Glyph="\uE73E",FontSize=18,Opacity=0,Foreground=new SolidColorBrush(item.value is "#FFFF00" or "#00FF00" or "#00FFFF" or "#FFFFFF"?Colors.Black:Colors.White)};checks.Add((item.value,check));
            var b=new Button{Width=44,Height=44,CornerRadius=new CornerRadius(22),Background=new SolidColorBrush(ParseDuoColor(item.value)),Padding=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Center,Content=check};
            b.Resources["ButtonBackgroundPointerOver"]=b.Background;b.Resources["ButtonBackgroundPressed"]=b.Background;
            b.Click+=(_,_)=>{picker.SetColor(ParseDuoColor(item.value));Preview();};AutomationProperties.SetName(b,item.value);Grid.SetColumn(b,item.i%5);Grid.SetRow(b,item.i/5);presets.Children.Add(b);
        }
        // Coalesce preview text updates; pointer tracking itself is immediate.
        picker.Changed+=_=>dirty=true;var timer=DispatcherQueue.CreateTimer();timer.Interval=TimeSpan.FromMilliseconds(33);timer.Tick+=(_,_)=>{if(dirty)Preview();};Preview();timer.Start();
        var body=new StackPanel{Spacing=16,Width=304,HorizontalAlignment=HorizontalAlignment.Center,Children={picker,selectedCard,invalidHex,presets}};
        try
        {
            if(await ShowDuoDialog("\uE790",L("Alege o culoare","Pick a color"),body,L("Gata","Done"),canAccept:()=>invalidHex.Visibility!=Visibility.Visible)!=ContentDialogResult.Primary)return null;
            if(invalidHex.Visibility==Visibility.Visible)return null;var c=picker.Color;return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        }
        finally{timer.Stop();}
    }
    private async Task CustomizeDuoStrip(DuoLeds leds, int index)
    {
        var name = new TextBox { Header = L("Nume", "Name"), PlaceholderText = StripName(leds, index), Text = leds.Names[index], MaxLength = 32 };
        int selected = leds.Icons[index]; var body = new StackPanel { Spacing = 16, Children = { name } };
        var grid = new Grid { ColumnSpacing = 4, RowSpacing = 4, HorizontalAlignment = HorizontalAlignment.Center }; var buttons = new List<ToggleButton>();
        int columns=(XamlRoot ?? _panelOwner?.XamlRoot)?.Size.Width < 480 ? 3 : 4;
        for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        var icons = DuoIcons;
        for (int i = 0; i < icons.Length; i++)
        {
            int id = i; if (i % columns == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var icon = icons[i]; var contents = new StackPanel { Spacing = 6, Width = 76, HorizontalAlignment = HorizontalAlignment.Center };
            if (i == 0) contents.Children.Add(new TextBlock { Text = Initials(StripName(leds, index)), FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center }); else contents.Children.Add(GlyphIcon(icon.Glyph,22));
            contents.Children.Add(new TextBlock { Text = L(icon.Ro, icon.En), FontSize = 11, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch, TextTrimming = TextTrimming.CharacterEllipsis });
            var button = new ToggleButton { Content = contents, Padding = new Thickness(4), Width = 88, Height = 88, MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Center, IsChecked = selected == i };
            button.Click += (_, _) => { selected = id; for (int k = 0; k < buttons.Count; k++) buttons[k].IsChecked = k == id; };
            buttons.Add(button); Grid.SetColumn(button, i % columns); Grid.SetRow(button, i / columns); grid.Children.Add(button);
        }
        name.TextChanged += (_, _) => ((TextBlock)((StackPanel)buttons[0].Content).Children[0]).Text = Initials(string.IsNullOrWhiteSpace(name.Text) ? StripName(leds, index) : name.Text);
        body.Children.Add(grid);
        if (await ShowDuoDialog("\uE70F", L("Personalizează banda", "Customize strip"), body, L("Salvează", "Save"), L("Anulează", "Cancel")) != ContentDialogResult.Primary) return;
        try { await Post(CancellationToken.None, "/led/identity", ("strip", Str(index)), ("name", name.Text.Trim()), ("icon", Str(selected))); }
        catch (Exception error) { ShowError(FriendlyError(error)); }
    }
    private static string Initials(string name)
    {
        var words = System.Text.RegularExpressions.Regex.Matches(name, @"[\p{L}\p{N}]+").Select(x => x.Value).ToArray();
        return words.Length == 0 ? "•" : (words[0][..1] + (words.Length > 1 ? words[^1][..1] : "")).ToUpperInvariant();
    }
    private async Task<ContentDialogResult> ShowDuoDialog(string glyph, string title, UIElement content, string primary, string? close = null,Func<bool>? canAccept=null)
    {
        var root = XamlRoot ?? _panelOwner?.XamlRoot; if (root is null || _tileDialog is not null) return ContentDialogResult.None;
        var scroller = new ScrollViewer { MaxHeight = Math.Max(160, root.Size.Height - 240), Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var dialog = new ContentDialog { XamlRoot = root, Title = DialogHeading.Create(glyph, title), Content = scroller, PrimaryButtonText = primary, CloseButtonText = close ?? "", DefaultButton = ContentDialogButton.Primary, RequestedTheme = ThemeSource.ActualTheme };
        dialog.Resources["ContentDialogMaxWidth"] = Math.Min(540, Math.Max(300, root.Size.Width - 48));
        dialog.PrimaryButtonClick+=(_,args)=>{if(canAccept?.Invoke()==false)args.Cancel=true;};
        _tileDialog = dialog;
        try { return await dialog.ShowAsync(); } catch (System.Runtime.InteropServices.COMException) { return ContentDialogResult.None; }
        finally { if (_tileDialog == dialog) _tileDialog = null; }
    }
}
