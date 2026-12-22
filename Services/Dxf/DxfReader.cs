using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SmTurn.Dxf;

public readonly record struct P2(double X, double Y);

public abstract record DxfSeg(string Layer);

public sealed record DxfLine(string Layer, P2 A, P2 B) : DxfSeg(Layer);

/// <summary>A0 ve Sweep radyan. Sweep &gt; 0: saat yönü tersi.</summary>
public sealed record DxfArc(string Layer, P2 C, double R, double A0, double Sweep) : DxfSeg(Layer)
{
    public P2 At(double a) => new(C.X + R * Math.Cos(a), C.Y + R * Math.Sin(a));
}

public sealed class DxfDocument
{
    public List<DxfSeg> Segments { get; } = new();
    public SortedSet<string> Layers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Warnings { get; } = new();
}

public static class DxfReader
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private sealed class Vtx { public double X, Y, B; }

    public static DxfDocument Load(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 18 && Encoding.ASCII.GetString(bytes, 0, 18) == "AutoCAD Binary DXF")
            throw new InvalidDataException("İkili (binary) DXF desteklenmiyor. Çizimi ASCII DXF olarak kaydedin.");

        string[] lines = Encoding.UTF8.GetString(bytes)
            .Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length > 0) lines[0] = lines[0].TrimStart('\uFEFF');

        var pairs = new List<(int Code, string Value)>(lines.Length / 2 + 1);
        for (int i = 0; i + 1 < lines.Length; i += 2)
        {
            string c = lines[i].Trim();
            if (c.Length == 0) continue;
            if (!int.TryParse(c, NumberStyles.Integer, Inv, out int code))
                throw new InvalidDataException($"Dosya geçerli bir ASCII DXF değil (satır {i + 1}).");
            pairs.Add((code, lines[i + 1].Trim()));
        }

        var doc = new DxfDocument();
        double scale = 1;
        string? section = null;
        var ents = new List<List<(int Code, string Value)>>();

        for (int i = 0; i < pairs.Count; i++)
        {
            var (code, val) = pairs[i];

            if (code == 0 && val == "SECTION" && i + 1 < pairs.Count && pairs[i + 1].Code == 2)
            {
                section = pairs[i + 1].Value.ToUpperInvariant();
                i++;
                continue;
            }
            if (code == 0 && val == "ENDSEC") { section = null; continue; }

            if (section == "HEADER" && code == 9 && val == "$INSUNITS")
            {
                for (int k = i + 1; k < pairs.Count && pairs[k].Code != 9 && pairs[k].Code != 0; k++)
                    if (pairs[k].Code == 70 && int.TryParse(pairs[k].Value, out int u))
                        scale = u switch { 1 => 25.4, 2 => 304.8, 5 => 10, 6 => 1000, _ => 1 };

                if (scale != 1)
                    doc.Warnings.Add($"Çizim birimi mm değil; ölçüler mm'ye çevrildi (×{scale.ToString(CultureInfo.CurrentCulture)}).");
                continue;
            }

            if (section != "ENTITIES") continue;
            if (code == 0) ents.Add(new() { (code, val) });
            else if (ents.Count > 0) ents[^1].Add((code, val));
        }

        var skipped = new Dictionary<string, int>();
        List<Vtx>? poly = null;
        string polyLayer = "0";
        bool polyClosed = false, polyFlip = false;

        P2 Pt(double x, double y) => new(x * scale, y * scale);

        foreach (var e in ents)
        {
            string type = e[0].Value.ToUpperInvariant();
            string layer = Str(e, 8, "0");

            switch (type)
            {
                case "LINE":
                    doc.Segments.Add(new DxfLine(layer, Pt(Num(e, 10), Num(e, 20)), Pt(Num(e, 11), Num(e, 21))));
                    doc.Layers.Add(layer);
                    break;

                case "ARC":
                    {
                        double cx = Num(e, 10), cy = Num(e, 20), r = Num(e, 40);
                        double s = Num(e, 50), en = Num(e, 51);
                        double sw = ((en - s) % 360 + 360) % 360;
                        if (sw < 1e-9) sw = 360;

                        double a0 = s * Math.PI / 180, swr = sw * Math.PI / 180;
                        if (Num(e, 230, 1) < 0) { cx = -cx; a0 = Math.PI - a0; swr = -swr; }

                        if (r > 1e-9)
                        {
                            doc.Segments.Add(new DxfArc(layer, Pt(cx, cy), r * scale, a0, swr));
                            doc.Layers.Add(layer);
                        }
                        break;
                    }

                case "LWPOLYLINE":
                    {
                        var v = new List<Vtx>();
                        foreach (var (c, val) in e.Skip(1))
                        {
                            if (c == 10) v.Add(new Vtx { X = D(val) });
                            else if (c == 20 && v.Count > 0) v[^1].Y = D(val);
                            else if (c == 42 && v.Count > 0) v[^1].B = D(val);
                        }
                        AddPoly(doc, layer, v, ((int)Num(e, 70) & 1) != 0, Num(e, 230, 1) < 0, scale);
                        break;
                    }

                case "POLYLINE":
                    {
                        int fl = (int)Num(e, 70);
                        if ((fl & (16 | 64)) != 0) { Count(skipped, "3B ağ (POLYLINE mesh)"); poly = null; break; }
                        poly = new List<Vtx>();
                        polyLayer = layer;
                        polyClosed = (fl & 1) != 0;
                        polyFlip = Num(e, 230, 1) < 0;
                        break;
                    }

                case "VERTEX":
                    if (poly is not null && ((int)Num(e, 70) & 16) == 0)
                        poly.Add(new Vtx { X = Num(e, 10), Y = Num(e, 20), B = Num(e, 42) });
                    break;

                case "SEQEND":
                    if (poly is not null) AddPoly(doc, polyLayer, poly, polyClosed, polyFlip, scale);
                    poly = null;
                    break;

                case "CIRCLE": Count(skipped, "daire (CIRCLE)"); break;
                case "SPLINE": Count(skipped, "spline"); break;
                case "ELLIPSE": Count(skipped, "elips"); break;
                case "INSERT": Count(skipped, "blok (INSERT)"); break;
                    // DIMENSION, TEXT, MTEXT, HATCH vb. bilerek yok sayılır.
            }
        }

        foreach (var (k, n) in skipped)
            doc.Warnings.Add($"{n} adet {k} okunmadı. Gerekirse çizimde EXPLODE ile çizgi/yaya çevirin.");

        if (doc.Segments.Count == 0)
            throw new InvalidDataException("DXF içinde çizgi, yay veya polyline bulunamadı.");

        return doc;
    }

    private static void AddPoly(DxfDocument doc, string layer, List<Vtx> v, bool closed, bool flip, double scale)
    {
        int n = v.Count;
        if (n < 2) return;

        double fx = flip ? -1 : 1;
        int count = closed ? n : n - 1;

        for (int i = 0; i < count; i++)
        {
            var a = v[i];
            var b = v[(i + 1) % n];
            var p1 = new P2(fx * a.X * scale, a.Y * scale);
            var p2 = new P2(fx * b.X * scale, b.Y * scale);
            if (FromBulge(layer, p1, p2, flip ? -a.B : a.B) is { } s) doc.Segments.Add(s);
        }
        doc.Layers.Add(layer);
    }

    private static DxfSeg? FromBulge(string layer, P2 p1, P2 p2, double bulge)
    {
        double dx = p2.X - p1.X, dy = p2.Y - p1.Y;
        double d = Math.Sqrt(dx * dx + dy * dy);
        if (d < 1e-12) return null;
        if (Math.Abs(bulge) < 1e-9) return new DxfLine(layer, p1, p2);

        double th = 4 * Math.Atan(bulge);                  // işaretli tarama açısı
        double r = d / (2 * Math.Abs(Math.Sin(th / 2)));
        double off = d / 2 / Math.Tan(th / 2);             // kiriş ortasından merkeze (işaretli)
        double ux = dx / d, uy = dy / d;

        var c = new P2((p1.X + p2.X) / 2 - uy * off, (p1.Y + p2.Y) / 2 + ux * off);
        double a0 = Math.Atan2(p1.Y - c.Y, p1.X - c.X);
        return new DxfArc(layer, c, r, a0, th);
    }

    private static double D(string s) =>
        double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : 0;

    private static double Num(List<(int Code, string Value)> e, int code, double def = 0)
    {
        for (int i = 1; i < e.Count; i++) if (e[i].Code == code) return D(e[i].Value);
        return def;
    }

    private static string Str(List<(int Code, string Value)> e, int code, string def)
    {
        for (int i = 1; i < e.Count; i++) if (e[i].Code == code) return e[i].Value;
        return def;
    }

    private static void Count(Dictionary<string, int> d, string k) =>
        d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1;
}
