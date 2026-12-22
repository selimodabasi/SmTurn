using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using SmTurn.Core.Models;

namespace SmTurn.UI.Controls;

[DesignerCategory("Code")]
public sealed class ToolPreview : Control
{
    private enum Shape { Turn, Groove, Thread, Drill, Tap }
    private readonly record struct ToolInfo(Shape Shape, bool Inner, bool M04, int ZFeed);

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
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
    // TAKIM KATALOĞU
    // ================================================================
    private static object? ReadProp(object obj, params string[] names)
    {
        var type = obj.GetType();
        foreach (string name in names)
        {
            var p = type.GetProperty(name, BindingFlags.Public |
                                          BindingFlags.Instance |
                                          BindingFlags.IgnoreCase);
            if (p is null || !p.CanRead || p.GetIndexParameters().Length != 0) continue;
            if (p.GetValue(obj) is { } value) return value;
        }
        return null;
    }

    private static double? ReadNum(object obj, params string[] names)
    {
        foreach (string name in names)
        {
            object? v = ReadProp(obj, name);
            if (v is null or Enum) continue;
            try
            {
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsFinite(d) && d > 0) return d;
            }
            catch (FormatException) { }
            catch (InvalidCastException) { }
            catch (OverflowException) { }
        }
        return null;
    }

    private static double? Diameter(CuttingTool t) =>
        ReadNum(t, "Diameter", "ToolDiameter", "DrillDiameter", "Dia");

    private static double? GrooveWidth(CuttingTool t) =>
        ReadNum(t, "Width", "GrooveWidth", "InsertWidth");

    private static string EnumText(Enum v) =>
        v.GetType().GetField(v.ToString())?
            .GetCustomAttribute<DescriptionAttribute>()?.Description ?? v.ToString();

    private static string GetTypeText(CuttingTool t)
    {
        object? v = ReadProp(t, "Type", "ToolType", "Kind", "Category", "ToolCategory");
        return v is Enum e ? EnumText(e) : v?.ToString() ?? "";
    }

    private static ToolInfo GetInfo(CuttingTool t)
    {
        object? type = ReadProp(t, "Type", "ToolType", "Kind", "Category", "ToolCategory");
        string raw = (type?.ToString() ?? "").ToLowerInvariant();
        string text = ((type is Enum e ? EnumText(e) : type?.ToString()) ?? "").ToLower(Tr);
        string name = (t.Name ?? "").ToLower(Tr);

        bool Has(params string[] words) =>
            words.Any(w => raw.Contains(w) || text.Contains(w) || name.Contains(w));

        Shape shape =
            Has("tap", "kılavuz", "kilavuz") ? Shape.Tap :
            Has("drill", "matkap", "punta", "center", "delme") ? Shape.Drill :
            Has("thread", "diş") ? Shape.Thread :
            Has("groov", "parting", "cutoff", "cut-off", "kanal", "kesme bıçağı",
                "parça kesme") || name.StartsWith("kesme") ? Shape.Groove :
            Shape.Turn;

        bool inner = Has("internal", "inner", "inside", "boring", "bore", "iç", "delik kater")
                     || ReadProp(t, "IsInternal") is true;
        string sp = (ReadProp(t, "Spindle", "SpindleDirection", "SpindleDir", "Rotation")
                     ?.ToString() ?? "").ToUpperInvariant();
        string hand = t.Hand.ToString().ToUpperInvariant();

        return new ToolInfo(shape, inner, sp.Contains("M04") || sp.Contains("CCW"),
            hand.StartsWith('L') ? 1 : hand.StartsWith('N') ? 0 : -1);
    }

    private static float InsertAngle(CuttingTool t)
    {
        if (ReadNum(t, "InsertAngle", "NoseAngle", "TipAngle", "CornerAngle")
            is double angle && angle >= 30 && angle <= 90) return (float)angle;

        object? shape = ReadProp(t, "InsertShape", "Shape");
        string text = shape is Enum e ? $"{e} {EnumText(e)}" : shape?.ToString() ?? "";
        foreach (Match m in Regex.Matches(text, @"\d+"))
            if (int.TryParse(m.Value, out int n) && n >= 30 && n <= 90) return n;

        static float? Iso(string? s) => string.IsNullOrWhiteSpace(s) ? null :
            char.ToUpperInvariant(s.Trim()[0]) switch
            {
                'C' or 'W' => 80f,
                'D' or 'K' => 55f,
                'E' => 75f,
                'M' => 86f,
                'S' or 'R' => 90f,
                'T' => 60f,
                'V' => 35f,
                _ => null
            };

        return Iso(text) ?? Iso(ReadProp(t, "InsertCode", "IsoCode", "InsertIso",
                                             "InsertDesignation")?.ToString()) ?? 80f;
    }

    // ================================================================
    // SİMÜLASYON: PARÇA, ETİKET VE EKSEN ÇİZMEDEN YALNIZ TAKIMI ÇİZER
    // anchor: ekran pikseli; pixelsPerMm: gerçek uzunluk için piksel/mm.
    // Graphics, ekran koordinatlarında olmalı (ikinci kamera dönüşümü yok).
    // ================================================================
    public static void DrawAtNcPoint(Graphics g, CuttingTool tool, PointF anchor,
        float pixelsPerMm, bool upperSide, bool innerOperation, bool leftEdgeReference)
    {
        if (!float.IsFinite(pixelsPerMm) || pixelsPerMm <= 0 ||
            !float.IsFinite(anchor.X) || !float.IsFinite(anchor.Y)) return;

        const float unit = 4f;
        ToolInfo info = GetInfo(tool);
        var state = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(anchor.X, anchor.Y);
            g.ScaleTransform(pixelsPerMm / unit, pixelsPerMm / unit);

            if (info.Shape is Shape.Drill or Shape.Tap)
            {
                if (Diameter(tool) is not double diameter) return;
                float radius = (float)(0.5 * diameter * unit);
                bool tap = info.Shape == Shape.Tap;
                double pointAngle = ReadNum(tool, "PointAngle", "DrillPointAngle") ?? 118;
                if (pointAngle < 10 || pointAngle >= 180) pointAngle = 118;
                float cone = (float)(radius / Math.Tan(pointAngle * Math.PI / 360));

                // Boy bilgisi yoksa gövde boyu yalnız görseldir.
                float cutting = Math.Max(5 * radius, 15 * unit);
                PaintAxialTool(g, tap, 0, 0, radius, cone,
                    cutting + cone, cutting + cone + Math.Max(3 * radius, 10 * unit));
                return;
            }

            // Operasyondaki sol kenar referansı, kanal/kesme geometrisini belirler.
            Shape shape = leftEdgeReference ? Shape.Groove : info.Shape;
            float side = upperSide ? -1f : 1f;
            float outDir = innerOperation ? -side : side;
            float s = (innerOperation ? 2.6f : 4.8f) * unit;
            float height = (innerOperation ? 2.8f : 5.5f) * unit;
            float reach = (innerOperation ? 26f : 22f) * unit;

            float width = shape == Shape.Groove && GrooveWidth(tool) is double w
                ? (float)w * unit : s * 0.495f;
            float cx = leftEdgeReference ? width / 2 : 0;

            PaintRadialTool(g, new PointF(cx, 0), shape, InsertAngle(tool),
                info.ZFeed, outDir, s, height, reach, width);
        }
        finally { g.Restore(state); }
    }

    // ================================================================
    // FORM1: TAKIM ÖNİZLEMESİ
    // ================================================================
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(C_Back);
        const int headerH = 40, footerH = 34;
        var area = new RectangleF(0, headerH, Width, Math.Max(10, Height - headerH - footerH));

        using (var grid = new Pen(C_Grid))
        {
            for (float x = 0; x < area.Right; x += 20) g.DrawLine(grid, x, area.Top, x, area.Bottom);
            for (float y = area.Top; y < area.Bottom; y += 20) g.DrawLine(grid, 0, y, area.Right, y);
        }

        if (_tool is not { } tool)
        {
            TextRenderer.DrawText(g, "Takım seçilmedi", Font, ClientRectangle, C_TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        ToolInfo info = GetInfo(tool);
        float angle = InsertAngle(tool);
        var st = g.Save();
        try
        {
            g.SetClip(area, CombineMode.Intersect);
            if (info.Shape is Shape.Drill or Shape.Tap) DrawAxial(g, area, info);
            else DrawRadial(g, area, info, angle);
            DrawAxes(g, new PointF(area.Left + 14, area.Bottom - 10));
        }
        finally { g.Restore(st); }

        DrawHeader(g, tool, info);
        DrawFooter(g, footerH, tool, info, angle);
    }

    private void DrawRadial(Graphics g, RectangleF a, ToolInfo info, float angle)
    {
        float h = a.Height, cy = a.Top + h / 2, left = a.Left - 2;
        float face = a.Left + a.Width * 0.70f, xn = a.Left + a.Width * 0.40f;
        bool inner = info.Inner;
        bool below = inner ? info.M04 : !info.M04;
        float side = below ? 1 : -1, outDir = inner ? -side : side;
        float s = inner ? Math.Min(h * 0.14f, 26) : Math.Min(h * 0.18f, 32);
        float dc = h * 0.05f, outer = h * 0.38f;
        float cut = inner ? h * 0.22f : h * 0.20f;
        float stock = inner ? cut - dc : cut + dc;

        var profile = BuildProfile(info.Shape, left, face, xn, cut, stock, s, dc, info.ZFeed);
        using var fill = new SolidBrush(C_Work);
        using var edge = new Pen(C_WorkEdge, 1.2f);
        void DrawWall(PointF[] points)
        {
            g.FillPolygon(fill, points);
            g.DrawPolygon(edge, points);
        }

        if (!inner)
        {
            DrawWall(profile.Select(p => new PointF(p.X, cy - p.Y))
                .Concat(profile.AsEnumerable().Reverse().Select(p => new PointF(p.X, cy + p.Y)))
                .ToArray());
        }
        else
        {
            foreach (float sign in new[] { -1f, 1f })
            {
                var wall = new List<PointF> { new(left, cy + sign * outer), new(face, cy + sign * outer) };
                wall.AddRange(profile.AsEnumerable().Reverse().Select(p => new PointF(p.X, cy + sign * p.Y)));
                DrawWall(wall.ToArray());
            }
        }

        DrawCenterLine(g, a, cy);
        PointF tip = new(xn, cy + side * cut);
        float shOut = PaintRadialTool(g, tip, info.Shape, angle, info.ZFeed, outDir, s,
            inner ? h * 0.17f : h * 0.11f, a.Right + 4, s * 0.495f);
        DrawNoseMark(g, tip);

        if (info.Shape == Shape.Groove)
        {
            float x = xn - s * 0.275f - 12;
            using var cap = new AdjustableArrowCap(4, 4);
            using var p = new Pen(C_Feed, 2) { CustomEndCap = cap };
            g.DrawLine(p, x, tip.Y + outDir * s * 1.1f, x, tip.Y + outDir * s * 0.15f);
            TextRenderer.DrawText(g, "X", Font, new Point((int)x - 16, (int)tip.Y - 6), C_Feed);
        }
        else
        {
            float y = inner ? cy + side * (outer + 9) : shOut + outDir * 10;
            if (y > a.Top + 3 && y < a.Bottom - 3)
                DrawFeedZ(g, inner ? xn : xn + 30, y, info.ZFeed);
        }

        string label = $"{(below ? "▲  ALTTAN" : "▼  ÜSTTEN")} KESİM  •  {(info.M04 ? "M04" : "M03")}";
        var size = TextRenderer.MeasureText(label, Font);
        float ly = below ? a.Top + 6 : a.Bottom - size.Height - 10;
        DrawPill(g, new RectangleF(a.Right - size.Width - 22, ly, size.Width + 14, size.Height + 4),
            label, Color.FromArgb(70, C_Feed), C_Feed, Font);
    }

    private static List<PointF> BuildProfile(Shape shape, float left, float face, float xn,
        float cut, float stock, float s, float dc, int feed)
    {
        if (shape == Shape.Groove)
        {
            float half = s * 0.275f;
            return [new(left, stock), new(xn - half, stock), new(xn - half, cut),
                    new(xn + half, cut), new(xn + half, stock), new(face, stock)];
        }
        if (shape == Shape.Thread)
        {
            float pitch = dc * 1.2f;
            int trail = feed > 0 ? -1 : 1;
            float start = trail > 0 ? left : face, end = trail > 0 ? face : left;
            var p = new List<PointF> { new(start, stock), new(xn - trail * pitch / 2, stock), new(xn, cut) };
            for (int i = 1; ; i++)
            {
                float z = xn + trail * i * pitch / 2;
                if ((z - end) * trail >= 0) break;
                p.Add(new(z, (i & 1) != 0 ? stock : cut));
            }
            p.Add(new(end, p[^1].Y));
            if (trail < 0) p.Reverse();
            return p;
        }
        float l = feed > 0 ? cut : stock, r = feed > 0 ? stock : cut;
        return [new(left, l), new(xn, l), new(xn, r), new(face, r)];
    }

    // Ortak radyal takım: iş parçası ve etiket çizmez.
    private static float PaintRadialTool(Graphics g, PointF tip, Shape shape, float angle,
        int feed, float dir, float s, float shankHeight, float right, float width)
    {
        PointF[] insert;
        PointF? screw = null;
        if (shape == Shape.Groove)
        {
            float l = tip.X - width / 2, r = tip.X + width / 2, y = tip.Y + dir * s * 1.1f;
            insert = [new(l, tip.Y), new(r, tip.Y), new(r, y), new(l, y)];
        }
        else if (shape == Shape.Thread)
        {
            float h = s * 0.9f, w = h * 0.577f;
            insert = [tip, new(tip.X + w, tip.Y + dir * h), new(tip.X - w, tip.Y + dir * h)];
        }
        else
        {
            float axis = MathF.Atan2(dir, -feed);
            float half = angle * MathF.PI / 360, len = s * 0.75f;
            PointF At(float a, float d) => new(tip.X + MathF.Cos(a) * d, tip.Y + MathF.Sin(a) * d);
            float center = len * MathF.Cos(half);
            insert = [tip, At(axis + half, len), At(axis, 2 * center), At(axis - half, len)];
            screw = At(axis, center);
        }

        float shIn = tip.Y + dir * s * 0.45f, shOut = shIn + dir * shankHeight;
        float left = insert.Min(p => p.X) + s * 0.1f;
        var rect = new RectangleF(left, Math.Min(shIn, shOut), Math.Max(1, right - left), shankHeight);
        using (var path = RoundedRect(rect, 3))
        using (var brush = CylBrush(rect, C_Shank))
        using (var pen = new Pen(C_ShankEdge))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        using (var brush = new SolidBrush(C_Insert)) g.FillPolygon(brush, insert);
        using (var pen = new Pen(C_InsertEdg, 1.2f)) g.DrawPolygon(pen, insert);
        if (screw is PointF c)
        {
            float r = s * 0.15f;
            using var b = new SolidBrush(Color.FromArgb(50, 40, 20));
            g.FillEllipse(b, c.X - r, c.Y - r, 2 * r, 2 * r);
        }
        return shOut;
    }

    private void DrawAxial(Graphics g, RectangleF a, ToolInfo info)
    {
        float cy = a.Top + a.Height / 2, left = a.Left - 2;
        float face = a.Left + a.Width * 0.55f, outer = a.Height * 0.36f;
        float dr = a.Height * 0.11f, tip = face - a.Width * 0.22f, cone = dr * 0.6f;
        bool tap = info.Shape == Shape.Tap;
        var work = new RectangleF(left, cy - outer, face - left, 2 * outer);
        using (var b = new SolidBrush(C_Work)) g.FillRectangle(b, work);
        using var edge = new Pen(C_WorkEdge, 1.2f);
        g.DrawRectangle(edge, work.X, work.Y, work.Width, work.Height);

        PointF[] hole = [new(face, cy - dr), new(tip + cone, cy - dr), new(tip, cy),
                         new(tip + cone, cy + dr), new(face, cy + dr)];
        using (var b = new SolidBrush(C_Back)) g.FillPolygon(b, hole);
        g.DrawLines(edge, hole);
        if (tap)
        {
            foreach (int sign in new[] { -1, 1 })
            {
                var teeth = Zigzag(tip + 2 * cone, face, cy + sign * dr,
                                   cy + sign * dr * 1.2f, dr * 0.35f);
                if (teeth.Count >= 2) g.DrawLines(edge, teeth.ToArray());
            }
        }

        DrawCenterLine(g, a, cy);
        float front = tap ? tip + cone : tip;
        float bodyEnd = face + a.Width * (tap ? 0.16f : 0.22f);
        PaintAxialTool(g, tap, front, cy, tap ? dr : dr * 0.97f, cone, bodyEnd, a.Right + 4);
        DrawNoseMark(g, new PointF(front, cy));

        float y = cy - outer - 10;
        if (y < a.Top + 3) y = cy + outer + 10;
        if (y < a.Bottom - 3) DrawFeedZ(g, face + a.Width * 0.12f, y, -1);

        const string label = "●  EKSEN ÜZERİNDE";
        var sz = TextRenderer.MeasureText(label, Font);
        DrawPill(g, new RectangleF(a.Right - sz.Width - 22, a.Bottom - sz.Height - 10,
            sz.Width + 14, sz.Height + 4), label, Color.FromArgb(70, C_Feed), C_Feed, Font);
    }

    // Ortak eksenel takım. front = matkap tepesi veya kılavuzun ön yüzü.
    private static void PaintAxialTool(Graphics g, bool tap, float front, float cy,
        float radius, float cone, float bodyEnd, float right)
    {
        if (radius <= 0 || right <= front || bodyEnd <= front) return;
        var bounds = new RectangleF(front, cy - radius, right - front, 2 * radius);
        using var metal = CylBrush(bounds, C_Drill);
        using var edge = new Pen(C_ShankEdge, 1f);

        if (!tap)
        {
            using var path = new GraphicsPath();
            path.AddPolygon(new PointF[]
            {
                new(front, cy), new(front + cone, cy - radius), new(right, cy - radius),
                new(right, cy + radius), new(front + cone, cy + radius)
            });
            g.FillPath(metal, path);
            var state = g.Save();
            try
            {
                g.SetClip(path, CombineMode.Intersect);
                using var flute = new Pen(Color.FromArgb(70, 76, 88), 2.2f);
                float step = Math.Max(0.25f, radius * 1.34f);
                for (float x = front; x < bodyEnd; x += step)
                    g.DrawLine(flute, x, cy + radius, Math.Min(x + step * 1.08f, bodyEnd), cy - radius);
            }
            finally { g.Restore(state); }

            g.DrawPath(edge, path);
            g.DrawLine(edge, bodyEnd, cy - radius, bodyEnd, cy + radius);
            return;
        }

        var top = new List<PointF> { new(front, cy - radius * 0.55f) };
        top.AddRange(Zigzag(front + radius * 0.8f, bodyEnd, cy - radius,
                            cy - radius * 0.75f, radius * 0.35f));
        top.Add(new(bodyEnd, cy - radius * 0.75f));
        top.Add(new(right, cy - radius * 0.75f));
        var all = top.Concat(top.AsEnumerable().Reverse().Select(p => new PointF(p.X, 2 * cy - p.Y)))
                     .ToArray();
        g.FillPolygon(metal, all);
        g.DrawPolygon(edge, all);
        g.DrawLine(edge, bodyEnd, cy - radius * 0.75f, bodyEnd, cy + radius * 0.75f);
    }

    // ================================================================
    // ÖNİZLEME ETİKETLERİ VE GRAFİK YARDIMCILARI
    // ================================================================
    private static void DrawCenterLine(Graphics g, RectangleF a, float cy)
    {
        using var p = new Pen(C_Center) { DashPattern = [8f, 3f, 2f, 3f] };
        g.DrawLine(p, a.Left, cy, a.Right, cy);
    }

    private static void DrawNoseMark(Graphics g, PointF tip)
    {
        using var p = new Pen(C_Insert);
        g.DrawEllipse(p, tip.X - 4, tip.Y - 4, 8, 8);
        g.DrawLine(p, tip.X - 7, tip.Y, tip.X + 7, tip.Y);
        g.DrawLine(p, tip.X, tip.Y - 7, tip.X, tip.Y + 7);
    }

    private static void DrawFeedZ(Graphics g, float x, float y, int feed)
    {
        using var cap = new AdjustableArrowCap(4, 4);
        using var p = new Pen(C_Feed, 2) { CustomEndCap = cap };
        if (feed == 0) p.CustomStartCap = cap;
        int direction = feed == 0 ? 1 : feed;
        g.DrawLine(p, x - direction * 25, y, x + direction * 25, y);
        using var f = new Font("Segoe UI", 7.5f, FontStyle.Bold);
        TextRenderer.DrawText(g, feed < 0 ? "Z−" : feed > 0 ? "Z+" : "Z±",
            f, new Point((int)x + 30, (int)y - 8), C_Feed);
    }

    private static void DrawAxes(Graphics g, PointF o)
    {
        using var cap = new AdjustableArrowCap(3, 3);
        using var p = new Pen(C_TextDim, 1.2f) { CustomEndCap = cap };
        g.DrawLine(p, o.X, o.Y, o.X + 20, o.Y);
        g.DrawLine(p, o.X, o.Y, o.X, o.Y - 20);
        using var f = new Font("Segoe UI", 7, FontStyle.Bold);
        using var b = new SolidBrush(C_TextDim);
        g.DrawString("Z", f, b, o.X + 22, o.Y - 7);
        g.DrawString("X", f, b, o.X - 4, o.Y - 32);
    }

    private void DrawHeader(Graphics g, CuttingTool t, ToolInfo info)
    {
        using var fCode = new Font("Consolas", 12, FontStyle.Bold);
        using var badge = new Font("Segoe UI", 8);
        string code = t.TCode;
        TextRenderer.DrawText(g, code, fCode, new Point(10, 10), C_Text);
        int x = 16 + TextRenderer.MeasureText(code, fCode).Width;
        string type = GetTypeText(t);
        int available = Width - 90 - x;
        if (type.Length > 0 && available > 24)
            DrawPill(g, new RectangleF(x, 10,
                Math.Min(available, TextRenderer.MeasureText(type, badge).Width + 14), 20),
                type, Color.FromArgb(60, C_Accent), Color.FromArgb(120, 190, 255), badge);

        string hand = t.Hand.ToString();
        DrawPill(g, new RectangleF(Width - 34, 9, 24, 22), hand.Length > 0 ? hand[..1] : "–",
            Color.FromArgb(45, 52, 64), C_Text, badge);
        Color sp = info.Shape is Shape.Drill or Shape.Tap ? C_TextDim : info.M04 ? C_M04 : C_Feed;
        DrawPill(g, new RectangleF(Width - 84, 9, 44, 22), info.M04 ? "M04" : "M03",
            Color.FromArgb(55, sp), sp, badge);
    }

    private void DrawFooter(Graphics g, int h, CuttingTool t, ToolInfo info, float angle)
    {
        int y = Height - h;
        using (var b = new SolidBrush(C_Footer)) g.FillRectangle(b, 0, y, Width, h);
        using var fName = new Font("Segoe UI", 9, FontStyle.Bold);
        using var fSpec = new Font("Consolas", 9);
        string spec = info.Shape switch
        {
            Shape.Drill or Shape.Tap => Diameter(t) is double d ? $"Ø{d:0.###}" : "",
            Shape.Groove => GrooveWidth(t) is double w ? $"W{w:0.###}" : "",
            Shape.Thread => ReadNum(t, "Pitch", "ThreadPitch") is double p ? $"P{p:0.###} • 60°" : "60°",
            _ => $"R{t.NoseRadius:0.0##} • {angle:0}°"
        };
        int sw = TextRenderer.MeasureText(spec, fSpec).Width + 10;
        TextRenderer.DrawText(g, t.Name ?? "", fName, new Rectangle(10, y, Math.Max(1, Width - sw - 20), h),
            C_Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, spec, fSpec, new Rectangle(0, y, Math.Max(1, Width - 10), h),
            C_TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }

    private static void DrawPill(Graphics g, RectangleF r, string text, Color back, Color fore, Font f)
    {
        using var path = RoundedRect(r, r.Height / 2);
        using var b = new SolidBrush(back);
        g.FillPath(b, path);
        TextRenderer.DrawText(g, text, f, Rectangle.Round(r), fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private static LinearGradientBrush CylBrush(RectangleF r, Color c)
    {
        var rect = new RectangleF(r.X, r.Y - 1, Math.Max(1, r.Width), Math.Max(1, r.Height) + 2);
        return new LinearGradientBrush(rect, c, c, LinearGradientMode.Vertical)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [ControlPaint.Dark(c, 0.1f), ControlPaint.Light(c, 0.6f), ControlPaint.Dark(c, 0.2f)],
                Positions = [0, 0.35f, 1]
            }
        };
    }

    private static List<PointF> Zigzag(float x1, float x2, float y1, float y2, float pitch)
    {
        var points = new List<PointF>();
        float step = Math.Max(0.1f, pitch / 2);
        bool high = true;
        for (float x = x1; x < x2; x += step)
        {
            points.Add(new(x, high ? y1 : y2));
            high = !high;
        }
        points.Add(new(x2, y1));
        return points;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}