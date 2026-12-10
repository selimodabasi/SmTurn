using System.Globalization;

namespace SmTurn;

public enum RingSystem { Turk, Iso, Abd, Ingiltere, Japonya, IcCap }

/// <summary>Tek bir boy. Value: sistemdeki numara, InnerDia: iç çap (mm).</summary>
public readonly record struct RingSize(string Label, double Value, double InnerDia)
{
    public override string ToString() =>
        Label.EndsWith("mm") ? Label : $"{Label}     Ø{InnerDia.ToString("0.00", CultureInfo.CurrentCulture)}";
}

public static class RingSizes
{
    private static readonly Dictionary<RingSystem, RingSize[]> cache = new();

    public static string Name(RingSystem s) => s switch
    {
        RingSystem.Turk => "Türk / İtalyan",
        RingSystem.Iso => "Avrupa (ISO)",
        RingSystem.Abd => "ABD / Kanada",
        RingSystem.Ingiltere => "İngiltere / Avustralya",
        RingSystem.Japonya => "Japonya",
        _ => "İç Çap (mm)"
    };

    /// <summary>Numara → iç çap (mm).</summary>
    public static double ToDiameter(RingSystem s, double v) => s switch
    {
        RingSystem.Turk => (v + 40) / Math.PI,             // çevre = numara + 40
        RingSystem.Iso => v / Math.PI,                    // çevre = numara
        RingSystem.Abd => 11.63 + 0.8128 * v,             // ABD standart formülü
        RingSystem.Ingiltere => (37.83 + 1.25 * v) / Math.PI,   // A = 0, her harf +1,25 mm çevre
        RingSystem.Japonya => (38 + v) / 3,                   // JP1 = 13,0 … her numara ≈ 1/3 mm
        _ => v
    };

    public static IReadOnlyList<RingSize> List(RingSystem s)
    {
        if (cache.TryGetValue(s, out var l)) return l;

        var vals = s switch
        {
            RingSystem.Turk => Range(1, 40, 0.5),
            RingSystem.Iso => Range(40, 80, 0.5),
            RingSystem.Abd => Range(1, 16, 0.25),
            RingSystem.Ingiltere => Range(0, 28, 0.5),    // A … Z+3, yarım harflerle
            RingSystem.Japonya => Range(1, 30, 1),
            _ => Range(12, 25, 0.1)
        };

        l = vals.Select(v => new RingSize(Label(s, v), v, Math.Round(ToDiameter(s, v), 3))).ToArray();
        cache[s] = l;
        return l;
    }

    public static RingSize Nearest(RingSystem s, double innerDia) =>
        List(s).MinBy(x => Math.Abs(x.InnerDia - innerDia));

    private static IEnumerable<double> Range(double a, double b, double step)
    {
        for (int i = 0; a + i * step <= b + 1e-9; i++) yield return Math.Round(a + i * step, 3);
    }

    private static string Label(RingSystem s, double v) => s switch
    {
        RingSystem.Turk or RingSystem.Iso => v.ToString("0.#", CultureInfo.CurrentCulture),
        RingSystem.Abd => Frac(v),
        RingSystem.Ingiltere => Uk(v),
        RingSystem.Japonya => v.ToString("0"),
        _ => v.ToString("0.0", CultureInfo.CurrentCulture) + " mm"
    };

    private static string Frac(double v)
    {
        int w = (int)Math.Floor(v);
        double f = v - w;
        return w + (f < 0.01 ? "" : f < 0.3 ? "¼" : f < 0.6 ? "½" : "¾");
    }

    private static string Uk(double v)
    {
        int i = (int)Math.Floor(v);
        string b = i < 26 ? ((char)('A' + i)).ToString() : $"Z+{i - 25}";
        return b + (v - i > 0.25 ? "½" : "");
    }
}
