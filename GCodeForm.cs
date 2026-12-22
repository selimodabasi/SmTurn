using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using SmTurn.Services;

namespace SmTurn;

/// <summary>G-kod önizleme, kaydetme ve kopyalama penceresi.</summary>
public sealed class GCodeForm : Form
{
    private static readonly GCodeOptions Opt = new();
    internal static string GenerateForSimulation(CamProject project)
    => new GCodeGenerator(Opt).Generate(project);

    private static readonly Color Bg = Color.FromArgb(30, 30, 30);
    private static readonly Color Pnl = Color.FromArgb(45, 45, 48);
    private static readonly Color Fg = Color.FromArgb(220, 220, 220);

    // Sıra önemli: sonraki kural öncekini ezer (yorum en son)
    private static readonly (Regex Re, Color C)[] Rules =
    {
        (new(@"\bG\d+\b"),                         Color.FromArgb(220, 200, 120)),
        (new(@"\bG0\b"),                           Color.FromArgb(255, 140, 80)),
        (new(@"\bG[123]\b|\bG32\b"),               Color.FromArgb(90, 170, 255)),
        (new(@"\bT\d+"),                           Color.FromArgb(120, 220, 120)),
        (new(@"\bM\d+"),                           Color.FromArgb(200, 130, 255)),
        (new(@"^N\d+", RegexOptions.Multiline),    Color.FromArgb(110, 110, 110)),
        (new(@"\([^)\r\n]*\)"),                    Color.FromArgb(110, 150, 110)),
    };

    private readonly CamProject _project;
    private readonly string _baseName;
    private readonly RichTextBox _txt = new();
    private readonly ListBox _warn = new();
    private readonly ToolStripStatusLabel _status = new();

    public GCodeForm(CamProject project, string baseName)
    {
        _project = project;
        _baseName = baseName;

        Text = "G-Kod — " + baseName;
        Size = new Size(900, 700);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Bg;
        ForeColor = Fg;
        KeyPreview = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        // Araç çubuğu
        var ts = new ToolStrip
        {
            BackColor = Pnl,
            ForeColor = Fg,
            GripStyle = ToolStripGripStyle.Hidden,
            RenderMode = ToolStripRenderMode.System,
            Padding = new Padding(6, 2, 6, 2)
        };
        ts.Items.Add(Btn("💾 Kaydet (Ctrl+S)", Save));
        ts.Items.Add(Btn("📋 Kopyala", CopyAll));
        ts.Items.Add(Btn("⟳ Yenile (F5)", Build));
        ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add(Toggle("Çevrim (G71/G73/G76)", () => Opt.UseCycles, v => Opt.UseCycles = v));
        var cmbComp = new ToolStripComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            AutoSize = false,
            Width = 190,
            BackColor = Pnl,
            ForeColor = Fg,
            FlatStyle = FlatStyle.Flat
        };
        cmbComp.Items.AddRange(new object[] { "Telafi: CAM (önerilen)", "Telafi: Makine G41/G42", "Telafi: Kapalı" });
        cmbComp.SelectedIndex = (int)Opt.Telafi;
        cmbComp.SelectedIndexChanged += (_, _) => { Opt.Telafi = (TelafiModu)cmbComp.SelectedIndex; Build(); };
        ts.Items.Add(cmbComp);

        ts.Items.Add(Toggle("İlerleme mm/dev (G99)", () => Opt.FeedPerRev, v => Opt.FeedPerRev = v));
        ts.Items.Add(new ToolStripSeparator());

        ts.Items.Add(Btn("Kapat", Close));

        // Kod alanı
        _txt.Dock = DockStyle.Fill;
        _txt.BackColor = Bg;
        _txt.ForeColor = Fg;
        _txt.BorderStyle = BorderStyle.None;
        _txt.Font = new Font("Consolas", 11f);
        _txt.ReadOnly = true;
        _txt.WordWrap = false;
        _txt.DetectUrls = false;

        // Uyarılar
        _warn.Dock = DockStyle.Bottom;
        _warn.Height = 110;
        _warn.BackColor = Color.FromArgb(50, 40, 25);
        _warn.ForeColor = Color.Orange;
        _warn.BorderStyle = BorderStyle.None;
        _warn.Font = new Font("Segoe UI", 9.5f);

        var ss = new StatusStrip { BackColor = Pnl, ForeColor = Fg, SizingGrip = false };
        ss.Items.Add(_status);

        Controls.Add(_txt);
        Controls.Add(_warn);
        Controls.Add(ts);
        Controls.Add(ss);

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S) { Save(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.F5) { Build(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) Close();
        };

        Build();
    }

    private static ToolStripButton Btn(string text, Action a)
    {
        var b = new ToolStripButton(text) { ForeColor = Fg };
        b.Click += (_, _) => a();
        return b;
    }
    private ToolStripButton Toggle(string text, Func<bool> get, Action<bool> set)
    {
        var b = new ToolStripButton(text) { CheckOnClick = true, Checked = get(), ForeColor = Fg };
        b.CheckedChanged += (_, _) => { set(b.Checked); Build(); };
        return b;
    }

    // ------------------------------------------------------------
    private void Build()
    {
        Opt.ProgramName = _baseName;
        Opt.ProjectFile = _baseName + ".smt";
        Opt.Operator = Environment.UserName;

        var warnings = GCodeCheck.Run(_project, Opt);
        string code;
        try
        {
            var gen = new GCodeGenerator(Opt);
            code = gen.Generate(_project);
            warnings.AddRange(gen.Warnings);
        }
        catch (Exception ex)
        {
            code = "(G-KOD URETILEMEDI)\r\n(" + ex.Message + ")";
        }

        _warn.Items.Clear();
        foreach (var w in warnings) _warn.Items.Add("⚠ " + w);
        _warn.Visible = warnings.Count > 0;

        _txt.Text = code;
        Highlight();

        int lines = code.Split('\n').Length;
        _status.Text = $"{_project.Operations.Count} işlem  •  {lines} satır  •  {warnings.Count} uyarı";
    }



    private void Highlight()
    {
        SendMessage(_txt.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        try
        {
            string t = _txt.Text;
            _txt.SelectAll();
            _txt.SelectionColor = Fg;
            foreach (var (re, c) in Rules)
                foreach (Match m in re.Matches(t))
                {
                    _txt.Select(m.Index, m.Length);
                    _txt.SelectionColor = c;
                }
            _txt.Select(0, 0);
        }
        finally
        {
            SendMessage(_txt.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            _txt.Invalidate();
        }
    }

    private void Save()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "G-Kodu Kaydet",
            FileName = _baseName + ".nc",
            Filter = "NC dosyası (*.nc)|*.nc|TAP dosyası (*.tap)|*.tap|Metin (*.txt)|*.txt|Tüm dosyalar|*.*",
            AddExtension = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            // CNC kontrolleri için ASCII + CRLF
            string text = _txt.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            File.WriteAllText(dlg.FileName, text, Encoding.ASCII);
            _status.Text = "Kaydedildi: " + dlg.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Kaydetme hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void CopyAll()
    {
        if (_txt.TextLength == 0) return;
        Clipboard.SetText(_txt.Text);
        _status.Text = "Panoya kopyalandı.";
    }

    private const int WM_SETREDRAW = 0x000B;
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
}
