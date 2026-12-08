using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Baudwork.Core.Radio;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class RigPage : PageBase
{
    private static readonly (PttMethod Method, string Label, string Blurb)[] PttMethods =
    [
        (PttMethod.Cat, "CAT", "Send TX;/RX; or the rig's CAT command over serial or TCP."),
        (PttMethod.Rts, "RTS", "Key transmit with the serial RTS line."),
        (PttMethod.Dtr, "DTR", "Key transmit with the serial DTR line."),
        (PttMethod.Gpio, "GPIO", "Drive a GPIO pin on a USB interface board."),
        (PttMethod.Vox, "VOX", "Let the rig's voice-operated transmit follow audio."),
        (PttMethod.None, "None", "No PTT control; key the rig by hand."),
    ];

    private static readonly string[] CatNames =
    [
        "Simulated (no radio)", "Kenwood / Elecraft", "Yaesu", "Icom CI-V (not supported)", "rigctld TCP",
    ];

    private TextBox _name = null!;
    private ComboBox _cat = null!;
    private TextBox _port = null!;
    private ComboBox _baud = null!;
    private TextBox _tcpHost = null!;
    private TextBox _tcpPort = null!;
    private TextBox _poll = null!;
    private TextBox _lead = null!;
    private Button _read = null!;
    private TextBlock _linkState = null!;
    private TextBlock _message = null!;
    private Button _connect = null!;
    private Button _disconnect = null!;
    private Button _send = null!;
    private Button _test = null!;
    private readonly List<(PttMethod Method, Button Button)> _ptt = [];
    private WrapPanel _pttGrid = null!;
    private bool _updating;

    public RigPage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    /// <summary>
    /// Built per page build. Controls kept from a previous build are still
    /// parented by the discarded tree, so reusing them throws when the page is
    /// rebuilt.
    /// </summary>
    private void CreateControls()
    {
        _name = Ui.Input(Vm.Rig.Name);
        _port = Ui.Input(Vm.Rig.Port);
        _tcpHost = Ui.Input(Vm.Rig.TcpHost);
        _tcpPort = Ui.Input(Vm.Rig.TcpPort.ToString());
        _poll = Ui.Input(Vm.Rig.PollMs.ToString());
        _lead = Ui.Input(Vm.Rig.PttLeadMs.ToString());
        _cat = Ui.Select(CatNames, CatIndex(Vm.Rig.Cat), index =>
        {
            if (_updating) return;
            Vm.UpdateRig(r => r.Cat = index switch
            {
                1 => CatProtocol.Kenwood,
                2 => CatProtocol.Yaesu,
                3 => CatProtocol.Icom,
                4 => CatProtocol.Rigctld,
                _ => CatProtocol.Simulated,
            });
        });
        _baud = Ui.Select(["4800", "9600", "19200", "38400", "57600", "115200"],
            Math.Max(0, Array.IndexOf(new[] { 4800, 9600, 19200, 38400, 57600, 115200 }, Vm.Rig.Baud)),
            index => { if (!_updating) Vm.UpdateRig(r => r.Baud = new[] { 4800, 9600, 19200, 38400, 57600, 115200 }[index]); });

        _name.TextChanged += (_, _) => { if (!_updating) Vm.UpdateRig(r => r.Name = _name.Text ?? ""); };
        _port.TextChanged += (_, _) => { if (!_updating) Vm.UpdateRig(r => r.Port = _port.Text ?? ""); };
        _tcpHost.TextChanged += (_, _) => { if (!_updating) Vm.UpdateRig(r => r.TcpHost = _tcpHost.Text ?? ""); };
        _tcpPort.TextChanged += (_, _) => { if (!_updating && int.TryParse(_tcpPort.Text, out var port)) Vm.UpdateRig(r => r.TcpPort = port); };
        _poll.TextChanged += (_, _) => { if (!_updating && int.TryParse(_poll.Text, out var ms)) Vm.UpdateRig(r => r.PollMs = Math.Clamp(ms, 100, 5000)); };
        _lead.TextChanged += (_, _) => { if (!_updating && int.TryParse(_lead.Text, out var ms)) Vm.UpdateRig(r => r.PttLeadMs = Math.Clamp(ms, 50, 2000)); };

        _linkState = Ui.T("", "hint mono");
        _message = Ui.T("", "hint mono");
        _connect = Ui.B("Connect", async () => await Vm.ConnectRigAsync(), "primary");
        _disconnect = Ui.B("Disconnect", async () => await Vm.DisconnectRigAsync());
        _send = Ui.B("Send frequency", async () => await Vm.SendFrequencyToRigAsync());
        _read = Ui.B("Read frequency", async () => await Vm.ReadFrequencyFromRigAsync());
        _test = Ui.B("Test PTT (2 s)", async () =>
        {
            if (Vm.PttTesting) Vm.StopTransmit();
            else await Vm.TestPttAsync();
        });
    }

    private static int CatIndex(CatProtocol protocol) => protocol switch
    {
        CatProtocol.Kenwood => 1,
        CatProtocol.Yaesu => 2,
        CatProtocol.Icom => 3,
        CatProtocol.Rigctld => 4,
        _ => 0,
    };

    protected override void Build()
    {
        CreateControls();
        PageStack.Children.Add(BuildHeader());
        PageStack.Children.Add(BuildControl());
        PageStack.Children.Add(BuildPtt());
        PageStack.Children.Add(BuildManager());
        var audio = new AudioPanel(Vm);
        var audioWrap = new Border { Child = audio };
        RegisterAnchor("audio", audioWrap);
        PageStack.Children.Add(audioWrap);
        Refresh();
    }

    private Control BuildHeader()
    {
        var left = Ui.V(3,
            Ui.T("RIG", "eyebrow"),
            Ui.T("Control and PTT.", "h1"),
            Ui.T("Serial CAT, rigctld, PTT keying and audio routing. Settings persist on this machine.", "lede"));
        _linkState.HorizontalAlignment = HorizontalAlignment.Right;
        _linkState.VerticalAlignment = VerticalAlignment.Bottom;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(left);
        Grid.SetColumn(_linkState, 1);
        grid.Children.Add(_linkState);
        return grid;
    }

    private Control BuildControl()
    {
        var fields = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(string label, Control control, double width)
        {
            var field = Ui.Field(label, control);
            field.Width = width;
            field.Margin = new Thickness(0, 0, 9, 9);
            fields.Children.Add(field);
        }
        Add("Rig name", _name, 180);
        Add("CAT protocol", _cat, 210);
        Add("Serial port", _port, 110);
        Add("Baud rate", _baud, 100);
        Add("TCP host (rigctld)", _tcpHost, 140);
        Add("TCP port", _tcpPort, 90);
        Add("Poll interval (ms)", _poll, 130);
        Add("PTT lead (ms)", _lead, 110);
        var actions = Ui.H(8, _connect, _disconnect, _send, _read, _test);
        var card = Ui.Card(Ui.V(10, Ui.SectionHeader("Rig control", Ui.T("", "hint mono")), fields, actions, _message));
        RegisterAnchor("control", card);
        return card;
    }

    private Control BuildPtt()
    {
        _ptt.Clear();
        _pttGrid = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (method, label, blurb) in PttMethods)
        {
            var button = new Button
            {
                Content = Ui.V(3, Ui.T(label), Ui.T(blurb, "hint")),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Width = 300,
                Padding = new Thickness(10),
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 0, 6, 6),
                Background = Ui.Panel2Bg,
                BorderBrush = Ui.LineBrush,
                BorderThickness = new Thickness(1),
            };
            button.Click += (_, _) =>
            {
                Vm.UpdateRig(r => r.Ptt = method);
                RefreshPtt();
            };
            _ptt.Add((method, button));
            _pttGrid.Children.Add(button);
        }
        var card = Ui.Card(Ui.V(10,
            Ui.SectionHeader("PTT configuration", Ui.T("", "hint mono")),
            _pttGrid,
            Ui.T("PTT is asserted before audio starts and released after the last symbol. VOX needs no control " +
                 "line; None leaves keying to the operator while the modem audio still plays.", "hint")));
        RegisterAnchor("ptt", card);
        return card;
    }

    private Control BuildManager()
    {
        var left = Ui.V(5,
            Ui.T("WHAT WORKS HERE", "sectionTitle"),
            Ui.T("Kenwood and Yaesu share the FA frequency command and TX;/RX; PTT, so one small serial writer " +
                 "covers both. rigctld over TCP uses F and T commands. Icom CI-V is not implemented directly; " +
                 "use rigctld/Hamlib with CAT PTT, or Simulated CAT with RTS/DTR for PTT-only keying.", "hint"),
            Ui.T("RTS and DTR keying use the serial control lines; GPIO needs a separate interface and is not " +
                 "available on this Windows build.", "hint"));
        var right = Ui.V(5,
            Ui.T("STATUS", "sectionTitle"),
            Ui.T("The router is closed until you press Connect; no serial port is opened at startup. The live " +
                 "link state is shown above and in the message line.", "hint"),
            Ui.T("PTT follows the selected method. CAT PTT sends the rig's own key command; RTS and DTR key the " +
                 "serial control lines directly.", "hint"));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        grid.Children.Add(left);
        right.Margin = new Thickness(24, 0, 0, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        var card = Ui.Card(Ui.V(10, Ui.SectionHeader("CAT manager", Ui.Tag("native serial")), grid));
        RegisterAnchor("hamlib", card);
        return card;
    }

    private void Refresh()
    {
        _updating = true;
        try
        {
            if (!_name.IsFocused) _name.Text = Vm.Rig.Name;
            if (!_port.IsFocused) _port.Text = Vm.Rig.Port;
            if (!_tcpHost.IsFocused) _tcpHost.Text = Vm.Rig.TcpHost;
            if (!_tcpPort.IsFocused) _tcpPort.Text = Vm.Rig.TcpPort.ToString();
            if (!_poll.IsFocused) _poll.Text = Vm.Rig.PollMs.ToString();
            if (!_lead.IsFocused) _lead.Text = Vm.Rig.PttLeadMs.ToString();
            _cat.SelectedIndex = CatIndex(Vm.Rig.Cat);
            _baud.SelectedIndex = Math.Max(0, Array.IndexOf(new[] { 4800, 9600, 19200, 38400, 57600, 115200 }, Vm.Rig.Baud));
        }
        finally
        {
            _updating = false;
        }
        _linkState.Text = Vm.RigConnected ? "● link open" : "○ no link";
        _linkState.Foreground = Vm.RigConnected ? Ui.GoodBrush : Ui.MutedBrush;
        var unsupportedIcom = Vm.Rig.Cat == CatProtocol.Icom;
        _message.Text = unsupportedIcom
            ? "Icom CI-V is not implemented. Use rigctld/Hamlib with CAT PTT, or Simulated CAT with RTS/DTR for PTT-only keying."
            : Vm.RigMessage;
        var busy = Vm.RigBusy || Vm.TxBusy || Vm.PttTesting;
        _connect.Content = Vm.RigBusy ? "Working…" : Vm.RigConnected ? "Reconnect" : "Connect";
        _connect.IsEnabled = !busy && !unsupportedIcom;
        _disconnect.IsEnabled = Vm.RigConnected && !busy;
        _send.IsEnabled = Vm.RigConnected && !busy;
        _read.IsEnabled = Vm.RigConnected && !busy;
        _test.IsEnabled = Vm.RigConnected && !Vm.TxBusy;
        _test.Content = Vm.PttTesting ? "Stop PTT test" : "Test PTT (2 s)";
        RefreshPtt();
    }

    private void RefreshPtt()
    {
        foreach (var (method, button) in _ptt)
        {
            var on = Vm.Rig.Ptt == method;
            button.Background = Ui.Brush(on ? "#13322E" : "#0B1016");
            button.BorderBrush = Ui.Brush(on ? "#3A9A8C" : "#1C232D");
        }
    }

    protected override void OnVmChanged() => Refresh();

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(WorkbenchViewModel.PttTesting)
            or nameof(WorkbenchViewModel.Txing) or nameof(WorkbenchViewModel.TxPending)
            or nameof(WorkbenchViewModel.TxBusy) or nameof(WorkbenchViewModel.RigConnected)
            or nameof(WorkbenchViewModel.RigBusy) or nameof(WorkbenchViewModel.RigMessage))
            Refresh();
    }
}
