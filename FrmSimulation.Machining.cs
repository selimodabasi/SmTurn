using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SmTurn;

public sealed partial class FrmSimulation
{
    private CamProject? job;
    private StockModel? blank, live;
    private int appliedBlock;
    private double appliedFraction;

    private readonly Label machineStatus = new()
    {
        Dock = DockStyle.Fill,
        ForeColor = Color.FromArgb(161, 182, 199),
        TextAlign = ContentAlignment.MiddleRight,
        AutoEllipsis = true
    };

    public FrmSimulation(CamProject source, string nc)
        : this(source.Stock.OD, source.Stock.ID, source.Stock.Len)
    {
        ValidateProgram(nc);
        job = source;
        blank = StockModel.From(source.Stock);
        live = blank.Clone();

        BuildMachiningLayout();
        Load(nc);

        if (segs.Count == 0)
            throw new InvalidOperationException("Programda oynatılabilir hareket yok.");

        foreach (var seg in segs)
        {
            if (!seg.Rapid && (seg.OperationIndex < 0 ||
                              seg.OperationIndex >= source.Operations.Count))
                throw new InvalidOperationException(
                    $"Satır {seg.Line + 1}: kesme hareketi operasyona bağlanamadı. " +
                    "GCodeGenerator içindeki SMTURN_OP yorumunu kontrol edin.");

            if (!seg.Rapid && seg.Feed <= 0)
                throw new InvalidOperationException($"Satır {seg.Line + 1}: ilerleme sıfır veya negatif.");
        }

        machineStatus.Text = $"{source.Operations.Count} operasyon   •   " +
                             $"{segs.Count} hareket   •   2B kesit";
        Shown += (_, _) => { Fit(); canvas.Invalidate(); };
    }

    // Eski parser tanımadığı komutu bazen bir önceki G0/G1 gibi işler.
    // Bu doğrulama bu nedenle yüklemeden ÖNCE çalışır.
    private static void ValidateProgram(string nc)
    {
        var rows = nc.Replace("\r", "").Split('\n');
        var word = new Regex(@"([A-Z])\s*([+-]?(?:\d+(?:\.\d*)?|\.\d+))",
                             RegexOptions.IgnoreCase);
        int motion = 0;
        bool hasFeed = false;
        for (int i = 0; i < rows.Length; i++)
        {
            string s = Regex.Replace(rows[i], @"\([^)]*\)", " ").Trim().ToUpperInvariant();
            if (s.Length == 0 || s == "%") continue;

            void Fail(string what) => throw new NotSupportedException(
                $"Satır {i + 1}: {what}\n\n{rows[i]}\n\n" +
                "Bu blok yaklaşık bir hareketle değiştirilmedi. " +
                "Çevrim kullanıyorsanız G-kod penceresinden açık pasoları seçin.");

            var words = word.Matches(s).Cast<Match>().ToArray();
            if (word.Replace(s, "").Trim().Length != 0)
                Fail("Desteklenmeyen NC sözdizimi.");

            bool home = false, hasR = false, axes = false;
            foreach (var w in words)
            {
                char letter = char.ToUpperInvariant(w.Groups[1].Value[0]);
                string raw = w.Groups[2].Value;
                if (raw.StartsWith('+')) Fail("Önünde + bulunan sayılar eski parser ile desteklenmiyor.");
                double v = double.Parse(raw, CultureInfo.InvariantCulture);
                switch (letter)
                {
                    case 'G':
                        if (v is 0 or 1 or 2 or 3) motion = (int)v;
                        else if (v == 28) home = true;
                        else if (v is not (18 or 21 or 40 or 80 or 97 or 98))
                            Fail($"G{v} desteklenmiyor.");
                        break;
                    case 'M':
                        if (v is not (3 or 4 or 5 or 8 or 9 or 30))
                            Fail($"M{v} desteklenmiyor.");
                        break;
                    case 'F':
                        if (v <= 0) Fail("İlerleme pozitif olmalı.");
                        hasFeed = true;
                        break;
                    case 'X': case 'Z': axes = true; break;
                    case 'R': hasR = true; break;
                    case 'N':
                    case 'O':
                    case 'S':
                    case 'T':
                    case 'U':
                    case 'W': break;
                    default: Fail($"{letter} adresi desteklenmiyor."); break;
                }
            }

            bool Zero(char l) => words.Any(w =>
                w.Groups[1].Value.Equals(l.ToString(), StringComparison.OrdinalIgnoreCase) &&
                double.Parse(w.Groups[2].Value, CultureInfo.InvariantCulture) == 0);

            if (home && (!Zero('U') || !Zero('W') || axes))
                Fail("Yalnızca G28 U0 W0 için temsili park hareketi çizilebilir.");
            if (!home && words.Any(w => w.Groups[1].Value is "U" or "W"))
                Fail("Artımsal U/W hareketi desteklenmiyor.");
            if (!home && axes && motion != 0 && !hasFeed)
                Fail("İlk kesme hareketinden önce F değeri bulunamadı.");
            if (!home && axes && motion is 2 or 3 && !hasR)
                Fail("Yalnızca R ile tanımlanan G2/G3 yayları destekleniyor.");
        }
    }

