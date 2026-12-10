using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace OctoglowSender;

public sealed partial class ClockNativeSettingsPage
{
    // Shared by Clock's actual Tile Manager, Duo colors and Telemetry Manager.
    private static Grid ManagerGrid()
    {
        var grid=new Grid { ColumnSpacing=12, MinHeight=40 };
        foreach(var width in new[]{GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})grid.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
        var grip=GlyphIcon("\uE76F",14);grip.Opacity=.5;ToolTipService.SetToolTip(grip,L("Trage ca să muți","Drag to move"));grid.Children.Add(grip);return grid;
    }
    private static Border ManagerBorder(Grid grid)
    {
        var row=CardBorder();row.Padding=new Thickness(10,8,16,8);row.Child=grid;row.CanDrag=true;row.AllowDrop=true;return row;
    }
    private static Button ManagerAddButton(string title)
    {
        var button=new Button{HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Center,Padding=new Thickness(12,9,12,9)};
        SetActionButton(button,title,"\uE710");return button;
    }
    private static Button ManagerPickerCard(string glyph,string name,string description,Action add)
    {
        var card=NavCard(glyph,name,description,add);
        card.Content=HeaderGrid(glyph,name,description,GlyphIcon("\uE710",14));return card;
    }
    // Clock and Light Duo deliberately use the same warning shape and error caption.
    private static Border ManagerWarningBadge()
    {
        var mark=Themed<Border>($"<Border {XamlNs} Background='{{ThemeResource SystemFillColorCriticalBrush}}' Width='14' Height='14' CornerRadius='7' HorizontalAlignment='Right' VerticalAlignment='Bottom' Margin='0,0,-6,-5' Visibility='Collapsed'/>");
        mark.Child=new TextBlock{Text="!",FontSize=10,FontWeight=Microsoft.UI.Text.FontWeights.Bold,Foreground=new SolidColorBrush(Microsoft.UI.Colors.White),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,-1,0,0)};return mark;
    }
    private static TextBlock ManagerErrorLine()
    {
        var error=Themed<TextBlock>($"<TextBlock {XamlNs} Foreground='{{ThemeResource SystemFillColorCriticalBrush}}' TextTrimming='CharacterEllipsis' Visibility='Collapsed'/>");
        error.Style=Resource<Style>("CaptionTextBlockStyle");return error;
    }
    private sealed class DuoManagerList
    {
        internal StackPanel Host {get;}=new(){Spacing=4,AllowDrop=true};
        internal List<string> Order {get;}=[];
        internal Dictionary<string,Border> Rows {get;}=[];
        internal Action? Changed;
        private string? _dragged;
        private readonly Dictionary<string,(FrameworkElement Before,FrameworkElement After)> _markers=[];
        internal void Add(string key,Border row,Grid grid)
        {
            Order.Add(key);Rows[key]=row;Host.Children.Add(row);
            var before=DropMarker(VerticalAlignment.Top);var after=DropMarker(VerticalAlignment.Bottom);grid.Children.Add(before);grid.Children.Add(after);_markers[key]=(before,after);
            void Clear(){foreach(var marker in _markers.Values){marker.Before.Visibility=Visibility.Collapsed;marker.After.Visibility=Visibility.Collapsed;}}
            row.DragStarting+=(_,args)=>{_dragged=key;args.AllowedOperations=DataPackageOperation.Move;args.Data.RequestedOperation=DataPackageOperation.Move;args.Data.SetData("OctoglowDuoManager",key);row.Opacity=.5;};
            row.DropCompleted+=(_,_)=>{_dragged=null;row.Opacity=1;Clear();};
            row.DragOver+=(_,args)=>{args.Handled=true;Clear();if(_dragged is null||_dragged==key){args.AcceptedOperation=DataPackageOperation.None;return;}args.AcceptedOperation=DataPackageOperation.Move;SetDragCaption(args);(args.GetPosition(row).Y>row.ActualHeight/2?after:before).Visibility=Visibility.Visible;};
            row.DragLeave+=(_,_)=>Clear();
            row.Drop+=(_,args)=>{args.Handled=true;Clear();if(_dragged is not{} from||from==key)return;bool below=args.GetPosition(row).Y>row.ActualHeight/2;Order.Remove(from);Order.Insert(Order.IndexOf(key)+(below?1:0),from);_dragged=null;Sync();Changed?.Invoke();};
        }
        internal void Remove(string key){Order.Remove(key);Host.Children.Remove(Rows[key]);Rows.Remove(key);_markers.Remove(key);Changed?.Invoke();}
        private void Sync(){Host.Children.Clear();foreach(var key in Order)Host.Children.Add(Rows[key]);}
    }
}
