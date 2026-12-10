using System.Collections.Specialized;
using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender;
public sealed partial class LogsPage : Page
{
    private bool _subscribed;
    private System.Collections.ObjectModel.ObservableCollection<ActivityLogEntry> _entries = AppLog.DeskClockEntries;
    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is DeviceDescriptor { Kind: DeviceKind.LightDuo } d) _entries = AppLog.ForLightDuo(d.Id);
        LogsList.ItemsSource = _entries;
        RefreshDateHeaders();
    }

    public LogsPage()
    {
        InitializeComponent();
        CenteredColumn.Attach(LogsScroller, LogsColumn, maxWidth: 976, gutter: 32);
        RefreshDateHeaders();
        LogsList.ItemsSource = _entries;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        RefreshDateHeaders();
        ShowNewest();
        if (_subscribed) return;
        _subscribed = true;
        _entries.CollectionChanged += Entries_CollectionChanged;
        AppStrings.LanguageChanged += LanguageChanged;
    }

    private void OnUnloaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (!_subscribed) return;
        _subscribed = false;
        _entries.CollectionChanged -= Entries_CollectionChanged;
        AppStrings.LanguageChanged -= LanguageChanged;
    }

    private void Entries_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshDateHeaders();
        ShowNewest();
    }

    private void RefreshDateHeaders()
    {
        DateTime? previous = null;
        foreach (var entry in _entries)
        {
            var date = entry.Timestamp.Date;
            entry.StartsDay = date != previous;
            previous = date;
        }
    }

    // The newest entry is the one worth seeing, as it was with the list's own scroller.
    private void ShowNewest() => DispatcherQueue.TryEnqueue(() =>
    {
        LogsScroller.UpdateLayout();
        LogsScroller.ChangeView(null, LogsScroller.ScrollableHeight, null, true);
    });

    private void LanguageChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        LogsList.ItemsSource = null;
        LogsList.ItemsSource = _entries;
        ShowNewest();
    });
}
