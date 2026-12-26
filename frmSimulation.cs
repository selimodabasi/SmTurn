using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SmTurn;

public readonly record struct SimPt(double Z, double R);

public sealed class SimSeg
{
    public int Line;
    public bool Rapid;
    public List<SimPt> Pts = new();
    public double Len, Feed, Dur, T0, Spindle;
    public string Tool = "";
    public int Spin;          // 0 durdu, 3 = M03, 4 = M04
    public bool Coolant;
    public int OperationIndex = -1;

}

/// <summary>G-kod metnini hareket bloklarına çevirir (G90, G18, X çap, Z boy).</summary>
public static class SimParser
{
    private static readonly Regex Comment = new(@"\([^)]*\)", RegexOptions.Compiled);
    private static readonly Regex Word = new(@"([A-Za-z])\s*(-?\d+\.?\d*|-?\.\d+)", RegexOptions.Compiled);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static List<SimSeg> Parse(IReadOnlyList<string> lines, SimPt home)
    {
        var res = new List<SimSeg>();
        double z = home.Z, r = home.R, feed = 100, spindle = 0;
        int mode = 0, spin = 0;
        bool cool = false;
        string tool = "";
        int operationIndex = -1;


        for (int i = 0; i < lines.Count; i++)
        {
            var marker = Regex.Match(lines[i], @"\(\s*SMTURN_OP\s*=\s*(\d+)\s*\)",
                        RegexOptions.IgnoreCase);
            if (marker.Success)
                operationIndex = int.Parse(marker.Groups[1].Value, Inv) - 1;

            string text = Comment.Replace(lines[i], " ");
            if (text.TrimStart().StartsWith('%')) continue;

            double? X = null, Z = null, R = null;
            bool g28 = false;
            foreach (Match m in Word.Matches(text))
            {
                char c = char.ToUpperInvariant(m.Groups[1].Value[0]);
                string raw = m.Groups[2].Value;
                if (!double.TryParse(raw, NumberStyles.Float, Inv, out double v)) continue;
                switch (c)
                {
                    case 'G':
                        int gi = (int)Math.Round(v);
                        if (gi is >= 0 and <= 3) mode = gi;
                        else if (gi == 28) g28 = true;
                        break;
                    case 'M':
                        int mi = (int)Math.Round(v);
                        if (mi is 3 or 4) spin = mi;
                        else if (mi == 5) spin = 0;
                        else if (mi == 8) cool = true;
                        else if (mi == 9) cool = false;
                        break;
                    case 'T': tool = "T" + raw; break;
                    case 'F': feed = v; break;
                    case 'S': spindle = v; break;
                    case 'X': X = v; break;
                    case 'Z': Z = v; break;
                    case 'R': R = v; break;
                }
            }

            SimSeg? seg = null;
            if (g28)
            {
                seg = Straight(z, r, home.Z, home.R, true);
                z = home.Z; r = home.R;
            }
            else if (X.HasValue || Z.HasValue)
            {
                double nz = Z ?? z, nr = X.HasValue ? X.Value / 2 : r;
                if (mode >= 2 && R.HasValue) seg = Arc(z, r, nz, nr, R.Value, mode == 3);
                else seg = Straight(z, r, nz, nr, mode == 0);
                z = nz; r = nr;
            }

            if (seg is null || seg.Len < 1e-9) continue;
            seg.Line = i;
            seg.OperationIndex = operationIndex;

            seg.Feed = feed;
            seg.Tool = tool;
            seg.Spindle = spindle;
            seg.Spin = spin;
            seg.Coolant = cool;
            res.Add(seg);
        }
        return res;
    }

    private static SimSeg Straight(double z0, double r0, double z1, double r1, bool rapid)
    {
        var s = new SimSeg { Rapid = rapid };
        s.Pts.Add(new SimPt(z0, r0));
        s.Pts.Add(new SimPt(z1, r1));
        s.Len = Math.Sqrt((z1 - z0) * (z1 - z0) + (r1 - r0) * (r1 - r0));
        return s;
    }

