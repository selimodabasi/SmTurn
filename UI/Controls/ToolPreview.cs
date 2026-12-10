using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using SmTurn.Core.Models;

namespace SmTurn.UI.Controls;

/// <summary>
/// Takım önizlemesi. Takım sapı Z eksenine paraleldir.
/// Kesme Yönü (R/L/N) = Z ilerleme yönü.
/// İş Mili (M03/M04) = alttan / üstten kesim (iç takımlarda ters).
/// Matkap ve kılavuz eksen üzerinde çizilir.
/// </summary>
[DesignerCategory("Code")]
public sealed class ToolPreview : Control
{
    // ================================================================
    //  TAKIM BİLGİSİ
    // ================================================================
    private enum Shape { Turn, Groove, Thread, Drill, Tap }

    /// <param name="ZFeed">-1 = Z− (sağdan sola), +1 = Z+ (soldan sağa), 0 = iki yön</param>
    private readonly record struct ToolInfo(Shape Shape, bool Inner, bool M04, int ZFeed);

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private static string GetTCode(CuttingTool t) => t.TCode;
    private static string GetName(CuttingTool t) => t.Name ?? "";
    private static string GetHandLetter(CuttingTool t) => t.Hand.ToString()[..1];
    private static double GetNoseRadius(CuttingTool t) => t.NoseRadius;

    private static ToolInfo GetInfo(CuttingTool t)
    {
        object? v = ReadProp(t, "Type", "ToolType", "Kind", "Category", "ToolCategory");
        string en = (v?.ToString() ?? "").ToLowerInvariant();
        string tr = (v is Enum e ? EnumText(e) : v?.ToString() ?? GetName(t)).ToLower(Tr);

        bool Has(params string[] keys) => keys.Any(k => en.Contains(k) || tr.Contains(k));

        Shape shape =
            Has("tap", "kılavuz", "kilavuz") ? Shape.Tap :
            Has("drill", "matkap", "punta", "center", "delme") ? Shape.Drill :
            Has("thread", "diş") ? Shape.Thread :
            Has("groov", "parting", "cutoff", "kanal", "parça kesme") ? Shape.Groove :
                                                                       Shape.Turn;

        bool inner = Has("internal", "inner", "inside", "boring", "bore", "iç", "delik kater")
                     || ReadProp(t, "IsInternal") is true;

        object? sp = ReadProp(t, "Spindle", "SpindleDirection", "SpindleDir", "Rotation");
        string spTxt = (sp?.ToString() ?? "").ToUpperInvariant();
        bool m04 = spTxt.Contains("M04") || spTxt.Contains("CCW");

        string hn = t.Hand.ToString().ToUpperInvariant();
        int zf = hn.StartsWith('L') ? 1 : hn.StartsWith('N') ? 0 : -1;

        return new ToolInfo(shape, inner, m04, zf);
    }

    private static string GetTypeText(CuttingTool t)
    {
        object? v = ReadProp(t, "Type", "ToolType", "Kind", "Category", "ToolCategory");
        return v switch
        {
            Enum en => EnumText(en),
            null => "",
            _ => v.ToString() ?? ""
        };
    }

    private static double GetInsertAngle(CuttingTool t)
    {
        if (ReadNum(t, "InsertAngle", "NoseAngle", "TipAngle", "CornerAngle") is double ang) return ang;

        object? shape = ReadProp(t, "InsertShape", "Shape");
        if (shape is not null)
        {
            string txt = shape is Enum se ? shape + " " + EnumText(se) : shape.ToString() ?? "";
            if (AngleFromDigits(txt) is double d1) return d1;
            if (AngleFromIsoLetter(txt) is double s1) return s1;
        }

        object? iso = ReadProp(t, "InsertCode", "IsoCode", "InsertIso", "InsertDesignation");
        if (iso is string isoText && AngleFromIsoLetter(isoText) is double s2) return s2;

        return 80;
    }

    private static double? AngleFromDigits(string text)
    {
        foreach (Match m in Regex.Matches(text, @"\d+"))
            if (int.TryParse(m.Value, out int v) && v >= 30 && v <= 90) return v;
        return null;
    }

