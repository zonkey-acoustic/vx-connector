namespace VxProxy;

/// <summary>Prompts for the IP address of the PC the simulator runs on.</summary>
public sealed class SimulatorIpDialog : Form
{
    /// <summary>The accepted address, or null for this PC. Valid once the dialog returns OK.</summary>
    public string? SimulatorIp { get; private set; }

    public SimulatorIpDialog(string? current)
    {
        Text = "Simulator IP";
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;   // opened from the tray, so there is no owner window to sit above

        var label = new Label
        {
            Text = "IP address of the PC running your simulator.\nLeave blank if it runs on this PC.",
            AutoSize = true,
            Margin = new Padding(3, 3, 3, 8),
        };
        var input = new TextBox { Text = current ?? "", Width = 280, PlaceholderText = "e.g. 192.168.1.50" };
        var ok = new Button { Text = "OK", AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };

        ok.Click += (_, _) =>
        {
            if (!SimConfig.TryParseSimulatorIp(input.Text, out var ip))
            {
                MessageBox.Show(this, "Enter an IPv4 address such as 192.168.1.50, or leave it blank.",
                    "VX Connector", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                input.Focus();
                input.SelectAll();
                return;
            }
            SimulatorIp = ip;
            DialogResult = DialogResult.OK;
        };

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0),
        };
        buttons.Controls.AddRange(new Control[] { cancel, ok });

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(12) };
        layout.Controls.Add(label);
        layout.Controls.Add(input);
        layout.Controls.Add(buttons);
        Controls.Add(layout);

        AcceptButton = ok;
        CancelButton = cancel;
        ActiveControl = input;
    }
}