    /// <summary>R'li yay. Düzlem: yatay Z (sağa +), dikey yarıçap (yukarı +). G3 = saat yönü tersi.</summary>
    private static SimSeg Arc(double z0, double r0, double z1, double r1, double R, bool ccw)
    {
        double dz = z1 - z0, dr = r1 - r0, d = Math.Sqrt(dz * dz + dr * dr);
        if (d < 1e-9)
            throw new FormatException("Başlangıcı ve bitişi aynı olan R yayı tek anlamlı değil.");


        if (Math.Abs(R) + 0.0001 < d / 2)
            throw new FormatException($"Geçersiz yay: R={R:0.####}, kiriş={d:0.####} mm.");
        double rad = Math.Max(Math.Abs(R), d / 2);

        double h = Math.Sqrt(Math.Max(0, rad * rad - d * d / 4)) * (R < 0 ? -1 : 1);
        double nz = -dr / d, nr = dz / d;                       // yönün solu
        double sgn = ccw ? 1 : -1;
        double cz = (z0 + z1) / 2 + sgn * nz * h;
        double cr = (r0 + r1) / 2 + sgn * nr * h;

        double a0 = Math.Atan2(r0 - cr, z0 - cz), a1 = Math.Atan2(r1 - cr, z1 - cz);
        double sweep = a1 - a0;
        if (ccw) { while (sweep <= 1e-9) sweep += 2 * Math.PI; }
        else { while (sweep >= -1e-9) sweep -= 2 * Math.PI; }

        int n = Math.Max(8, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 90)));
        var s = new SimSeg { Rapid = false };
        for (int i = 0; i <= n; i++)
        {
            double a = a0 + sweep * i / n;
            s.Pts.Add(new SimPt(cz + rad * Math.Cos(a), cr + rad * Math.Sin(a)));
        }
        s.Pts[0] = new SimPt(z0, r0);
        s.Pts[^1] = new SimPt(z1, r1);
        s.Len = Math.Abs(sweep) * rad;
        return s;
    }
}

public sealed class SimBufferedPanel : Panel
{
    public SimBufferedPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
}

/// <summary>Takım yolu simülasyonu: G-koddaki ilerleme hızlarıyla, duraklat / hızlandır / blok blok.</summary>
public sealed partial class FrmSimulation : Form
{
    // ---- renkler ----
    private static readonly Color Back = Color.FromArgb(18, 23, 30);
    private static readonly Color Panel1 = Color.FromArgb(28, 34, 44);
    private static readonly Color Text1 = Color.FromArgb(220, 226, 235);
    private static readonly Color Dim = Color.FromArgb(140, 150, 165);
    private static readonly Color Accent = Color.FromArgb(0, 160, 240);
    private static readonly Color[] ToolColors =
    {
        Color.FromArgb(80, 220, 120), Color.FromArgb(255, 170, 60), Color.FromArgb(90, 170, 255),
        Color.FromArgb(230, 110, 220), Color.FromArgb(240, 220, 90), Color.FromArgb(120, 230, 230)
    };
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---- veri ----
    private readonly double od, id, len;
    private string[] lines = Array.Empty<string>();
    private List<SimSeg> segs = new();
    private readonly List<string> toolOrder = new();
    private double total, simT, rapidRate = 8000;
    private int cur;
    private bool playing, userView, updating;
    private double zMin, zMax, rMax;
    private float scale = 5f;
    private PointF org;
    private Point lastMouse;
    private bool panning;

    private readonly System.Windows.Forms.Timer tmr = new() { Interval = 15 };
    private long lastTick;

