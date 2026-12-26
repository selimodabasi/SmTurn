using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace SmTurn;

/// <summary>
/// Animasyonlu açılış ekranı. Kendi kendine kapanır; tıklama veya Esc/Enter/Boşluk ile atlanabilir.
/// Kullanım: using (var s = new FrmSplash()) s.ShowDialog();
/// </summary>
public sealed class FrmSplash : Form
{
    // ---------------- Zamanlama (ms) ----------------
    private const double FadeInMs = 450;
    private const double RunMs = 2600;     // ilerleme çubuğunun dolma süresi
    private const double FadeOutMs = 400;

    // ---------------- Mantıksal boyutlar (96 DPI) ----------------
    private const float W = 680f, H = 392f;
    private const float X0 = 110f, X1 = 610f, L = X1 - X0;   // parça başı / sonu
    private const float CY = 236f, R0 = 38f;                 // eksen ve ham yarıçap

    // ---------------- Renkler ----------------
    private static readonly Color BgTop = Color.FromArgb(34, 37, 43);
    private static readonly Color BgBottom = Color.FromArgb(22, 24, 28);
    private static readonly Color Accent = Color.FromArgb(240, 168, 104);
    private static readonly Color TextMain = Color.FromArgb(236, 238, 241);
    private static readonly Color TextDim = Color.FromArgb(140, 146, 156);
    private static readonly Color TextFaint = Color.FromArgb(95, 100, 110);

    private static readonly (double At, string Text)[] Steps =
    {
        (0.00, "Başlatılıyor..."),
        (0.16, "Makine ayarları okunuyor..."),
        (0.34, "Post tanımları yükleniyor..."),
        (0.52, "Takım kütüphanesi hazırlanıyor..."),
        (0.72, "Simülasyon motoru hazırlanıyor..."),
        (0.97, "Hazır"),
    };

    private static readonly StringFormat Typo = (StringFormat)StringFormat.GenericTypographic.Clone();

    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly Stopwatch clock = new();
    private readonly List<Chip> chips = new();
    private readonly Random rnd = new();

