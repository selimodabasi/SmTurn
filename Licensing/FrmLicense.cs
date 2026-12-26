namespace SmTurn.Licensing;

public sealed class FrmLicense : Form
{
    readonly TextBox _key = new() { Width = 340, CharacterCasing = CharacterCasing.Upper, Font = new Font("Consolas", 11f) };
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(340, 0) };
    readonly Button _ok = new() { Text = "Etkinleştir", Width = 110, Height = 30 };
    readonly Button _exit = new() { Text = "Çıkış", Width = 110, Height = 30, DialogResult = DialogResult.Cancel };

    public FrmLicense(string? key = null)
    {
        Text = "SmTurn — Lisans Etkinleştirme";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);

        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        flow.Controls.Add(new Label { Text = "Lisans anahtarınızı girin:", AutoSize = true });
        _key.Text = key ?? "";
        flow.Controls.Add(_key);
        flow.Controls.Add(new Label
        {
            Text = "Bilgisayar kimliği: " + LicenseClient.MachineId,
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(3, 6, 3, 6)
        });
        flow.Controls.Add(_status);

        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
        buttons.Controls.Add(_ok);
        buttons.Controls.Add(_exit);
        flow.Controls.Add(buttons);
        Controls.Add(flow);

        AcceptButton = _ok;
        CancelButton = _exit;

        _ok.Click += async (_, _) =>
        {
            _ok.Enabled = false;
            _status.ForeColor = Color.Gray;
            _status.Text = "Sunucuya bağlanılıyor…";
            string? err = await LicenseClient.ActivateAsync(_key.Text);
            if (err is null) { DialogResult = DialogResult.OK; return; }
            _status.ForeColor = Color.Firebrick;
            _status.Text = err;
            _ok.Enabled = true;
        };
    }
}