    private static double? AngleFromIsoLetter(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        return char.ToUpperInvariant(code.Trim()[0]) switch
        {
            'C' => 80,
            'D' => 55,
            'E' => 75,
            'K' => 55,
            'M' => 86,
            'S' => 90,
            'T' => 60,
            'V' => 35,
            'W' => 80,
            'R' => 90,
            _ => null
        };
    }

    private static object? ReadProp(object obj, params string[] names)
    {
        var type = obj.GetType();
        foreach (var n in names)
        {
            var p = type.GetProperty(n, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (p is not null && p.CanRead && p.GetIndexParameters().Length == 0)
                return p.GetValue(obj);
        }
        return null;
    }

    private static double? ReadNum(object obj, params string[] names)
    {
        object? v = ReadProp(obj, names);
        if (v is null or Enum) return null;
        try
        {
            double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            return d > 0 ? d : null;
        }
        catch { return null; }
    }

    // ================================================================
    //  RENKLER
    // ================================================================
    private static readonly Color C_Back = Color.FromArgb(22, 26, 33);
    private static readonly Color C_Grid = Color.FromArgb(32, 38, 48);
    private static readonly Color C_Footer = Color.FromArgb(28, 33, 42);
    private static readonly Color C_Text = Color.FromArgb(230, 234, 240);
    private static readonly Color C_TextDim = Color.FromArgb(140, 150, 165);
    private static readonly Color C_Accent = Color.FromArgb(0, 122, 204);
    private static readonly Color C_Work = Color.FromArgb(70, 0, 122, 204);
    private static readonly Color C_WorkEdge = Color.FromArgb(0, 140, 230);
    private static readonly Color C_Center = Color.FromArgb(200, 70, 70);
    private static readonly Color C_Shank = Color.FromArgb(120, 128, 142);
    private static readonly Color C_ShankEdge = Color.FromArgb(170, 178, 190);
    private static readonly Color C_Insert = Color.FromArgb(214, 160, 40);
    private static readonly Color C_InsertEdg = Color.FromArgb(140, 100, 20);
    private static readonly Color C_Drill = Color.FromArgb(150, 158, 172);
    private static readonly Color C_Feed = Color.FromArgb(60, 200, 110);
    private static readonly Color C_M04 = Color.FromArgb(230, 150, 60);

    private CuttingTool? _tool;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CuttingTool? Tool
    {
        get => _tool;
        set { _tool = value; Invalidate(); }
    }

    public ToolPreview()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        BackColor = C_Back;
        MinimumSize = new Size(200, 160);
    }

    // ================================================================
    //  ANA ÇİZİM
    // ================================================================
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(C_Back);

        const int headerH = 40, footerH = 34;
        var area = new RectangleF(0, headerH, Width, Math.Max(10, Height - headerH - footerH));
        DrawGrid(g, area);

