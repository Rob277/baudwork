using System.ComponentModel;
using Avalonia.Controls;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public abstract class PageBase : UserControl
{
    private readonly Dictionary<string, Control> _anchors = new(StringComparer.OrdinalIgnoreCase);
    private bool _live;
    private bool _queued;
    private string? _pendingProperty;
    private bool _hasPendingProperty;

    protected PageBase(WorkbenchViewModel vm)
    {
        Vm = vm;
        Vm.Changed += VmChanged;
        Vm.PropertyChanged += VmPropertyChanged;
        // Only the page on screen reacts to the view model. Every page is built
        // once at startup, so without this guard a single edit made all nine
        // pages rebuild their contents and stalled the UI thread.
        AttachedToVisualTree += (_, _) =>
        {
            var wasLive = _live;
            _live = true;
            if (!wasLive) Queue(null);
        };
        DetachedFromVisualTree += (_, _) => _live = false;
    }

    protected WorkbenchViewModel Vm { get; }

    protected abstract void Build();

    protected void Rebuild()
    {
        _anchors.Clear();
        Content = BuildScroll();
        Build();
    }

    private Control BuildScroll()
    {
        var panel = new StackPanel
        {
            Spacing = 15,
            MaxWidth = 1240,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Margin = new Avalonia.Thickness(24, 22, 24, 60),
        };
        var host = new Grid { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        host.Children.Add(panel);
        host.SizeChanged += (_, e) =>
            panel.Width = Math.Min(1240, Math.Max(0, e.NewSize.Width - 48));
        var scroll = new ScrollViewer
        {
            Content = host,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        PageStack = panel;
        return scroll;
    }

    protected StackPanel PageStack { get; private set; } = new();

    protected void RegisterAnchor(string name, Control control)
        => _anchors[name] = control;

    public void ScrollTo(string? anchor)
    {
        if (string.IsNullOrWhiteSpace(anchor)) return;
        if (_anchors.TryGetValue(anchor, out var control))
            control.BringIntoView();
    }

    protected virtual void OnVmChanged()
    {
    }

    protected virtual void OnVmPropertyChanged(string? propertyName)
    {
    }

    private void VmChanged() => Queue(null);

    private void VmPropertyChanged(object? sender, PropertyChangedEventArgs e) => Queue(e.PropertyName);

    /// <summary>
    /// Coalesce every change raised in one dispatcher turn into a single
    /// refresh, so a slider drag costs one pass instead of dozens.
    /// </summary>
    private void Queue(string? propertyName)
    {
        if (!_live) return;
        if (propertyName is not null)
        {
            _pendingProperty = propertyName;
            _hasPendingProperty = true;
        }
        if (_queued) return;
        _queued = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _queued = false;
            if (!_live) return;
            var property = _hasPendingProperty ? _pendingProperty : null;
            _hasPendingProperty = false;
            _pendingProperty = null;
            OnVmChanged();
            if (property is not null) OnVmPropertyChanged(property);
        });
    }
}
