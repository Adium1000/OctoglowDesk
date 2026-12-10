using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OctoglowSender.Devices.Macro;

public sealed partial class MacroDevicePage
{
    private sealed record CloudAppearanceTile(int Theme, string Name, string Glyph, bool Priority);

    // Presence, not incoming integration activity, determines whether a tile can be configured.
    private List<CloudAppearanceTile> CloudAppearanceTiles()
    {
        var config = _configuration!;
        var result = new List<CloudAppearanceTile>();
        foreach (var theme in new[] { config.OledTheme }.Concat(config.TabOledThemes.Take(config.TabCount)).Where(t => t is >= 0 and <= 20).Distinct())
            result.Add(CloudAppearanceSpec(theme, false));
        foreach (var bit in config.Studio.TileOrder)
        {
            var theme = bit == 1 ? 18 : bit == 2 ? 19 : 20;
            if ((config.Studio.TilePresence & bit) != 0 && result.All(t => t.Theme != theme))
                result.Add(CloudAppearanceSpec(theme, true));
        }
        return result;
    }

    private static CloudAppearanceTile CloudAppearanceSpec(int theme, bool priority) => theme switch
    {
        9 => new(theme, M("Oră", "Clock"), "\uE917", priority),
        18 => new(theme, DeviceSettingsLabels.NowPlaying, "\uE8D6", priority),
        19 => new(theme, M("Notificări", "Notifications"), "\uE7F4", priority),
        20 => new(theme, "Voicemeeter", "\uE767", priority),
        _ => new(theme, CloudThemeTitle(theme), "\uECA5", priority),
    };

    private static string CloudThemeTitle(int theme) => theme switch
    {
        0 => M("Clasic", "Classic"), 1 => "Bongo Cat", 2 => M("Taburi", "Tabs"),
        3 => M("Minge săltăreață", "Bouncing Ball"), 4 => M("Ploaie Matrix", "Matrix Rain"),
        5 => M("Câmp de stele", "Starfield"), 6 => M("Valuri", "Wave Pattern"), 8 => M("Plasmă", "Plasma"),
        9 => M("Oră", "Clock"),
        18 => DeviceSettingsLabels.NowPlaying, 19 => M("Notificări", "Notifications"), 20 => "Voicemeeter",
        10 => M("Topografie", "Topography"), 11 => M("Licurici", "Fireflies"), 12 => M("Ninsoare", "Snow"),
        13 => M("Orbite", "Orbit"), 14 => "Radar", 15 => M("Unde concentrice", "Ripples"),
        16 => M("Desen", "Canvas"), 17 => M("Animație proprie", "Custom animation"),
        _ => M("Tile principal", "Main tile"),
    };

    private static (string, int)[] CloudFontChoices() => [("Pixel", 0), ("Sans 12", 1), ("Mono 12", 2), ("Sans 9", 3)];
    private static (string, int)[] CloudScrollChoices() => [(M("Dus-întors", "Bounce"), 0), (M("Continuu", "Wrap"), 1), (M("Dus-întors cu iconiță", "Bounce + Icon"), 2), (M("Continuu cu iconiță", "Wrap + Icon"), 3)];
    private static (string, int)[] CloudTransitionChoices() =>
        [(M("Fără", "None"), 0), (M("Derulare stânga", "Slide Left"), 1), (M("Derulare dreapta", "Slide Right"), 2),
         (M("Derulare sus", "Slide Up"), 3), (M("Derulare jos", "Slide Down"), 4), (M("Transformare", "Morph"), 5),
         (M("Apariție și dispariție", "Fade In and Out"), 6), (M("Extindere stânga", "Expand from Left"), 7),
         (M("Extindere dreapta", "Expand from Right"), 8), (M("Extindere din centru", "Expand from Center"), 9)];

    private ComboBox CloudAppearanceChoice(int theme, int field, (string, int)[] choices, IEnumerable<int>? targets = null)
    {
        var box = Choices(choices, _configuration!.Studio.Appearance[theme][field]);
        box.MinWidth = 200; box.Width = double.NaN;
        var themes = (targets ?? new[] { theme }).ToArray();
        box.SelectionChanged += async (_, _) => await CloudUiSave(() => SaveCloudAppearanceForAll(field, Selected(box), themes));
        return box;
    }

    private void CloudAppearanceRows(Func<CloudAppearanceTile, bool> include, Func<CloudAppearanceTile, FrameworkElement> control,
        Func<CloudAppearanceTile, string?>? disabled = null)
    {
        var rows = CloudAppearanceTiles().Where(include).ToList();
        foreach (var group in rows.GroupBy(t => t.Priority))
        {
            IntegrationContent.Children.Add(Heading(group.Key ? M("Tile-uri prioritare", "Priority Tiles") : M("Tile principal", "Main Tile")));
            foreach (var tile in group)
            {
                var reason = disabled?.Invoke(tile);
                var card = ClockNativeSettingsPage.SettingsCard(tile.Glyph, tile.Name, reason, control(tile));
                if (reason is not null) { card.IsHitTestVisible = false; card.Opacity = .45; }
                IntegrationContent.Children.Add(card);
            }
        }
        if (rows.Count == 0) IntegrationContent.Children.Add(Explanation(M("Adaugă un tile compatibil în Manager de tile-uri.", "Add a compatible tile in Tile Manager.")));
    }

