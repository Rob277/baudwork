using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Baudwork.App.Views;

public static class Ui
{
    public static readonly IBrush Bg = Brush("#0A0D12");
    public static readonly IBrush PanelBg = Brush("#0F141B");
    public static readonly IBrush Panel2Bg = Brush("#0B1016");
    public static readonly IBrush LineBrush = Brush("#1C232D");
    public static readonly IBrush TextBrush = Brush("#E6EDF5");
    public static readonly IBrush MutedBrush = Brush("#8494A8");
    public static readonly IBrush AccentBrush = Brush("#5EEAD4");
    public static readonly IBrush WarmBrush = Brush("#F5B942");
    public static readonly IBrush GoodBrush = Brush("#7EE7A4");
    public static readonly IBrush DangerBrush = Brush("#FF7878");

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static TextBlock T(string text, string? classes = null, double size = 0)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        if (!string.IsNullOrEmpty(classes))
            foreach (var cls in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                block.Classes.Add(cls);
        if (size > 0) block.FontSize = size;
        return block;
    }

    public static TextBlock Mono(string text, double size = 12)
        => new()
        {
            Text = text,
            FontFamily = new FontFamily("Consolas, Cascadia Mono, monospace"),
            FontSize = size,
            TextWrapping = TextWrapping.NoWrap,
        };

    public static Button B(string text, Action? click = null, params string[] classes)
    {
        var button = new Button { Content = text };
        foreach (var cls in classes) button.Classes.Add(cls);
        if (click is not null) button.Click += (_, _) => click();
        return button;
    }

    public static StackPanel V(double spacing = 10, params Control[] children)
    {
        var panel = new StackPanel { Spacing = spacing };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public static StackPanel H(double spacing = 8, params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public static WrapPanel Wrap(double hSpacing = 6, double vSpacing = 6)
        => new() { Orientation = Orientation.Horizontal };

    public static Border Card(Control child, params string[] classes)
    {
        var border = new Border { Child = child };
        border.Classes.Add("card");
        foreach (var cls in classes) border.Classes.Add(cls);
        return border;
    }

    public static Border Panel(Control child, params string[] classes)
    {
        var border = new Border { Child = child };
        border.Classes.Add("panel");
        foreach (var cls in classes) border.Classes.Add(cls);
        return border;
    }

    public static Control Field(string label, Control control)
        => V(5, T(label.ToUpperInvariant(), "fieldLabel"), control);

    public static TextBox Input(string? text = null, string? placeholder = null, bool mono = false)
    {
        var box = new TextBox { Text = text ?? "", Watermark = placeholder };
        if (mono) box.FontFamily = new FontFamily("Consolas, Cascadia Mono, monospace");
        return box;
    }

    public static ComboBox Select(IReadOnlyList<string> items, int index, Action<int>? changed = null)
    {
        var combo = new ComboBox { ItemsSource = items, SelectedIndex = Math.Clamp(index, 0, Math.Max(0, items.Count - 1)) };
        if (changed is not null)
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedIndex >= 0) changed(combo.SelectedIndex);
            };
        return combo;
    }

    public static Slider Slider(double min, double max, double value, double step, Action<double> changed)
    {
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            SmallChange = step,
            LargeChange = step * 10,
            TickFrequency = step,
            IsSnapToTickEnabled = step > 0,
        };
        slider.ValueChanged += (_, e) => changed(e.NewValue);
        return slider;
    }

    public static Border Tag(string text, string variant = "")
    {
        var (border, background) = variant switch
        {
            "accent" => ("#2E7C70", "#132E2B"),
            "good" => ("#2E6B4A", "#10281D"),
            "warn" => ("#6B5220", "#241D0B"),
            "danger" => ("#6B2B2B", "#251010"),
            _ => ("#1C232D", "#0B1016"),
        };
        return new Border
        {
            BorderBrush = Brush(border),
            Background = Brush(background),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(8, 2),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10,
                Foreground = variant switch
                {
                    "accent" => AccentBrush,
                    "good" => GoodBrush,
                    "warn" => WarmBrush,
                    "danger" => DangerBrush,
                    _ => MutedBrush,
                },
            },
        };
    }

    public static Control SectionHeader(string title, Control? right = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 2) };
        grid.Children.Add(T(title.ToUpperInvariant(), "sectionTitle"));
        if (right is not null)
        {
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
        }
        return grid;
    }

    public static Control Divider()
        => new Border { Height = 1, Background = LineBrush, Margin = new Thickness(0, 4) };

    public static ProgressBar Meter()
        => new()
        {
            Minimum = 0,
            Maximum = 1,
            Height = 5,
            Background = Brush("#18202A"),
            Foreground = AccentBrush,
        };

    public static Control Scroll(Control content, bool horizontal = false)
        => new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = horizontal ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto : Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

    public static Grid Columns(params (string Width, Control Child)[] cells)
    {
        var grid = new Grid();
        foreach (var (width, _) in cells) grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        for (var i = 0; i < cells.Length; i++)
        {
            Grid.SetColumn(cells[i].Child, i);
            grid.Children.Add(cells[i].Child);
        }
        return grid;
    }

    public static TextBlock Empty(string text)
        => new() { Text = text, Classes = { "hint" }, Margin = new Thickness(0, 8) };

    public static void SetClass(Control control, string name, bool value)
    {
        if (value)
        {
            if (!control.Classes.Contains(name)) control.Classes.Add(name);
        }
        else
        {
            control.Classes.Remove(name);
        }
    }
}