    // ---- kontroller ----
    private readonly SimBufferedPanel canvas = new() { Dock = DockStyle.Fill, BackColor = Back };
    private readonly Button btnPlay = Btn("▶  Oynat", Accent);
    private readonly Button btnReset = Btn("■  Başa Al", Color.FromArgb(70, 76, 90));
    private readonly Button btnPrev = Btn("⏮ Blok", Color.FromArgb(70, 76, 90));
    private readonly Button btnNext = Btn("Blok ⏭", Color.FromArgb(70, 76, 90));
    private readonly Button btnPaste = Btn("Panodan Yükle", Color.FromArgb(70, 76, 90));
    private readonly Button btnOpen = Btn("Dosya Aç…", Color.FromArgb(70, 76, 90));
    private readonly ComboBox cmbSpeed = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
    private readonly NumericUpDown numOvr = new() { Minimum = 10, Maximum = 200, Increment = 10, Value = 100, Width = 60 };
    private readonly NumericUpDown numRapid = new() { Minimum = 500, Maximum = 60000, Increment = 500, Value = 8000, Width = 75 };
    private readonly CheckBox chkAll = new() { Text = "Tüm yollar", Checked = true, ForeColor = Text1, AutoSize = true };
    private readonly CheckBox chkRapid = new() { Text = "Hızlı hareketler", Checked = true, ForeColor = Text1, AutoSize = true };
    private readonly TrackBar bar = new() { Dock = DockStyle.Bottom, Minimum = 0, Maximum = 1000, TickStyle = TickStyle.None, Height = 30 };
    private readonly ListBox lst = new()
    {
        Dock = DockStyle.Fill,
        BackColor = Panel1,
        ForeColor = Text1,
        BorderStyle = BorderStyle.None,
        Font = new Font("Consolas", 9f),
        IntegralHeight = false
    };
    private readonly Label lblInfo = new()
    {
        Dock = DockStyle.Top,
        Height = 190,
        ForeColor = Text1,
        BackColor = Panel1,
        Font = new Font("Segoe UI", 11f, FontStyle.Bold),
        Padding = new Padding(12, 8, 8, 8)
    };

    private static Button Btn(string t, Color back) => new()
    {
        Text = t,
        AutoSize = true,
        MinimumSize = new Size(90, 32),
        FlatStyle = FlatStyle.Flat,
        BackColor = back,
        ForeColor = Color.White,
        Margin = new Padding(4),
        Cursor = Cursors.Hand,
        FlatAppearance = { BorderSize = 0 }
    };

    public FrmSimulation(double stockOD, double stockID, double stockLen, string? gcode = null)
    {
        od = stockOD; id = stockID; len = stockLen;
        Text = "SmTurn  •  Takım Yolu Simülasyonu";
        Size = new Size(1280, 780);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        KeyPreview = true;
        DoubleBuffered = true;

        // --- üst araç çubuğu ---
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, BackColor = Panel1, Padding = new Padding(6, 6, 6, 0), WrapContents = false };
        top.Controls.AddRange(new Control[]
        {
            btnPlay, btnReset, btnPrev, btnNext,
            Lbl("Hız:"), cmbSpeed, Lbl("İlerleme %:"), numOvr, Lbl("Hızlı (mm/dk):"), numRapid,
            chkAll, chkRapid, btnPaste, btnOpen
        });
        foreach (var s in new[] { "0.5x", "1x", "2x", "5x", "10x", "25x", "50x", "100x" }) cmbSpeed.Items.Add(s);
        cmbSpeed.SelectedIndex = 1;

        // --- sağ panel ---
        var right = new System.Windows.Forms.Panel { Dock = DockStyle.Right, Width = 340, BackColor = Panel1 };
        right.Controls.Add(lst);
        right.Controls.Add(lblInfo);

        Controls.Add(canvas);
        Controls.Add(right);
        Controls.Add(bar);
        Controls.Add(top);
        canvas.BringToFront();

        // --- olaylar ---
        btnPlay.Click += (_, _) => TogglePlay();
        btnReset.Click += (_, _) => { Pause(); SetTime(0); };
        btnNext.Click += (_, _) => StepBlock(1);
        btnPrev.Click += (_, _) => StepBlock(-1);
        btnPaste.Click += (_, _) =>
        {
            if (Clipboard.ContainsText()) Load(Clipboard.GetText());
            else MessageBox.Show(this, "Panoda metin yok. G-Kod penceresinden kopyalayın.", "Simülasyon");
        };
        btnOpen.Click += (_, _) =>
        {
            using var d = new OpenFileDialog { Filter = "G-Kod|*.nc;*.txt;*.tap;*.cnc;*.mpf|Tümü|*.*" };
            if (d.ShowDialog(this) == DialogResult.OK) Load(File.ReadAllText(d.FileName));
        };
        numRapid.ValueChanged += (_, _) => { rapidRate = (double)numRapid.Value; double f = total > 0 ? simT / total : 0; Retime(); SetTime(f * total); };
        chkAll.CheckedChanged += (_, _) => canvas.Invalidate();
        chkRapid.CheckedChanged += (_, _) => canvas.Invalidate();
        bar.Scroll += (_, _) => { if (!updating) SetTime(bar.Value / 1000.0 * total); };
        lst.SelectedIndexChanged += (_, _) => { };
        tmr.Tick += (_, _) => Tick();
        canvas.Paint += PaintMachining;

