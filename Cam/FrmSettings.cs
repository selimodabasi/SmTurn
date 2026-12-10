using System.Diagnostics;

namespace SmTurn;

internal sealed class FrmSettings : Form
{
    private readonly MachineSettings edit = MachineSettings.Current.Clone();

    public FrmSettings()
    {
        Text = "Ayarlar";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(580, 680);
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(30, 36, 46);
        ForeColor = Color.White;

        var grid = new PropertyGrid
        {
            Dock = DockStyle.Fill,
            SelectedObject = edit,
            PropertySort = PropertySort.Categorized,
            ToolbarVisible = false,
            ViewBackColor = Color.FromArgb(37, 43, 54),
            ViewForeColor = Color.Gainsboro,
            ViewBorderColor = Color.FromArgb(50, 57, 70),
            LineColor = Color.FromArgb(50, 57, 70),
            CategoryForeColor = Color.White,
            CategorySplitterColor = Color.FromArgb(50, 57, 70),
            HelpBackColor = Color.FromArgb(30, 36, 46),
            HelpForeColor = Color.Gainsboro,
            HelpBorderColor = Color.FromArgb(50, 57, 70)
        };

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
            BackColor = BackColor
        };
        var ok = Btn("Kaydet", DialogResult.OK, Color.FromArgb(0, 122, 204));
        var cancel = Btn("İptal", DialogResult.Cancel, Color.FromArgb(58, 66, 80));
        var posts = Btn("Post klasörü…", DialogResult.None, Color.FromArgb(58, 66, 80));
        posts.Click += (_, _) =>
        {
            PostLibrary.EnsureDefault();
            Process.Start(new ProcessStartInfo("explorer.exe", PostLibrary.Folder) { UseShellExecute = true });
        };
        bottom.Controls.AddRange([ok, cancel, posts]);

        Controls.Add(grid);
        Controls.Add(bottom);
        grid.BringToFront();
        AcceptButton = ok;
        CancelButton = cancel;

        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK) return;
            if (edit.ProgramNumber is < 1 or > 9999)
            {
                MessageBox.Show(this, "Program numarası 1–9999 olmalı.", "Ayarlar",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            try { MachineSettings.Replace(edit); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Ayarlar kaydedilemedi:\n" + ex.Message, "Ayarlar",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                e.Cancel = true;
            }
        };
    }

    private static Button Btn(string text, DialogResult r, Color back) => new()
    {
        Text = text,
        DialogResult = r,
        AutoSize = true,
        FlatStyle = FlatStyle.Flat,
        BackColor = back,
        ForeColor = Color.White,
        Padding = new Padding(10, 2, 10, 2),
        Margin = new Padding(6, 0, 0, 0)
    };
}