    private readonly Font fLogo = new("Segoe UI", 46f, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font fSub = new("Segoe UI", 12.5f, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font fStatus = new("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font fFooter = new("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);

    private readonly float scale;
    private readonly string version;
    private double lastMs;
    private double closingAt = -1;
    private double fadeFrom = 1;
    private bool dwmRounded;

    private sealed class Chip { public float X, Y, Vx, Vy, Life, Max, Size; }

    public FrmSplash()
    {
        scale = DeviceDpi / 96f;
        version = VersionText();

        Text = "SmTurn";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size((int)Math.Round(W * scale), (int)Math.Round(H * scale));
        BackColor = BgBottom;
        Opacity = 0;

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        timer.Tick += Tick;
    }

    // ---------------- Pencere ----------------
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x00020000;   // CS_DROPSHADOW
            return cp;
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int round = 2;                                                   // DWMWCP_ROUND
            dwmRounded = DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)) == 0;
            int border = ColorTranslator.ToWin32(Color.FromArgb(62, 66, 74));
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));     // DWMWA_BORDER_COLOR
        }
        catch { dwmRounded = false; }                                        // Windows 10 ve öncesi
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        clock.Start();
        timer.Start();
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); BeginClose(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Escape or Keys.Enter or Keys.Space) BeginClose();
    }

    private void BeginClose()
    {
        if (closingAt >= 0) return;
        closingAt = clock.Elapsed.TotalMilliseconds;
        fadeFrom = Opacity;
    }

    // ---------------- Zamanlayıcı ----------------
    private void Tick(object? sender, EventArgs e)
    {
        double ms = clock.Elapsed.TotalMilliseconds;
        float dt = (float)Math.Min(0.05, (ms - lastMs) / 1000.0);
        lastMs = ms;

        if (closingAt < 0)
        {
            Opacity = Math.Min(0.99, Ease(Math.Clamp(ms / FadeInMs, 0, 1)));
            if (ms >= FadeInMs + RunMs) BeginClose();
        }
        else
        {
            double k = (ms - closingAt) / FadeOutMs;
            if (k >= 1) { timer.Stop(); Close(); return; }
            Opacity = Math.Max(0, fadeFrom * (1 - Ease(k)));
        }

        UpdateChips(dt, Progress(ms));
        Invalidate();
    }

    private static double Progress(double ms) => Math.Clamp((ms - 200) / RunMs, 0, 1);

    private void UpdateChips(float dt, double p)
    {
        var t = ToolState(p);
        if (t.Cutting && chips.Count < 140)
        {
            for (int i = 0; i < 2; i++)
            {
                float life = 0.45f + (float)rnd.NextDouble() * 0.45f;
                chips.Add(new Chip
                {
                    X = t.X + 2,
                    Y = t.Y - 2,
                    Vx = 40 + (float)rnd.NextDouble() * 150,
                    Vy = -(70 + (float)rnd.NextDouble() * 190),
                    Life = life,
                    Max = life,
                    Size = 1.4f + (float)rnd.NextDouble() * 1.8f
                });
            }
        }

        foreach (var c in chips)
        {
            c.Life -= dt;
            c.Vy += 520 * dt;
            c.X += c.Vx * dt;
            c.Y += c.Vy * dt;
        }
        chips.RemoveAll(c => c.Life <= 0);
    }

    // ---------------- Çizim ----------------
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale, scale);

        double ms = clock.Elapsed.TotalMilliseconds;
        double p = Progress(ms);

        DrawBackground(g);
        DrawLogo(g, ms);
        DrawLathe(g, ms, p);
        DrawStatus(g, p);

        if (!dwmRounded)
            using (var pen = new Pen(Color.FromArgb(62, 66, 74)))
                g.DrawRectangle(pen, 0, 0, W - 1, H - 1);
    }

    private static void DrawBackground(Graphics g)
    {
        var r = new RectangleF(0, 0, W, H);
        using (var br = new LinearGradientBrush(r, BgTop, BgBottom, 90f))
            g.FillRectangle(br, r);

        // ince CAM ızgarası
        using (var pen = new Pen(Color.FromArgb(9, 255, 255, 255)))
        {
            for (float x = 0; x < W; x += 24) g.DrawLine(pen, x, 0, x, H);
            for (float y = 0; y < H; y += 24) g.DrawLine(pen, 0, y, W, y);
        }

        // parçanın arkasında yumuşak ışık
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(W * 0.6f - 290, CY - 125, 580, 250);
            using var pg = new PathGradientBrush(gp)
            {
                CenterColor = Color.FromArgb(34, Accent),
                SurroundColors = new[] { Color.FromArgb(0, Accent) }
            };
            g.FillPath(pg, gp);
        }

        // üst vurgu çizgisi
        using (var br = new LinearGradientBrush(new RectangleF(-1, 0, W + 2, 3), Accent, Color.FromArgb(0, Accent), 0f))
            g.FillRectangle(br, 0, 0, W, 3);
    }

    private void DrawLogo(Graphics g, double ms)
    {
        float a = (float)Ease(Math.Clamp(ms / 700, 0, 1));
        float dy = (1 - a) * 14;
        int alpha = (int)(255 * a);

        float x = 44, y = 30 + dy;
        using (var b1 = new SolidBrush(Color.FromArgb(alpha, TextMain)))
        using (var b2 = new SolidBrush(Color.FromArgb(alpha, Accent)))
        {
            g.DrawString("Sm", fLogo, b1, x, y, Typo);
            float w1 = g.MeasureString("Sm", fLogo, PointF.Empty, Typo).Width;
            g.DrawString("Turn", fLogo, b2, x + w1 + 1, y, Typo);
        }

        // büyüyen alt çizgi
        float u = (float)Ease(Math.Clamp((ms - 250) / 600, 0, 1));
        if (u > 0)
            using (var b = new SolidBrush(Accent))
            using (var gp = RoundRect(new RectangleF(46, 94, Math.Max(3, 64 * u), 3), 1.5f))
                g.FillPath(b, gp);

        // alt başlık
        float s = (float)Ease(Math.Clamp((ms - 300) / 700, 0, 1));
        using (var b = new SolidBrush(Color.FromArgb((int)(255 * s), TextDim)))
            DrawSpaced(g, "CNC TORNA CAM YAZILIMI", fSub, b, 46, 106 + (1 - s) * 8, 1.6f);
    }

    private void DrawLathe(Graphics g, double ms, double p)
    {
        float phase = (float)(ms / 1000.0 * Math.PI * 2 * 1.6);   // iş mili dönüşü
        var t = ToolState(p);

        DrawChuck(g, phase);
        DrawStock(g, phase, t.CutX);
        DrawJaws(g);

        // eksen çizgisi
        using (var pen = new Pen(Color.FromArgb(85, Accent), 1f) { DashPattern = new[] { 14f, 4f, 2f, 4f } })
            g.DrawLine(pen, 28, CY, W - 28, CY);

        DrawTool(g, t.X, t.Y, t.Cutting, ms);

        foreach (var c in chips)
        {
            int al = (int)(230 * Math.Clamp(c.Life / c.Max, 0, 1));
            using var b = new SolidBrush(Color.FromArgb(al, 255, 200, 140));
            g.FillEllipse(b, c.X - c.Size / 2, c.Y - c.Size / 2, c.Size, c.Size);
        }
    }

    private static void DrawChuck(Graphics g, float phase)
    {
        var body = new RectangleF(40, CY - 74, 70, 148);
        using (var gp = RoundRect(body, 8))
        using (var br = new LinearGradientBrush(body, Color.Black, Color.Black, 90f))
        {
            br.InterpolationColors = new ColorBlend
            {
                Colors = new[] { Color.FromArgb(50, 54, 61), Color.FromArgb(92, 98, 108), Color.FromArgb(62, 66, 74), Color.FromArgb(34, 37, 42) },
                Positions = new[] { 0f, 0.3f, 0.62f, 1f }
            };
            g.FillPath(br, gp);
        }

        // dönen cıvata başları
        for (int k = 0; k < 3; k++)
        {
            double ang = phase + k * Math.PI * 2 / 3;
            double s = Math.Sin(ang);
            if (s <= 0) continue;
            float y = CY - 56f * (float)Math.Cos(ang);
            using var b = new SolidBrush(Color.FromArgb((int)(170 * s), 150, 156, 166));
            g.FillEllipse(b, 68, y - 4, 8, 8);
        }

        using (var pen = new Pen(Color.FromArgb(105, 110, 120)))
            g.DrawLine(pen, X0, CY - 70, X0, CY + 70);
    }

    private void DrawStock(Graphics g, float phase, float cutX)
    {
        using var path = StockPath(cutX);
        var bounds = new RectangleF(X0, CY - R0 - 1, L, R0 * 2 + 2);

        using (var br = new LinearGradientBrush(bounds, Color.Black, Color.Black, 90f))
        {
            br.InterpolationColors = new ColorBlend
            {
                Colors = new[] { Color.FromArgb(64, 68, 76), Color.FromArgb(198, 204, 212), Color.FromArgb(128, 134, 143), Color.FromArgb(46, 50, 57) },
                Positions = new[] { 0f, 0.3f, 0.62f, 1f }
            };
            g.FillPath(br, path);
        }

        var st = g.Save();
        g.SetClip(path);

        // ham (işlenmemiş) bölge: mat
        if (cutX > X0)
            using (var raw = new SolidBrush(Color.FromArgb(120, 52, 46, 40)))
                g.FillRectangle(raw, X0, CY - R0 - 1, Math.Min(cutX, X1) - X0, R0 * 2 + 2);

        // dönme izlenimi veren kayan çizgiler
        for (int k = 0; k < 10; k++)
        {
            double ang = phase + k * Math.PI * 2 / 10;
            double s = Math.Sin(ang);
            if (s <= 0) continue;
            float y = CY - R0 * (float)Math.Cos(ang);
            using var pen = new Pen(Color.FromArgb((int)(28 * s), 255, 255, 255), 1f);
            g.DrawLine(pen, X0, y, X1, y);
        }
        g.Restore(st);

        using (var pen = new Pen(Color.FromArgb(110, 18, 20, 24), 1f))
            g.DrawPath(pen, path);
    }

    private static void DrawJaws(Graphics g)
    {
        using var b = new SolidBrush(Color.FromArgb(84, 90, 100));
        using var pen = new Pen(Color.FromArgb(120, 20, 22, 26));
        foreach (var r in new[] { new RectangleF(102, CY - R0 - 18, 26, 18), new RectangleF(102, CY + R0, 26, 18) })
        {
            using var gp = RoundRect(r, 3);
            g.FillPath(b, gp);
            g.DrawPath(pen, gp);
        }
    }

    private static void DrawTool(Graphics g, float tx, float ty, bool cutting, double ms)
    {
        if (cutting)
        {
            float gr = 16 + (float)Math.Sin(ms / 40.0) * 2;
            using var gp = new GraphicsPath();
            gp.AddEllipse(tx - gr, ty - gr, gr * 2, gr * 2);
            using var pg = new PathGradientBrush(gp)
            {
                CenterColor = Color.FromArgb(150, 255, 205, 150),
                SurroundColors = new[] { Color.FromArgb(0, Accent) }
            };
            g.FillPath(pg, gp);
        }

        // kater
        var hold = new RectangleF(tx + 14, ty - 84, 26, 64);
        using (var gp = RoundRect(hold, 3))
        using (var br = new LinearGradientBrush(hold, Color.FromArgb(108, 114, 124), Color.FromArgb(58, 62, 70), 0f))
            g.FillPath(br, gp);

        // uç (eşkenar dörtgen kesici uç)
        PointF[] ins =
        {
            new(tx, ty), new(tx + 12, ty - 20), new(tx + 38, ty - 24), new(tx + 26, ty - 3)
        };
        using (var br = new LinearGradientBrush(new RectangleF(tx, ty - 24, 38, 24), Color.FromArgb(255, 218, 170), Accent, 45f))
            g.FillPolygon(br, ins);
        using (var pen = new Pen(Color.FromArgb(160, 95, 58, 28), 1f))
            g.DrawPolygon(pen, ins);
        using (var b = new SolidBrush(Color.FromArgb(80, 52, 30)))
            g.FillEllipse(b, tx + 16, ty - 16, 6, 6);
    }

    private void DrawStatus(Graphics g, double p)
    {
        string text = Steps[0].Text;
        foreach (var s in Steps) if (p >= s.At) text = s.Text;

        const float y = 322;
        using (var dim = new SolidBrush(TextDim))
            g.DrawString(text, fStatus, dim, 44, y, Typo);

        string pct = "%" + (int)Math.Round(p * 100);
        float pw = g.MeasureString(pct, fStatus, PointF.Empty, Typo).Width;
        using (var main = new SolidBrush(TextMain))
            g.DrawString(pct, fStatus, main, W - 44 - pw, y, Typo);

        // ilerleme çubuğu
        var track = new RectangleF(44, 346, W - 88, 4);
        using (var gp = RoundRect(track, 2))
        using (var b = new SolidBrush(Color.FromArgb(50, 54, 62)))
            g.FillPath(b, gp);

        float fw = Math.Max(4, track.Width * (float)p);
        using (var gp = RoundRect(new RectangleF(track.X, track.Y, fw, track.Height), 2))
        using (var b = new LinearGradientBrush(new RectangleF(track.X - 1, track.Y, track.Width + 2, 4),
                                               Color.FromArgb(205, 122, 66), Accent, 0f))
            g.FillPath(b, gp);

        // çubuk ucunda parıltı
        using (var gp = new GraphicsPath())
        {
            float ex = track.X + fw;
            gp.AddEllipse(ex - 12, track.Y - 10, 24, 24);
            using var pg = new PathGradientBrush(gp)
            {
                CenterColor = Color.FromArgb(140, 255, 210, 160),
                SurroundColors = new[] { Color.FromArgb(0, Accent) }
            };
            g.FillPath(pg, gp);
        }

        // alt bilgi
        using (var faint = new SolidBrush(TextFaint))
        {
            g.DrawString($"© {DateTime.Now.Year} SmTurn", fFooter, faint, 44, 364, Typo);
            float vw = g.MeasureString(version, fFooter, PointF.Empty, Typo).Width;
            g.DrawString(version, fFooter, faint, W - 44 - vw, 364, Typo);
        }
    }

    // ---------------- Geometri ----------------
    /// <summary>Bitmiş profil yarıçapı. u: 0 = ayna tarafı, 1 = serbest uç.</summary>
    private static float ProfileR(float u)
    {
        if (u >= 0.92f) return Lerp(26, 20, (u - 0.92f) / 0.08f);   // pah
        if (u >= 0.62f) return 26;
        if (u >= 0.55f) return Lerp(32, 26, (u - 0.55f) / 0.07f);   // konik
        if (u >= 0.43f) return 32;
        if (u >= 0.38f) return 25;                                  // kanal
        return 32;
    }

    private static float RAt(float x, float cutX) =>
        x < cutX ? R0 : ProfileR((x - X0) / L);

    private static GraphicsPath StockPath(float cutX)
    {
        var top = new List<PointF>(260);
        for (float x = X0; x <= X1; x += 2f)
        {
            top.Add(new PointF(x, CY - RAt(x, cutX)));
            if (cutX > x && cutX < x + 2f && cutX < X1)      // kalem önündeki omuz
            {
                top.Add(new PointF(cutX, CY - R0));
                top.Add(new PointF(cutX, CY - ProfileR((cutX - X0) / L)));
            }
        }
        if (top[^1].X < X1) top.Add(new PointF(X1, CY - RAt(X1, cutX)));

        var pts = new List<PointF>(top.Count * 2);
        pts.AddRange(top);
        for (int i = top.Count - 1; i >= 0; i--)
            pts.Add(new PointF(top[i].X, 2 * CY - top[i].Y));

        var gp = new GraphicsPath();
        gp.AddPolygon(pts.ToArray());
        return gp;
    }

    /// <summary>Kalem ucu konumu. CutX: işlenmiş bölgenin başladığı X (geri çekilmede sabit kalır).</summary>
    private static (float X, float Y, float CutX, bool Cutting) ToolState(double p)
    {
        const double cutEnd = 0.86;
        float c = (float)Math.Clamp(p / cutEnd, 0, 1);
        float u = Lerp(1.05f, 0.25f, c);
        float cutX = X0 + u * L;
        float x = cutX;
        float y = CY - ProfileR(Math.Min(u, 1f));
        bool cutting = p > 0 && p < cutEnd && u <= 1f;

        if (p > cutEnd)   // geri çekilme
        {
            float k = (float)Ease((p - cutEnd) / (1 - cutEnd));
            x += k * 40;
            y -= k * 60;
        }
        return (x, y, cutX, cutting);
    }

    // ---------------- Yardımcılar ----------------
    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    private static GraphicsPath RoundRect(RectangleF r, float rad)
    {
        var gp = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { gp.AddRectangle(r); return gp; }
        gp.AddArc(r.X, r.Y, d, d, 180, 90);
        gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    private static void DrawSpaced(Graphics g, string s, Font f, Brush b, float x, float y, float spacing)
    {
        foreach (char ch in s)
        {
            string c = ch.ToString();
            if (ch != ' ') g.DrawString(c, f, b, x, y, Typo);
            x += (ch == ' ' ? f.Size * 0.35f : g.MeasureString(c, f, PointF.Empty, Typo).Width) + spacing;
        }
    }

    private static string VersionText()
    {
        string v = Application.ProductVersion;
        int i = v.IndexOf('+');                 // .NET commit eki: 1.0.0+abc123
        if (i >= 0) v = v[..i];
        return "Sürüm " + v;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            fLogo.Dispose(); fSub.Dispose(); fStatus.Dispose(); fFooter.Dispose();
        }
        base.Dispose(disposing);
    }
}