        if (_tool is null)
        {
            TextRenderer.DrawText(g, "Takım seçilmedi", Font, ClientRectangle, C_TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var info = GetInfo(_tool);
        float angle = (float)GetInsertAngle(_tool);
        if (angle < 30 || angle > 90) angle = 80;

        var oldClip = g.Clip;
        g.SetClip(area);
        if (info.Shape is Shape.Drill or Shape.Tap) DrawAxial(g, area, info);
        else DrawRadial(g, area, info, angle);
        DrawAxes(g, new PointF(area.Left + 14, area.Bottom - 10));
        g.Clip = oldClip;

        DrawHeader(g, info);
        DrawFooter(g, footerH, info, angle);
    }

    private void DrawGrid(Graphics g, RectangleF a)
    {
        using var p = new Pen(C_Grid, 1f);
        for (float x = 0; x < a.Right; x += 20) g.DrawLine(p, x, a.Top, x, a.Bottom);
        for (float y = a.Top; y < a.Bottom; y += 20) g.DrawLine(p, a.Left, y, a.Right, y);
    }

    // ================================================================
    //  TORNA / KANAL / DİŞ (İÇ ve DIŞ)
    // ================================================================
    private void DrawRadial(Graphics g, RectangleF a, ToolInfo info, float noseAngle)
    {
        float H = a.Height, W = a.Width;
        float cy = a.Top + H / 2f;
        float L0 = a.Left - 2;
        float xFace = a.Left + W * 0.70f;   // iş parçası alın yüzü
        float xn = a.Left + W * 0.40f;   // uç burnunun Z konumu
        float dc = H * 0.05f;            // talaş derinliği

        bool inner = info.Inner;
        bool fromBelow = inner ? info.M04 : !info.M04;
        float side = fromBelow ? 1f : -1f;      // burun hangi tarafta (+1 = ekranda alt)
        float outDir = inner ? -side : side;      // burundan takım gövdesine doğru
        int zf = info.ZFeed;

        float s = inner ? Math.Min(H * 0.14f, 26f) : Math.Min(H * 0.18f, 32f);
        float rOuter = H * 0.38f;
        float rCut = inner ? H * 0.22f : H * 0.20f;
        float rStock = inner ? rCut - dc : rCut + dc;

        // ---- İş parçası ----
        var prof = BuildProfile(info.Shape, L0, xFace, xn, rCut, rStock, s, dc, zf);
        using (var wb = new SolidBrush(C_Work))
        using (var wp = new Pen(C_WorkEdge, 1.2f))
        {
            if (!inner)
            {
                var poly = prof.Select(p => new PointF(p.X, cy - p.Y))
                    .Concat(Enumerable.Reverse(prof).Select(p => new PointF(p.X, cy + p.Y)))
                    .ToArray();
                g.FillPolygon(wb, poly);
                g.DrawPolygon(wp, poly);
            }
            else
            {
                foreach (float sg in new[] { -1f, 1f })
                {
                    var poly = new List<PointF> { new(L0, cy + sg * rOuter), new(xFace, cy + sg * rOuter) };
                    poly.AddRange(Enumerable.Reverse(prof).Select(p => new PointF(p.X, cy + sg * p.Y)));
                    var arr = poly.ToArray();
                    g.FillPolygon(wb, arr);
                    g.DrawPolygon(wp, arr);
                }
            }
        }

        DrawCenterLine(g, a, cy);

        // ---- Uç geometrisi ----
        var P = new PointF(xn, cy + side * rCut);
        PointF[] insert;
        PointF? screw = null;

        switch (info.Shape)
        {
            case Shape.Groove:
                {
                    float gw = s * 0.55f * 0.9f, len = s * 1.1f;
                    insert = [new(xn - gw / 2, P.Y), new(xn + gw / 2, P.Y),
                          new(xn + gw / 2, P.Y + outDir * len), new(xn - gw / 2, P.Y + outDir * len)];
                    break;
                }
            case Shape.Thread:
                {
                    float hgt = s * 0.9f, hw = hgt * 0.577f;
                    insert = [P, new(xn + hw, P.Y + outDir * hgt), new(xn - hw, P.Y + outDir * hgt)];
                    break;
                }
            default:
                {
                    var d = Normalize(new PointF(zf == 0 ? 0f : -zf, outDir));
                    float L = s * 0.75f;
                    float hf = noseAngle / 2f * MathF.PI / 180f;
                    PointF v1 = Add(P, Mul(Rotate(d, hf), L));
                    PointF v3 = Add(P, Mul(Rotate(d, -hf), L));
                    PointF v2 = Add(P, Mul(d, 2f * L * MathF.Cos(hf)));
                    insert = [P, v1, v2, v3];
                    screw = Add(P, Mul(d, L * MathF.Cos(hf)));
                    break;
                }
        }

        // ---- Sap / bar (Z'ye paralel, sağa uzanır) ----
        float shIn = P.Y + outDir * s * 0.45f;
        float shH = inner ? H * 0.17f : H * 0.11f;
        float shOut = shIn + outDir * shH;
        float shLeft = insert.Min(p => p.X) + s * 0.1f;
        var shank = new RectangleF(shLeft, Math.Min(shIn, shOut), a.Right + 4 - shLeft, shH);

        using (var path = RoundedRect(shank, 3))
        using (var b = CylBrush(shank, C_Shank))
        using (var p = new Pen(C_ShankEdge, 1f))
        {
            g.FillPath(b, path);
            g.DrawPath(p, path);
        }

        // ---- Uç ----
        using (var b = new SolidBrush(C_Insert)) g.FillPolygon(b, insert);
        using (var p = new Pen(C_InsertEdg, 1.2f)) g.DrawPolygon(p, insert);
        if (screw is PointF c)
        {
            float hr = s * 0.15f;
            using var b = new SolidBrush(Color.FromArgb(50, 40, 20));
            g.FillEllipse(b, c.X - hr, c.Y - hr, 2 * hr, 2 * hr);
        }
        DrawNoseMark(g, P);

        // ---- İlerleme oku ----
        if (info.Shape == Shape.Groove)
        {
            float ax = xn - s * 0.55f / 2 - 12;
            using var cap = new AdjustableArrowCap(4, 4);
            using var fp = new Pen(C_Feed, 2f) { CustomEndCap = cap };
            g.DrawLine(fp, ax, P.Y + outDir * s * 1.1f, ax, P.Y + outDir * s * 0.15f);
            using var f = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            TextRenderer.DrawText(g, "X", f, new Point((int)ax - 16, (int)(P.Y + outDir * s * 0.7f) - 7), C_Feed);
        }
        else
        {
            float fy = inner ? cy + side * (rOuter + 9) : shOut + outDir * 10;
            float cx = inner ? xn : xn + 30;
            if (fy > a.Top + 3 && fy < a.Bottom - 3) DrawFeedZ(g, cx, fy, zf);
        }

        // ---- Kesim etiketi ----
        string label = $"{(fromBelow ? "▲  ALTTAN" : "▼  ÜSTTEN")} KESİM  •  {(info.M04 ? "M04" : "M03")}";
        var sz = TextRenderer.MeasureText(label, Font);
        float ly = fromBelow ? a.Top + 6 : a.Bottom - sz.Height - 10;
        DrawPill(g, new RectangleF(a.Right - sz.Width - 22, ly, sz.Width + 14, sz.Height + 4),
                 label, Color.FromArgb(70, C_Feed), C_Feed);
    }

    /// <summary>İş parçası profili: X = Z konumu, Y = yarıçap.</summary>
    private static List<PointF> BuildProfile(Shape shape, float L0, float xFace, float xn,
        float rCut, float rStock, float s, float dc, int zf)
    {
        var p = new List<PointF>();
        switch (shape)
        {
            case Shape.Groove:
                {
                    float gw = s * 0.55f;
                    p.Add(new(L0, rStock));
                    p.Add(new(xn - gw / 2, rStock)); p.Add(new(xn - gw / 2, rCut));
                    p.Add(new(xn + gw / 2, rCut)); p.Add(new(xn + gw / 2, rStock));
                    p.Add(new(xFace, rStock));
                    break;
                }
            case Shape.Thread:
                {
                    float pitch = dc * 1.2f;
                    int trail = zf > 0 ? -1 : 1;  // takımın geçtiği (diş açılmış) taraf
                    float zAhead = trail > 0 ? L0 : xFace;
                    float zTrail = trail > 0 ? xFace : L0;

                    p.Add(new(zAhead, rStock));
                    p.Add(new(xn - trail * pitch / 2, rStock));
                    p.Add(new(xn, rCut));
                    float u = 0; bool crest = true;
                    while (true)
                    {
                        u += pitch / 2;
                        float z = xn + trail * u;
                        if ((z - zTrail) * trail >= 0) break;
                        p.Add(new(z, crest ? rStock : rCut));
                        crest = !crest;
                    }
                    p.Add(new(zTrail, p[^1].Y));
                    if (trail < 0) p.Reverse();
                    break;
                }
            default: // Torna: ilerleme yönünde kesilmemiş, arkada işlenmiş
                {
                    float rl = zf > 0 ? rCut : rStock;
                    float rr = zf > 0 ? rStock : rCut;
                    p.Add(new(L0, rl)); p.Add(new(xn, rl));
                    p.Add(new(xn, rr)); p.Add(new(xFace, rr));
                    break;
                }
        }
        return p;
    }

    // ================================================================
    //  MATKAP / KILAVUZ (EKSEN ÜZERİNDE)
    // ================================================================
    private void DrawAxial(Graphics g, RectangleF a, ToolInfo info)
    {
        float H = a.Height, W = a.Width;
        float cy = a.Top + H / 2f;
        float L0 = a.Left - 2;
        float xFace = a.Left + W * 0.55f;
        float R = H * 0.36f;
        float dr = H * 0.11f;
        float xTip = xFace - W * 0.22f;
        float cone = dr * 0.6f;               // 118° matkap ucu
        bool tap = info.Shape == Shape.Tap;

        // ---- İş parçası ----
        var work = new RectangleF(L0, cy - R, xFace - L0, 2 * R);
        using (var b = new SolidBrush(C_Work)) g.FillRectangle(b, work);
        using (var p = new Pen(C_WorkEdge, 1.2f)) g.DrawRectangle(p, work.X, work.Y, work.Width, work.Height);

        // ---- Delik ----
        PointF[] hole = [new(xFace, cy - dr), new(xTip + cone, cy - dr), new(xTip, cy),
                         new(xTip + cone, cy + dr), new(xFace, cy + dr)];
        using (var b = new SolidBrush(C_Back)) g.FillPolygon(b, hole);
        using (var p = new Pen(C_WorkEdge, 1f))
        {
            g.DrawLines(p, hole);
            if (tap)
            {
                float pitch = dr * 0.35f;
                g.DrawLines(p, Zigzag(xTip + cone * 2, xFace, cy - dr, cy - dr - dr * 0.2f, pitch).ToArray());
                g.DrawLines(p, Zigzag(xTip + cone * 2, xFace, cy + dr, cy + dr + dr * 0.2f, pitch).ToArray());
            }
        }

        DrawCenterLine(g, a, cy);

        float right = a.Right + 4;
        float bodyEnd = xFace + W * (tap ? 0.16f : 0.22f);

        if (!tap)
        {
            // ---- Matkap ----
            float rr = dr * 0.97f;
            using var path = new GraphicsPath();
            path.AddPolygon(new PointF[]
            {
                new(xTip, cy), new(xTip + cone, cy - rr), new(right, cy - rr),
                new(right, cy + rr), new(xTip + cone, cy + rr)
            });
            var bounds = new RectangleF(xTip, cy - rr, right - xTip, 2 * rr);
            using (var b = CylBrush(bounds, C_Drill)) g.FillPath(b, path);

            // Helis kanallar
            var st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            using (var fp = new Pen(Color.FromArgb(70, 76, 88), 2.2f))
                for (float x = xTip; x < bodyEnd; x += dr * 1.3f)
                    g.DrawLine(fp, x, cy + rr, Math.Min(x + dr * 1.4f, bodyEnd), cy - rr);
            g.Restore(st);

            using (var p = new Pen(C_ShankEdge, 1f))
            {
                g.DrawPath(p, path);
                g.DrawLine(p, bodyEnd, cy - rr, bodyEnd, cy + rr);
            }
        }
        else
        {
            // ---- Kılavuz ----
            float tStart = xTip + cone;
            float lead = dr * 0.8f;
            float pitch = dr * 0.35f;
            var top = new List<PointF> { new(tStart, cy - dr * 0.55f) };
            top.AddRange(Zigzag(tStart + lead, bodyEnd, cy - dr * 0.95f, cy - dr * 0.75f, pitch));
            top.Add(new(bodyEnd, cy - dr * 0.75f));
            top.Add(new(right, cy - dr * 0.75f));
            var all = top.Concat(Enumerable.Reverse(top).Select(p => new PointF(p.X, 2 * cy - p.Y))).ToArray();

            var bounds = new RectangleF(tStart, cy - dr, right - tStart, 2 * dr);
            using (var b = CylBrush(bounds, C_Drill)) g.FillPolygon(b, all);
            using (var p = new Pen(C_ShankEdge, 1f))
            {
                g.DrawPolygon(p, all);
                g.DrawLine(p, bodyEnd, cy - dr * 0.75f, bodyEnd, cy + dr * 0.75f);
            }
        }

        DrawNoseMark(g, new PointF(tap ? xTip + cone : xTip, cy));

        // ---- İlerleme oku (her zaman Z−) ----
        float fy = cy - R - 10;
        if (fy < a.Top + 3) fy = cy + R + 10;
        if (fy < a.Bottom - 3) DrawFeedZ(g, xFace + W * 0.12f, fy, -1);

        string label = "●  EKSEN ÜZERİNDE";
        var sz = TextRenderer.MeasureText(label, Font);
        DrawPill(g, new RectangleF(a.Right - sz.Width - 22, a.Bottom - sz.Height - 10, sz.Width + 14, sz.Height + 4),
                 label, Color.FromArgb(70, C_Feed), C_Feed);
    }

    // ================================================================
    //  ORTAK ÇİZİM PARÇALARI
    // ================================================================
    private static void DrawCenterLine(Graphics g, RectangleF a, float cy)
    {
        using var p = new Pen(C_Center, 1f) { DashPattern = [8f, 3f, 2f, 3f] };
        g.DrawLine(p, a.Left, cy, a.Right, cy);
    }

    private static void DrawNoseMark(Graphics g, PointF P)
    {
        using var p = new Pen(C_Insert, 1f);
        g.DrawEllipse(p, P.X - 4, P.Y - 4, 8, 8);
        g.DrawLine(p, P.X - 7, P.Y, P.X + 7, P.Y);
        g.DrawLine(p, P.X, P.Y - 7, P.X, P.Y + 7);
    }

    private static void DrawFeedZ(Graphics g, float cx, float y, int zf)
    {
        using var cap = new AdjustableArrowCap(4, 4);
        using var p = new Pen(C_Feed, 2f) { CustomEndCap = cap };
        if (zf == 0)
        {
            p.CustomStartCap = cap;
            g.DrawLine(p, cx - 25, y, cx + 25, y);
        }
        else
        {
            g.DrawLine(p, cx - zf * 25, y, cx + zf * 25, y);
        }

        string txt = zf < 0 ? "Z−" : zf > 0 ? "Z+" : "Z±";
        using var f = new Font("Segoe UI", 7.5f, FontStyle.Bold);
        TextRenderer.DrawText(g, txt, f, new Point((int)cx + 30, (int)y - 8), C_Feed);
    }

    private static void DrawAxes(Graphics g, PointF o)
    {
        using var cap = new AdjustableArrowCap(3, 3);
        using var px = new Pen(C_TextDim, 1.2f) { CustomEndCap = cap };
        g.DrawLine(px, o.X, o.Y, o.X + 20, o.Y);
        g.DrawLine(px, o.X, o.Y, o.X, o.Y - 20);
        using var f = new Font("Segoe UI", 7f, FontStyle.Bold);
        using var b = new SolidBrush(C_TextDim);
        g.DrawString("Z", f, b, o.X + 22, o.Y - 7);
        g.DrawString("X", f, b, o.X - 4, o.Y - 32);
    }

    private void DrawHeader(Graphics g, ToolInfo info)
    {
        var t = _tool!;
        using var fCode = new Font("Consolas", 12f, FontStyle.Bold);
        using var fBadge = new Font("Segoe UI", 8f);

        string code = GetTCode(t);
        TextRenderer.DrawText(g, code, fCode, new Point(10, 10), C_Text);
        int codeW = TextRenderer.MeasureText(code, fCode).Width;

        string type = GetTypeText(t);
        if (!string.IsNullOrEmpty(type))
        {
            var tsz = TextRenderer.MeasureText(type, fBadge);
            DrawPill(g, new RectangleF(16 + codeW, 10, tsz.Width + 14, 20), type,
                     Color.FromArgb(60, C_Accent), Color.FromArgb(120, 190, 255), fBadge);
        }

        // Kesme yönü harfi
        DrawPill(g, new RectangleF(Width - 34, 9, 24, 22), GetHandLetter(t),
                 Color.FromArgb(45, 52, 64), C_Text, fBadge, bold: true);

        // İş mili yönü
        bool axial = info.Shape is Shape.Drill or Shape.Tap;
        Color spCol = axial ? C_TextDim : info.M04 ? C_M04 : C_Feed;
        DrawPill(g, new RectangleF(Width - 84, 9, 44, 22), info.M04 ? "M04" : "M03",
                 Color.FromArgb(55, spCol), spCol, fBadge, bold: true);
    }

    private void DrawFooter(Graphics g, int footerH, ToolInfo info, float angle)
    {
        var t = _tool!;
        var rect = new Rectangle(0, Height - footerH, Width, footerH);
        using (var b = new SolidBrush(C_Footer)) g.FillRectangle(b, rect);

        using var fName = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var fSpec = new Font("Consolas", 9f);

        TextRenderer.DrawText(g, GetName(t), fName,
            new Rectangle(10, rect.Top, Width - 130, footerH), C_Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        string spec = info.Shape switch
        {
            Shape.Drill or Shape.Tap =>
                ReadNum(t, "Diameter", "ToolDiameter", "DrillDiameter", "Dia") is double dd
                    ? FormattableString.Invariant($"Ø{dd:0.###}") : "",
            Shape.Thread =>
                ReadNum(t, "Pitch", "ThreadPitch") is double pp
                    ? FormattableString.Invariant($"P{pp:0.###} • 60°") : "60°",
            Shape.Groove =>
                ReadNum(t, "Width", "GrooveWidth", "InsertWidth") is double ww
                    ? FormattableString.Invariant($"W{ww:0.###}") : "",
            _ => FormattableString.Invariant($"R{GetNoseRadius(t):0.0##} • {angle:0}°")
        };

        TextRenderer.DrawText(g, spec, fSpec,
            new Rectangle(0, rect.Top, Width - 10, footerH), C_TextDim,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }

    // ================================================================
    //  YARDIMCILAR
    // ================================================================
    private void DrawPill(Graphics g, RectangleF r, string text, Color back, Color fore,
                          Font? font = null, bool bold = false)
    {
        using var path = RoundedRect(r, r.Height / 2f);
        using (var b = new SolidBrush(back)) g.FillPath(b, path);
        using var f = new Font(font ?? Font, bold ? FontStyle.Bold : FontStyle.Regular);
        TextRenderer.DrawText(g, text, f, Rectangle.Round(r), fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static LinearGradientBrush CylBrush(RectangleF r, Color baseC)
    {
        var rr = new RectangleF(r.X, r.Y - 1, Math.Max(1, r.Width), Math.Max(1, r.Height) + 2);
        var b = new LinearGradientBrush(rr, baseC, baseC, LinearGradientMode.Vertical);
        b.InterpolationColors = new ColorBlend
        {
            Colors = [ControlPaint.Dark(baseC, 0.1f), ControlPaint.Light(baseC, 0.6f), ControlPaint.Dark(baseC, 0.2f)],
            Positions = [0f, 0.35f, 1f]
        };
        return b;
    }

    private static List<PointF> Zigzag(float x1, float x2, float y1, float y2, float pitch)
    {
        var l = new List<PointF>();
        bool hi = true;
        for (float x = x1; x < x2; x += pitch / 2)
        {
            l.Add(new PointF(x, hi ? y1 : y2));
            hi = !hi;
        }
        l.Add(new PointF(x2, y1));
        return l;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float rad)
    {
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private static string EnumText(Enum v)
    {
        var f = v.GetType().GetField(v.ToString());
        return f?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? v.ToString();
    }

    private static PointF Normalize(PointF v)
    {
        float l = MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        return l < 1e-6f ? new PointF(0, 1) : new PointF(v.X / l, v.Y / l);
    }
    private static PointF Rotate(PointF v, float a) =>
        new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));
    private static PointF Add(PointF a, PointF b) => new(a.X + b.X, a.Y + b.Y);
    private static PointF Mul(PointF v, float k) => new(v.X * k, v.Y * k);
}
