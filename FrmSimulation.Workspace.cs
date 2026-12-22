using System.Drawing;
using System.Windows.Forms;

namespace SmTurn;

public sealed partial class FrmSimulation
{
    private void StyleSimulationWorkspace(
        TableLayoutPanel head,
        SplitContainer split,
        TableLayoutPanel side,
        TableLayoutPanel bottom,
        FlowLayoutPanel transport,
        Button sidebar)
    {
        Color surface = Panel1;
        Color raised = ControlPaint.Light(surface, 0.12f);
        Color line = ControlPaint.Light(surface, 0.26f);
        Color text = Color.FromArgb(233, 240, 246);
        Color muted = Color.FromArgb(171, 190, 205);

        Text = "SmTurn  |  İşleme simülasyonu";
        BackColor = Back;
        head.BackColor = surface;
        side.BackColor = surface;
        bottom.BackColor = surface;
        transport.BackColor = surface;

        if (head.GetControlFromPosition(0, 0) is Label title)
        {
            title.Text = "SMTURN   /   İşleme simülasyonu";
            title.ForeColor = text;
        }

        machineStatus.ForeColor = muted;
        machineStatus.AccessibleName = "Program özeti";
        lblInfo.ForeColor = text;
        lblInfo.BackColor = surface;
        lst.BackColor = Back;
        lst.ForeColor = text;
        lst.BorderStyle = BorderStyle.None;
        lst.IntegralHeight = false;
        lst.HorizontalScrollbar = true;
        lst.AccessibleName = "NC program blokları";

        if (side.GetControlFromPosition(0, 1) is Label blocks)
        {
            blocks.Text = "NC PROGRAMI  /  BLOKLAR";
            blocks.ForeColor = Accent;
        }

        // Eski araç çubuğundaki gelişmiş kontrolleri atmıyoruz.
        // Kendi olaylarıyla birlikte açılır panele taşıyoruz.
        var advanced = transport.Controls.Cast<Control>()
            .Where(c => c != btnReset && c != btnPrev && c != btnPlay &&
                        c != btnNext && c != sidebar && c != cmbSpeed)
            .ToArray();

        var options = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12),
            BackColor = surface,
            ForeColor = text
        };

        Control Row(string caption, Control editor)
        {
            var row = new TableLayoutPanel
            {
                Width = 248,
                Height = 36,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                BackColor = surface
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            row.Controls.Add(new Label
            {
                Text = caption,
                Dock = DockStyle.Fill,
                ForeColor = text,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);
            editor.Dock = DockStyle.Fill;
            editor.Margin = new Padding(2, 5, 2, 2);
            row.Controls.Add(editor, 1, 0);
            return row;
        }

        options.Controls.Add(Row("İlerleme oranı (%)", numOvr));
        options.Controls.Add(Row("G0 hızı (mm/dk)", numRapid));

        foreach (var c in advanced)
        {
            if (c == numOvr || c == numRapid) continue;
            if (c is Label) { c.Dispose(); continue; }
            if (c is CheckBox check)
            {
                check.AutoSize = true;
                check.ForeColor = text;
                check.Margin = new Padding(2, 6, 2, 2);
            }
            options.Controls.Add(c);
        }
        chkAll.Text = "Gelecek takım yolları";
        chkRapid.Text = "Hızlı hareketler (G0)";
        chkAll.Checked = false;

        var optionsHost = new ToolStripControlHost(options)
        {
            AutoSize = true,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        var popup = new ToolStripDropDown
        {
            Padding = new Padding(1),
            BackColor = line,
            AutoClose = true
        };
        popup.Items.Add(optionsHost);
        Disposed += (_, _) => popup.Dispose();

        void StyleButton(Button b, string accessibleName, bool primary = false)
        {
            b.AccessibleName = accessibleName;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = new Size(primary ? 108 : 44, 34);
            b.Padding = new Padding(8, 0, 8, 0);
            b.Margin = new Padding(2, 2, 2, 0);
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.BackColor = primary ? Accent : raised;
            b.ForeColor = primary && Accent.GetBrightness() > 0.57f ? Back : text;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = line;
            b.FlatAppearance.MouseOverBackColor =
                ControlPaint.Light(primary ? Accent : raised, 0.18f);
            b.Cursor = Cursors.Hand;
        }

        StyleButton(btnReset, "Programın başına dön");
        StyleButton(btnPrev, "Önceki hareket");
        StyleButton(btnPlay, "Oynat veya duraklat", primary: true);
        StyleButton(btnNext, "Sonraki hareket");
        StyleButton(sidebar, "NC ve işlem bilgisi panelini göster veya gizle");
        // btnPlay.Text oynatma motoruna aittir; burada üzerine yazmıyoruz.
        btnReset.Text = "Başa al";
        btnPrev.Text = "◀";
        btnNext.Text = "▶";
        sidebar.Text = "NC paneli";

        var fit = new Button { Text = "Sığdır" };
        StyleButton(fit, "Parçayı görünüme sığdır");
        fit.Click += (_, _) => { Fit(); canvas.Invalidate(); };

        var settings = new Button { Text = "Görünüm ve hız  ▴" };
        StyleButton(settings, "Yol katmanları ve hız ayarları");
        settings.Click += (_, _) =>
        {
            if (!popup.Visible)
                popup.Show(settings, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        };

        var speedLabel = new Label
        {
            Text = "Hız",
            AutoSize = true,
            ForeColor = muted,
            Margin = new Padding(12, 10, 2, 0)
        };
        cmbSpeed.AccessibleName = "Oynatma hızı";
        cmbSpeed.Width = 76;
        cmbSpeed.Margin = new Padding(2, 6, 8, 0);

        transport.SuspendLayout();
        transport.Controls.Clear(); // Remove: mevcut düğmeler dispose edilmez.
        transport.WrapContents = false;
        transport.AutoScroll = true;
        transport.Padding = new Padding(6, 2, 6, 0);
        transport.Controls.AddRange(new Control[]
        {
            btnReset, btnPrev, btnPlay, btnNext, speedLabel, cmbSpeed,
            fit, sidebar, settings
        });
        transport.ResumeLayout(true);

        split.Panel2Collapsed = true;
        split.SplitterWidth = 5;
        split.BackColor = line;
        split.Panel1.BackColor = Back;
        split.Panel2.BackColor = surface;
        bar.AccessibleName = "Simülasyon zaman çizgisi";
    }
}