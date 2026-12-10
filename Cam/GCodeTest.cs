using System.Text;

namespace SmTurn;

/// <summary>
/// GEÇİCİ: G-kod motorunu elle hazırlanmış örnek operasyonlarla dener.
/// 2. aşamada gerçek operasyon dönüştürücüsü yazılınca bu dosya silinecek.
/// </summary>
internal static class GCodeTest
{
    public static void Show(IWin32Window owner)
    {
        // ---------------- Takımlar ----------------
        var t1 = new JobTool { Number = 1, Name = "Sağ kalem R0.4", Spindle = SpindleDir.M03, NoseRadius = 0.4 };
        var t3 = new JobTool { Number = 3, Name = "Kanal 2mm", Spindle = SpindleDir.M04, Width = 2 };
        var t4 = new JobTool { Number = 4, Name = "Diş 60°", Spindle = SpindleDir.M03 };

        // ---------------- 1. Dış torna: G71 kaba + G70 finiş ----------------
        var op1 = new JobOp
        {
            Name = "Dış Torna",
            Tool = t1,
            Rpm = 1200,
            Feed = 150,
            EnvelopeX = 20,
            FinishAllowance = 0.2,
            FinishRpm = 1800,
            FinishFeed = 80
        };
        op1.Items.Add(new NcRough(1.0, 0.5, 0.4, 0.1, true, new NcItem[]
        {
            new NcRapid(11, null),            // ilk satır yalnız X (Fanuc Tip I)
            new NcLine(null, 0, 80),
            new NcLine(12, -0.5, 80),         // ön pah
            new NcLine(12, -5, 80),
            new NcLine(16, -5, 80),
            new NcLine(16, -15, 80),
            new NcLine(22, null, 80)          // ham çapın dışına çıkış
        }));

        // ---------------- 2. Pah: aynı takım, aynı yön ----------------
        var op2 = new JobOp { Name = "Pah", Tool = t1, Rpm = 1500, Feed = 100, EnvelopeX = 20 };
        op2.Items.Add(new NcRapid(9, 1));     // alnın önünde (Z+), parçaya değmez
        op2.Items.Add(new NcLine(12, -0.5, 100));

        // ---------------- 3. Kanal: farklı takım, M04 ----------------
        var op3 = new JobOp { Name = "Kanal", Tool = t3, Rpm = 800, Feed = 40, EnvelopeX = 20 };
        op3.Items.Add(new NcRapid(null, -10));    // X22 hizasında (ham Ø20 dışında) Z'ye git
        op3.Items.Add(new NcLine(14, null, 40));
        op3.Items.Add(new NcDwell(0.3));          // dipte bekleme
        op3.Items.Add(new NcRapid(22, null));

        // ---------------- 4. Diş: M12x1, G76 ----------------
        const double pitch = 1.0;
        double h = Math.Round(0.6134 * pitch, 3);           // diş yüksekliği (yarıçap)
        var op4 = new JobOp { Name = "Diş M12x1", Tool = t4, Rpm = 900, Feed = 100, EnvelopeX = 20 };
        op4.Items.Add(new NcThread(
            XStart: 14, ZStart: 3,
            XRoot: 12 - 2 * h, ZEnd: -4.5,
            Lead: pitch,                                      // F = hatve
            Height: h, FirstDepth: 0.25, MinDepth: 0.05, FinishAllow: 0.05,
            FinishPasses: 2, Chamfer: 10, Angle: 60));

        var job = new JobInfo
        {
            ProjectName = "G-Kod Testi",
            StockText = "Çubuk Ø20 x 50",
            Coolant = true,
            BarFeed = true,
            BarFeedLength = 25
        };

        var result = ProgramBuilder.Build(job, new[] { op1, op2, op3, op4 });
        ShowResult(owner, result);
    }

    // =====================================================================
    //  Sonuç penceresi: G-kod + uyarılar + kaydet
    // =====================================================================
    public static void ShowResult(IWin32Window owner, GResult r)
    {
        var back = Color.FromArgb(30, 36, 46);
        var panel = Color.FromArgb(37, 43, 54);

        using var f = new Form
        {
            Text = "G-Kod" + (r.HasErrors ? "  —  HATALI" : ""),
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(820, 760),
            MinimizeBox = false,
            ShowInTaskbar = false,
            BackColor = back,
            ForeColor = Color.White
        };

        var code = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 10.5f),
            BackColor = Color.FromArgb(20, 24, 30),
            ForeColor = Color.FromArgb(220, 230, 240),
            BorderStyle = BorderStyle.None,
            Text = r.Code
        };

        var warnList = new ListBox
        {
            Dock = DockStyle.Bottom,
            Height = r.Warnings.Count == 0 ? 0 : Math.Min(160, 22 + r.Warnings.Count * 18),
            BackColor = panel,
            ForeColor = Color.White,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 18,
            Font = new Font("Segoe UI", 9.5f)
        };
        foreach (var x in r.Warnings) warnList.Items.Add(x);
        warnList.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var x = (GWarning)warnList.Items[e.Index];
            var col = x.Level switch
            {
                WarnLevel.Hata => Color.FromArgb(255, 110, 95),
                WarnLevel.Uyari => Color.FromArgb(240, 190, 80),
                _ => Color.FromArgb(140, 190, 255)
            };
            e.DrawBackground();
            TextRenderer.DrawText(e.Graphics, x.ToString(), e.Font, e.Bounds, col,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
            BackColor = back
        };
        var btnClose = Btn("Kapat", Color.FromArgb(58, 66, 80));
        var btnSave = Btn("Kaydet…", Color.FromArgb(0, 122, 204));
        var btnCopy = Btn("Kopyala", Color.FromArgb(58, 66, 80));
        btnClose.Click += (_, _) => f.Close();
        btnCopy.Click += (_, _) => Clipboard.SetText(r.Code);
        btnSave.Click += (_, _) =>
        {
            if (r.HasErrors &&
                MessageBox.Show(f, "Programda HATA seviyesinde uyarılar var.\nYine de kaydedilsin mi?",
                                "G-Kod", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            using var sfd = new SaveFileDialog
            {
                Filter = $"NC dosyası (*{r.Extension})|*{r.Extension}|Tüm dosyalar (*.*)|*.*",
                FileName = "O" + MachineSettings.Current.ProgramNumber.ToString("0000") + r.Extension
            };
            if (sfd.ShowDialog(f) != DialogResult.OK) return;

            // Fanuc ASCII bekler: BOM'suz, CRLF
            File.WriteAllText(sfd.FileName, r.Code, new UTF8Encoding(false));
        };
        bottom.Controls.AddRange([btnClose, btnSave, btnCopy]);

        var info = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            Padding = new Padding(8, 3, 0, 0),
            BackColor = back,
            ForeColor = Color.FromArgb(140, 150, 165),
            Text = $"{r.Code.Split('\n').Length - 1} satır  •  " +
                   $"{r.Warnings.Count(x => x.Level == WarnLevel.Hata)} hata, " +
                   $"{r.Warnings.Count(x => x.Level == WarnLevel.Uyari)} uyarı"
        };

        f.Controls.Add(code);
        f.Controls.Add(warnList);
        f.Controls.Add(info);
        f.Controls.Add(bottom);
        code.BringToFront();

        f.ShowDialog(owner);
    }

    private static Button Btn(string text, Color backColor) => new()
    {
        Text = text,
        AutoSize = true,
        FlatStyle = FlatStyle.Flat,
        BackColor = backColor,
        ForeColor = Color.White,
        Padding = new Padding(10, 2, 10, 2),
        Margin = new Padding(6, 0, 0, 0)
    };
}