        canvas.Resize += (_, _) => { if (!userView) Fit(); canvas.Invalidate(); };
        canvas.MouseWheel += Canvas_Wheel;
        canvas.MouseDown += (_, e) => { panning = true; lastMouse = e.Location; canvas.Focus(); };
        canvas.MouseUp += (_, _) => panning = false;
        canvas.MouseMove += (_, e) =>
        {
            if (!panning) return;
            org = new PointF(org.X + e.X - lastMouse.X, org.Y + e.Y - lastMouse.Y);
            lastMouse = e.Location; userView = true; canvas.Invalidate();
        };
        canvas.MouseDoubleClick += (_, _) => { userView = false; Fit(); canvas.Invalidate(); };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Space) { TogglePlay(); e.Handled = true; }
            else if (e.KeyCode == Keys.Right) StepBlock(1);
            else if (e.KeyCode == Keys.Left) StepBlock(-1);
        };
        FormClosed += (_, _) => { tmr.Dispose(); };

        if (!string.IsNullOrWhiteSpace(gcode)) Load(gcode!);
        else UpdateInfo();
    }

    private static Label Lbl(string t) => new()
    {
        Text = t,
        AutoSize = true,
        ForeColor = Dim,
        Margin = new Padding(8, 10, 2, 0)
    };

    // ================================================================
    //  YÜKLEME
    // ================================================================
    public new void Load(string gcode)
    {
        Pause();
        lines = gcode.Replace("\r", "").Split('\n');
        var home = new SimPt(30, od / 2 + 20);
        segs = SimParser.Parse(lines, home);
        toolOrder.Clear();
        foreach (var s in segs) if (!toolOrder.Contains(s.Tool)) toolOrder.Add(s.Tool);

        lst.BeginUpdate();
        lst.Items.Clear();
        for (int i = 0; i < lines.Length; i++) lst.Items.Add($"{i + 1,4}  {lines[i]}");
        lst.EndUpdate();

        zMin = -len; zMax = 0; rMax = od / 2;
        foreach (var s in segs)
            foreach (var p in s.Pts)
            {
                zMin = Math.Min(zMin, p.Z); zMax = Math.Max(zMax, p.Z); rMax = Math.Max(rMax, p.R);
            }

        rapidRate = (double)numRapid.Value;
        Retime();
        userView = false;
        Fit();
        SetTime(0);
    }

    private void Retime()
    {
        double t = 0;
        foreach (var s in segs)
        {
            double rate = s.Rapid ? rapidRate : (s.Feed > 0 ? s.Feed : 100);
            s.Dur = s.Len / rate * 60.0;
            s.T0 = t;
            t += s.Dur;
        }
        total = t;
    }

    // ================================================================
    //  OYNATMA
    // ================================================================
    private void TogglePlay() { if (playing) Pause(); else Play(); }

    private void Play()
    {
        if (segs.Count == 0) return;
        if (simT >= total - 1e-6) SetTime(0);
        playing = true;
        btnPlay.Text = "⏸  Duraklat";
        lastTick = Stopwatch.GetTimestamp();
        tmr.Start();
    }

    private void Pause()
    {
        playing = false;
        tmr.Stop();
        btnPlay.Text = "▶  Oynat";
    }

    private double SpeedMul() =>
        double.Parse(((string)cmbSpeed.SelectedItem!).TrimEnd('x'), Inv);

    private void Tick()
    {
        long now = Stopwatch.GetTimestamp();
        double dt = (now - lastTick) / (double)Stopwatch.Frequency;
        lastTick = now;
        double k = SpeedMul();
        if (segs.Count > 0 && !segs[cur].Rapid) k *= (double)numOvr.Value / 100.0;
        SetTime(simT + dt * k);
        if (simT >= total - 1e-9) Pause();
    }

    private void SetTime(double t)
    {
        simT = Math.Clamp(t, 0, total);
        cur = 0;
        for (int i = 0; i < segs.Count; i++)
        {
            if (simT >= segs[i].T0) cur = i; else break;
        }
        updating = true;
        bar.Value = total > 0 ? (int)Math.Clamp(simT / total * 1000, 0, 1000) : 0;
        updating = false;
        UpdateInfo();
        canvas.Invalidate();
    }

    private void StepBlock(int dir)
    {
        if (segs.Count == 0) return;
        Pause();
        if (dir > 0) SetTime(segs[cur].T0 + segs[cur].Dur + 1e-6);
        else SetTime(simT - segs[cur].T0 > 0.02 ? segs[cur].T0 : segs[Math.Max(0, cur - 1)].T0);
    }

    private double Frac()
    {
        if (segs.Count == 0) return 0;
        var s = segs[cur];
        return s.Dur > 1e-12 ? Math.Clamp((simT - s.T0) / s.Dur, 0, 1) : 1;
    }

    // ================================================================
    //  BİLGİ PANELİ
    // ================================================================
    private void UpdateInfo()
    {
        if (segs.Count == 0)
        {
            lblInfo.Text = "G-kod yüklenmedi.\n\nG-Kod penceresinden kopyalayıp\n\"Panodan Yükle\"ye basın.";
            return;
        }
        var s = segs[cur];
        var p = PosAt(s, Frac());
        lblInfo.Text =
            $"Satır   : {s.Line + 1}\n" +
            $"Takım   : {s.Tool}\n" +
            $"Devir   : {(s.Spin == 0 ? "DURUK" : $"S{s.Spindle:0}  M0{s.Spin}")}\n" +
            $"Hareket : {(s.Rapid ? "HIZLI" : $"KESME  F{s.Feed:0.###}")}\n" +
            $"X (Ø)   : {p.R * 2:0.000}\n" +
            $"Z       : {p.Z:0.000}\n" +
            $"Soğutma : {(s.Coolant ? "AÇIK" : "kapalı")}\n" +
            $"Süre    : {Fmt(simT)} / {Fmt(total)}";
        lblInfo.ForeColor = s.Rapid ? Color.FromArgb(255, 110, 110) : Color.FromArgb(110, 230, 140);

        if (s.Line >= 0 && s.Line < lst.Items.Count && lst.SelectedIndex != s.Line) lst.SelectedIndex = s.Line;
    }

    private static string Fmt(double sec) =>
        $"{(int)(sec / 60):00}:{sec % 60:00.0}";

    // ================================================================
    //  GEOMETRİ
    // ================================================================
    private static SimPt PosAt(SimSeg s, double f)
    {
        double target = f * s.Len;
        for (int i = 1; i < s.Pts.Count; i++)
        {
            double dz = s.Pts[i].Z - s.Pts[i - 1].Z, dr = s.Pts[i].R - s.Pts[i - 1].R;
            double d = Math.Sqrt(dz * dz + dr * dr);
            if (target <= d || i == s.Pts.Count - 1)
            {
                double k = d > 1e-12 ? Math.Clamp(target / d, 0, 1) : 1;
                return new SimPt(s.Pts[i - 1].Z + dz * k, s.Pts[i - 1].R + dr * k);
            }
            target -= d;
        }
        return s.Pts[^1];
    }

    private static List<SimPt> Partial(SimSeg s, double f)
    {
        var l = new List<SimPt> { s.Pts[0] };
        double target = f * s.Len;
        for (int i = 1; i < s.Pts.Count; i++)
        {
            double dz = s.Pts[i].Z - s.Pts[i - 1].Z, dr = s.Pts[i].R - s.Pts[i - 1].R;
            double d = Math.Sqrt(dz * dz + dr * dr);
            if (target >= d) { l.Add(s.Pts[i]); target -= d; continue; }
            double k = d > 1e-12 ? target / d : 0;
            l.Add(new SimPt(s.Pts[i - 1].Z + dz * k, s.Pts[i - 1].R + dr * k));
            break;
        }
        return l;
    }

    // ================================================================
    //  GÖRÜNÜM
    // ================================================================
    private PointF W(double z, double r) =>
        new((float)(org.X + z * scale), (float)(org.Y - r * scale));

    private void Fit()
    {
        double zMn = Math.Min(zMin, -len) - 5, zMx = Math.Max(zMax, 0) + 5, rMx = Math.Max(rMax, od / 2) + 5;
        float w = Math.Max(50, canvas.ClientSize.Width), h = Math.Max(50, canvas.ClientSize.Height);
        scale = (float)Math.Min(w * 0.92 / (zMx - zMn), h * 0.9 / (2 * rMx));
        org = new PointF((float)(w / 2 - (zMn + zMx) / 2 * scale), h / 2f);
    }

    private void Canvas_Wheel(object? s, MouseEventArgs e)
    {
        double z = (e.X - org.X) / scale, r = (org.Y - e.Y) / scale;
        float f = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        scale = Math.Clamp(scale * f, 0.2f, 3000f);
        org = new PointF((float)(e.X - z * scale), (float)(e.Y + r * scale));
        userView = true;
        canvas.Invalidate();
    }

    private Color ToolColor(string tool)
    {
        int i = toolOrder.IndexOf(tool);
        return ToolColors[(i < 0 ? 0 : i) % ToolColors.Length];
    }

    private void Canvas_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Back);

        // eksen
        var o = W(0, 0);
        using (var ax = new Pen(Color.FromArgb(200, 70, 70), 1f) { DashPattern = new[] { 10f, 4f, 2f, 4f } })
            g.DrawLine(ax, 0, o.Y, canvas.Width, o.Y);
        using (var pz = new Pen(Color.FromArgb(70, Dim), 1f) { DashStyle = DashStyle.Dot })
            g.DrawLine(pz, o.X, 0, o.X, canvas.Height);

        // ham parça kesiti
        using (var fill = new SolidBrush(Color.FromArgb(55, 0, 122, 204)))
        using (var edge = new Pen(Color.FromArgb(0, 140, 230), 1.4f))
            foreach (int sg in new[] { 1, -1 })
            {
                var a = W(-len, sg * od / 2);
                var b = W(0, sg * id / 2);
                var rect = RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
                g.FillRectangle(fill, rect);
                g.DrawRectangle(edge, rect.X, rect.Y, rect.Width, rect.Height);
            }

        if (segs.Count == 0) return;

        // takım yolları
        using var rapidPen = new Pen(Color.FromArgb(150, 220, 80, 80), 1f) { DashStyle = DashStyle.Dash };
        for (int i = 0; i < segs.Count; i++)
        {
            var s = segs[i];
            bool done = i < cur, now = i == cur;
            if (!done && !now && !chkAll.Checked) continue;
            if (s.Rapid && !chkRapid.Checked) continue;

            var pts = now ? Partial(s, Frac()) : s.Pts;
            if (pts.Count < 2) continue;
            var arr = pts.Select(p => W(p.Z, p.R)).ToArray();

            if (s.Rapid)
            {
                g.DrawLines(rapidPen, arr);
            }
            else
            {
                var col = ToolColor(s.Tool);
                int alpha = done ? 230 : now ? 255 : 55;
                using var pen = new Pen(Color.FromArgb(alpha, col), now ? 2.4f : 1.4f);
                g.DrawLines(pen, arr);
            }
        }

        // takım
        var cs = segs[cur];
        var pos = PosAt(cs, Frac());
        var P = W(pos.Z, pos.R);
        var tc = cs.Rapid ? Color.FromArgb(255, 110, 110) : Color.FromArgb(255, 205, 60);

        using (var shank = new SolidBrush(Color.FromArgb(120, 128, 142)))
            g.FillRectangle(shank, P.X + 16, P.Y - 7, 150, 14);
        using (var ins = new SolidBrush(tc))
        using (var insEdge = new Pen(Color.FromArgb(140, 100, 20), 1.2f))
        {
            var tri = new[] { P, new PointF(P.X + 18, P.Y - 10), new PointF(P.X + 18, P.Y + 10) };
            g.FillPolygon(ins, tri);
            g.DrawPolygon(insEdge, tri);
        }
        using (var cp = new Pen(tc, 1f))
        {
            g.DrawEllipse(cp, P.X - 5, P.Y - 5, 10, 10);
            g.DrawLine(cp, P.X - 9, P.Y, P.X + 9, P.Y);
            g.DrawLine(cp, P.X, P.Y - 9, P.X, P.Y + 9);
        }
        using var f = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var tb = new SolidBrush(Text1);
        g.DrawString(cs.Tool, f, tb, P.X + 22, P.Y - 28);

        // takım rengi göstergesi
        float ly = 10;
        foreach (var t in toolOrder)
        {
            using var br = new SolidBrush(ToolColor(t));
            g.FillRectangle(br, 12, ly + 3, 14, 4);
            g.DrawString(t, f, tb, 30, ly - 3);
            ly += 18;
        }
    }
}