    private void BuildMachiningLayout()
    {
        SuspendLayout();

        // Eski araç çubuğunu ve sağ paneli yeniden kullanmak yerine,
        // olayları bağlanmış kontrolleri yeni bölgelere taşı.
        var old = Controls.Cast<Control>().ToArray();
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Back,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(10),
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));

        var head = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Panel1,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(12, 0, 12, 0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        head.Controls.Add(new Label
        {
            Text = "SMTURN   /   İşleme simülasyonu",
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 13, FontStyle.Bold)
        }, 0, 0);
        head.Controls.Add(machineStatus, 1, 0);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            BackColor = Back,
            FixedPanel = FixedPanel.Panel2,
            SplitterWidth = 6
        };
        split.Panel1.Controls.Add(canvas);

        var side = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Panel1,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(8)
        };
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 218));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        lblInfo.Dock = DockStyle.Fill;
        side.Controls.Add(lblInfo, 0, 0);
        side.Controls.Add(new Label
        {
            Text = "PROGRAM BLOKLARI",
            ForeColor = Accent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        side.Controls.Add(lst, 0, 2);
        split.Panel2.Controls.Add(side);

        var bottom = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Panel1,
            ColumnCount = 1,
            RowCount = 2
        };
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bar.Dock = DockStyle.Fill;
        bottom.Controls.Add(bar, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = false,
            BackColor = Panel1,
            Padding = new Padding(4, 3, 4, 0)
        };
        var sidebar = Btn("NC paneli", Color.FromArgb(57, 76, 94));
        sidebar.Click += (_, _) => split.Panel2Collapsed = !split.Panel2Collapsed;
        buttons.Controls.AddRange(new Control[]
        {
            btnReset, btnPrev, btnPlay, btnNext, Lbl("Hız"), cmbSpeed,
            Lbl("F %"), numOvr, Lbl("G0 mm/dk"), numRapid, chkAll, chkRapid, sidebar
        });
        bottom.Controls.Add(buttons, 0, 1);
        StyleSimulationWorkspace(head, split, side, bottom, buttons, sidebar);


        root.Controls.Add(head, 0, 0);
        root.Controls.Add(split, 0, 1);
        root.Controls.Add(bottom, 0, 2);
        Controls.Add(root);
        root.BringToFront();
        foreach (var c in old)
            if (c.Parent == this) { Controls.Remove(c); c.Dispose(); }

        MinimumSize = new Size(830, 560);
        WindowState = FormWindowState.Maximized;
        Shown += (_, _) =>
        {
            int w = split.ClientSize.Width;
            if (w > 650) split.SplitterDistance = w - 310;
        };
        ResumeLayout(true);
    }

    private CamOperation? OperationOf(SimSeg s) =>
        job != null && s.OperationIndex >= 0 && s.OperationIndex < job.Operations.Count
            ? job.Operations[s.OperationIndex] : null;

    private void SyncMaterial()
    {
        if (blank == null || segs.Count == 0) return;
        double goal = Frac();
        if (live == null || cur < appliedBlock ||
            (cur == appliedBlock && goal < appliedFraction))
        {
            live = blank.Clone();
            appliedBlock = 0;
            appliedFraction = 0;
        }

        while (appliedBlock < cur)
        {
            CutInterval(segs[appliedBlock], appliedFraction, 1);
            appliedBlock++;
            appliedFraction = 0;
        }
        CutInterval(segs[cur], appliedFraction, goal);
        appliedFraction = goal;
    }

    private void CutInterval(SimSeg s, double from, double to)
    {
        var op = OperationOf(s);
        if (s.Rapid || op == null || s.Spin == 0 || to <= from || live == null) return;

        // SimParser'ın yay noktaları eşit açılı; doğrularda zaten iki nokta var.
        int edges = s.Pts.Count - 1;
        if (edges < 1) return;
        int first = Math.Clamp((int)Math.Floor(from * edges), 0, edges - 1);
        int last = Math.Clamp((int)Math.Ceiling(to * edges) - 1, first, edges - 1);
        for (int k = first; k <= last; k++)
        {
            SimPt a = s.Pts[k], b = s.Pts[k + 1];
            SimPt At(double t) => new(a.Z + (b.Z - a.Z) * t, a.R + (b.R - a.R) * t);
            Sweep(op, At(Math.Clamp(from * edges - k, 0, 1)),
                      At(Math.Clamp(to * edges - k, 0, 1)));
        }
    }

    private void Sweep(CamOperation op, SimPt a, SimPt b)
    {
        var m = live!;
        var tool = ToolCatalog.Find(op.ToolCode);
        bool drill = op.Tip == OpTip.Delme;
        // Dişin helisel profili iki yarıçap dizisiyle temsil edilemez.
        if (op.IsThread || op.Tip == OpTip.Kilavuz) return;

        double left = 0, right = 0;
        double drillR = drill ? op.ToolDiameter / 2.0 : 0.0;

        double cone = 0;
        if (drill)
        {
            double halfAngle = Math.Clamp(tool?.PointAngle ?? 118, 10, 179) * Math.PI / 360;
            cone = drillR / Math.Tan(halfAngle);
            right = cone;
        }
        else if (op.IsParting || op.IsGroove)
        {
            left = 0;
            right = tool is not null && tool.Width > 0
                ? tool.Width
                : op.ToolWidth;
        }

        else if (op.IsFacing) right = Math.Max(0, -Math.Min(a.Z, b.Z));

        // En az bir stok hücresinin kapsanması, sabit Z'deki dalışların
        // iki hücre arasına denk gelip kaybolmasını önler.
        double half = m.Step * 0.5;
        double lo = Math.Min(a.Z, b.Z) + left - half;
        double hi = Math.Max(a.Z, b.Z) + right + half;
        if (hi < m.ZMin || lo > m.ZMax) return;
        int i0 = Math.Clamp((int)Math.Floor((lo - m.ZMin) / m.Step), 0, m.Count - 1);
        int i1 = Math.Clamp((int)Math.Floor((hi - m.ZMin) / m.Step), 0, m.Count - 1);

        for (int i = i0; i <= i1; i++)
        {
            double z = m.ZAt(i);
            if (z < lo || z > hi) continue;
            double dz = b.Z - a.Z;
            double t0 = 0, t1 = 1;
            if (Math.Abs(dz) > 1e-12)
            {
                double u = (z - right - half - a.Z) / dz;
                double v = (z - left + half - a.Z) / dz;
                t0 = Math.Max(0, Math.Min(u, v));
                t1 = Math.Min(1, Math.Max(u, v));
                if (t0 > t1) continue;
            }

            if (drill)
            {
                double tipZ = Math.Min(a.Z + dz * t0, a.Z + dz * t1);
                double hole = cone > 1e-9
                    ? drillR * Math.Clamp((z - tipZ) / cone, 0, 1) : drillR;
                m.Inner[i] = Math.Max(m.Inner[i], hole);
                continue;
            }

            double r0 = a.R + (b.R - a.R) * t0, r1 = a.R + (b.R - a.R) * t1;
            double near = r0 * r1 <= 0 ? 0 : Math.Min(Math.Abs(r0), Math.Abs(r1));
            if (op.IsInner) m.Inner[i] = Math.Max(m.Inner[i], Math.Max(Math.Abs(r0), Math.Abs(r1)));
            else m.Outer[i] = Math.Min(m.Outer[i], near);
        }
    }

    private void DrawLiveStock(Graphics g)
    {
        if (live == null) return;
        var m = live;
        using var metal = new SolidBrush(Color.FromArgb(61, 100, 127));
        using var rim = new Pen(Color.FromArgb(136, 198, 219), 1.2f);

        for (int sign = -1; sign <= 1; sign += 2)
        {
            int i = 0;
            while (i < m.Count)
            {
                while (i < m.Count && m.Outer[i] <= m.Inner[i] + 1e-7) i++;
                if (i == m.Count) break;
                int start = i;
                while (i < m.Count && m.Outer[i] > m.Inner[i] + 1e-7) i++;
                int stop = i;
                var poly = new List<PointF>(2 * (stop - start) + 4);
                double zl = m.ZMin + start * m.Step, zr = m.ZMin + stop * m.Step;
                poly.Add(W(zl, sign * m.Outer[start]));
                for (int j = start; j < stop; j++) poly.Add(W(m.ZAt(j), sign * m.Outer[j]));
                poly.Add(W(zr, sign * m.Outer[stop - 1]));
                poly.Add(W(zr, sign * m.Inner[stop - 1]));
                for (int j = stop - 1; j >= start; j--) poly.Add(W(m.ZAt(j), sign * m.Inner[j]));
                poly.Add(W(zl, sign * m.Inner[start]));
                var points = poly.ToArray();
                g.FillPolygon(metal, points);
                g.DrawPolygon(rim, points);
            }
        }
    }

    // Bazı alt takım ayarlarında NC'de X pozitif yazılır.
    // Görüntü tarafını operasyon belirler; NC bilgi panelindeki X değiştirilmez.
    private PointF ToolPoint(SimPt p, CamOperation? op)
    {
        if (op == null || op.IsAxial) return W(p.Z, p.R);
        int side = op.Side < 0 ? -1 : 1;
        return W(p.Z, side * Math.Abs(p.R));
    }

    private void PaintMachining(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var grid = new Pen(Color.FromArgb(31, 42, 53)))
        {
            float step = scale;
            while (step > 0 && step < 35) step *= 5;
            while (step > 150) step /= 2;
            if (step >= 1)
            {
                for (float x = org.X % step; x < canvas.Width; x += step)
                    g.DrawLine(grid, x, 0, x, canvas.Height);
                for (float y = org.Y % step; y < canvas.Height; y += step)
                    g.DrawLine(grid, 0, y, canvas.Width, y);
            }
        }

        SyncMaterial();
        DrawLiveStock(g);
        using (var axis = new Pen(Color.FromArgb(172, 99, 97)) { DashStyle = DashStyle.DashDot })
            g.DrawLine(axis, 0, W(0, 0).Y, canvas.Width, W(0, 0).Y);
        if (segs.Count == 0) return;

        for (int i = 0; i < segs.Count; i++)
        {
            var s = segs[i];
            if (i > cur && !chkAll.Checked || s.Rapid && !chkRapid.Checked) continue;
            var op = OperationOf(s);
            void Draw(List<SimPt> pts, int alpha)
            {
                if (pts.Count < 2) return;
                Color col = s.Rapid ? Color.Salmon : ToolColor(s.Tool);
                using var pen = new Pen(Color.FromArgb(alpha, col), i == cur ? 1.8f : 1f);
                if (s.Rapid) pen.DashStyle = DashStyle.Dash;
                g.DrawLines(pen, pts.Select(p => ToolPoint(p, op)).ToArray());
            }
            if (i != cur) Draw(s.Pts, i < cur ? 165 : 52);
            else
            {
                if (chkAll.Checked) Draw(s.Pts, 52);
                Draw(Partial(s, Frac()), 245);
            }
        }

        var active = segs[cur];
        var operation = OperationOf(active);
        var point = ToolPoint(PosAt(active, Frac()), operation);
        DrawMovingTool(g, point, operation, active.Tool);
    }

    private void DrawMovingTool(Graphics g, PointF p, CamOperation? op, string code)
    {
        if (op is null) return;

        string toolCode = string.IsNullOrWhiteSpace(code)
            ? op.ToolCode ?? ""
            : code;

        var tool = ToolCatalog.Find(toolCode);
        if (tool is null)
        {
            using var pen = new Pen(Color.Salmon, 1.5f);
            g.DrawLine(pen, p.X - 4, p.Y, p.X + 4, p.Y);
            g.DrawLine(pen, p.X, p.Y - 4, p.X, p.Y + 4);
            TextRenderer.DrawText(g, $"{toolCode} • Katalogda yok", Font,
                new Point((int)p.X + 9, (int)p.Y + 5), Color.Salmon);
            return;
        }

        SmTurn.UI.Controls.ToolPreview.DrawAtNcPoint(
            g, tool, p, (float)scale,
            upperSide: op.Side >= 0,
            innerOperation: op.IsInner,
            leftEdgeReference: op.IsParting || op.IsGroove);
    }

}