    private FrameworkElement CloudAppearanceSpeed(int theme, int field, IEnumerable<int>? targets = null)
    {
        var slider = new Slider { Minimum = 10, Maximum = 100, StepFrequency = 1, Width = 200,
            Value = _configuration!.Studio.Appearance[theme][field] };
        var value = new TextBlock { MinWidth = 64, TextAlignment = TextAlignment.Right, Opacity = .8, VerticalAlignment = VerticalAlignment.Center };
        string Format(int v) => field == 3 ? $"{v} px/s" : $"{600d / (1100 - v * 10):0.##}×";
        value.Text = Format((int)slider.Value);
        var themes = (targets ?? new[] { theme }).ToArray();
        BindLiveSlider(slider, value, v => SaveCloudAppearanceForAll(field, v, themes), v => value.Text = Format(v));
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { slider, value } };
    }

    private void RenderCloudAppearancePage(string page)
    {
        var st = _configuration!.Studio;
        if (!st.AppearanceSupported) return;
        switch (page)
        {
            case "hide":
                CloudAppearanceRows(t => t.Theme is 18 or 19, tile =>
                {
                    var toggle = ClockNativeSettingsPage.Toggle(st.Appearance[tile.Theme][1] != 0);
                    toggle.Toggled += async (_, _) => await CloudUiSave(() => SaveCloudAppearanceAsync(tile.Theme, 1, toggle.IsOn ? 1 : 0));
                    return toggle;
                });
                break;
            case "icons": RenderCloudIconEntries(); break;
            case "media-icons":
                IntegrationContent.Children.Add(ClockNativeSettingsPage.SettingsCard("\uE8D6", M("Iconiță pentru muzică", "Music icon"), null, CloudIconChoice(0)));
                IntegrationContent.Children.Add(ClockNativeSettingsPage.SettingsCard("\uE714", M("Iconiță pentru video", "Video icon"), null, CloudIconChoice(1)));
                break;
            case "font-size": RenderCloudFontSizes(); break;
            case "font":
                CloudAppearanceRows(t => t.Theme is 9 or 18 or 19, t => CloudFontPicker(CloudAppearanceChoice(t.Theme, 0, CloudFontChoices())));
                break;
            case "scroll":
                IntegrationContent.Children.Add(Heading(M("Viteză scroll", "Scroll Speed")));
                IntegrationContent.Children.Add(ClockNativeSettingsPage.NavCard("\uEC49", M("Viteză scroll", "Scroll Speed"),
                    M("Cât de repede se derulează textul pe OLED.", "How fast the text scrolls on the OLED."), CloudAppearanceSpeed(18, 3, [18, 19]),
                    () => OpenCloudManagerPage("scroll-speed", M("Viteză scroll", "Scroll Speed"), "\uEC49",
                        M("Cât de repede se derulează textul fiecărui tile.", "How fast each tile's text scrolls."))));
                CloudAppearanceRows(t => t.Theme is 18 or 19, t => CloudScrollPicker(CloudAppearanceChoice(t.Theme, 2, CloudScrollChoices()), t.Theme));
                break;
            case "scroll-speed":
                CloudAppearanceRows(t => t.Theme is 18 or 19, t => CloudAppearanceSpeed(t.Theme, 3));
                break;
            case "transition":
                IntegrationContent.Children.Add(Heading(M("Viteză tranziție", "Transition Speed")));
                IntegrationContent.Children.Add(ClockNativeSettingsPage.NavCard("\uE945", M("Viteză tranziție tile", "Tile Transition Speed"),
                    M("Cât de repede trece un tile în altul.", "How quickly one tile gives way to the next."),
                    CloudAppearanceSpeed(_configuration.OledTheme, 5, Enumerable.Range(0, 21)),
                    () => OpenCloudManagerPage("transition-speed", M("Viteză tranziție tile", "Tile Transition Speed"), "\uE945",
                        M("Cât de repede trece fiecare tile în altul.", "How quickly each tile turns into the next."))));
                CloudAppearanceRows(_ => true, t => CloudAppearanceChoice(t.Theme, 4, CloudTransitionChoices()));
                break;
            case "transition-speed":
                CloudAppearanceRows(_ => true, t => CloudAppearanceSpeed(t.Theme, 5),
                    t => st.Appearance[t.Theme][4] == 0 ? M("Alege o tranziție în Tranziție tile.", "Choose an effect in Tile Transition first.") : null);
                break;
        }
    }

    private void RenderCloudFontSizes()
    {
        var st=_configuration!.Studio;
        if(!st.FontSizesSupported){IntegrationContent.Children.Add(Explanation(M("Încarcă noul firmware Cloud pentru dimensiuni de font independente.","Upload the new Cloud firmware for independent font sizes.")));return;}
        foreach(var tile in CloudAppearanceTiles().Where(t=>t.Theme is 9 or 18 or 19)) {
            int slot=tile.Theme==9?0:tile.Theme==18?1:2;
            IntegrationContent.Children.Add(Heading(tile.Name));
            for(int line=0;line<2;line++) {
                if(tile.Theme==9&&line==1&&st.Options[9][3]!=2)continue;
                int field=line;
                var title=line==0?(tile.Theme==9?M("Oră","Time"):M("Titlu","Title")):
                    tile.Theme==9?M("Dată","Date"):tile.Theme==18?M("Autor","Artist"):M("Aplicație","Application");
                IntegrationContent.Children.Add(StudioSlider(title,
                    M("Înălțime în pixeli. Dimensiunea este limitată automat ca rândurile să încapă pe afișaj.","Height in pixels. Size is limited automatically so both lines fit the display."),
                    st.FontSizes[slot][field],5,field==0?28:14,1,async value=>{
                        await _cloudAppearanceSaveGate.WaitAsync();
                        try {
                            var sizes=st.FontSizes.Select(a=>(int[])a.Clone()).ToArray();sizes[slot][field]=value;
                            await StudioSave("OFONTS "+string.Join(' ',sizes.SelectMany(a=>a)));st.FontSizes=sizes;
                        } finally {_cloudAppearanceSaveGate.Release();}
                    },"\uE8D2"));
            }
        }
    }

    private void RenderCloudIconEntries()
    {
        foreach (var tile in CloudAppearanceTiles().Where(t => t.Theme is 18 or 19))
        {
            if (tile.Theme == 18)
                IntegrationContent.Children.Add(ClockNativeSettingsPage.NavCard(tile.Glyph, tile.Name,
                    M("Iconițe separate pentru muzică și video.", "Separate icons for music and video."),
                    () => OpenCloudManagerPage("media-icons", tile.Name, tile.Glyph,
                        M("Alege iconița pentru fiecare tip de redare.", "Choose the icon for each playback type."))));
            else IntegrationContent.Children.Add(ClockNativeSettingsPage.SettingsCard(tile.Glyph, tile.Name, null, CloudIconChoice(2)));
        }
    }

    private static string[] CloudIconNames() => [ M("Automat", "Automatic"), M("Inimă", "Heart"), M("Stea", "Star"), M("Lună", "Moon"), M("Soare", "Sun"),
            M("Nor", "Cloud"), M("Fulger", "Lightning"), M("Casă", "Home"), M("Frunză", "Leaf"), M("Cafea", "Coffee"), M("Cadou", "Gift"),
            M("Controler", "Controller"), M("Rachetă", "Rocket"), M("Diamant", "Diamond"), M("Floare", "Flower"), M("Pisică", "Cat"),
            M("Căști", "Headphones"), M("Boxă", "Speaker"), M("Muzică", "Music"), M("Film", "Film"), M("Clopoțel", "Bell") ];

    private static FrameworkElement CloudIconImage(int id, double width=24, double height=32)
    {
        var bits=CloudIconCatalog.Get(id);
        var geometry=new Microsoft.UI.Xaml.Media.GeometryGroup();
        for(int y=0;y<32;y++)for(int x=0;x<24;x++)
            if((bits[y*3+x/8]&(128>>(x%8)))!=0)
                geometry.Children.Add(new Microsoft.UI.Xaml.Media.RectangleGeometry{Rect=new Windows.Foundation.Rect(x,y,1,1)});
        return new Microsoft.UI.Xaml.Shapes.Path{Data=geometry,Fill=(Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorPrimaryBrush"],Width=width,Height=height,Stretch=Microsoft.UI.Xaml.Media.Stretch.Fill};
    }

    private ComboBox CloudIconChoice(int slot)
    {
        var names = CloudIconNames();
        var box = Choices(names.Select((name, i) => (name, i)).ToArray(), _configuration!.Studio.Icons[slot]);
        box.MinWidth = 220; box.Width = double.NaN;
        foreach(var item in box.Items.OfType<ComboBoxItem>()) {
            int id=(int)item.Tag;
            var icon=CloudIconImage(id==0?(slot==0?18:slot==1?19:20):id,18,24);
            item.Content=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,Children={icon,new TextBlock{Text=names[id],VerticalAlignment=VerticalAlignment.Center}}};
        }
        box.SelectionChanged += async (_, _) => await CloudUiSave(async () =>
        {
            var selected = Selected(box);
            await _cloudAppearanceSaveGate.WaitAsync();
            try
            {
                var icons = (int[])_configuration!.Studio.Icons.Clone(); icons[slot] = selected;
                await StudioSave($"OICONS {string.Join(' ', icons)}"); icons.CopyTo(_configuration.Studio.Icons, 0);
            }
            finally { _cloudAppearanceSaveGate.Release(); }
        });
        return box;
    }
}
