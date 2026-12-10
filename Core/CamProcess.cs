namespace SmTurn;

/// <summary>Kalan malzeme: Z boyunca örneklenmiş dış ve iç yarıçap profili.</summary>
public sealed class StockModel
{
    public double ZMin { get; }
    public double ZMax { get; }
    public double Step { get; }
    public double[] Outer { get; }
    public double[] Inner { get; }
    public int Count => Outer.Length;

    private StockModel(double zMin, double zMax, int n)
    {
        ZMin = zMin; ZMax = zMax; Step = (zMax - zMin) / n;
        Outer = new double[n]; Inner = new double[n];
    }

    public static StockModel From(CamStock st)
    {
        double L = Math.Max(0.01, st.Len);
        int n = (int)Math.Clamp(L / 0.02, 400, 5000);
        var m = new StockModel(-L, 0, n);
        Array.Fill(m.Outer, st.OD / 2);
        Array.Fill(m.Inner, Math.Max(0, st.ID / 2));
        return m;
    }

    public StockModel Clone()
    {
        var m = new StockModel(ZMin, ZMax, Count);
        Outer.CopyTo(m.Outer, 0);
        Inner.CopyTo(m.Inner, 0);
        return m;
    }

    public double ZAt(int i) => ZMin + (i + 0.5) * Step;
    private int Idx(double z) => Math.Clamp((int)Math.Floor((z - ZMin) / Step), 0, Count - 1);
    public double OuterAt(double z) => Outer[Idx(z)];
    public double InnerAt(double z) => Inner[Idx(z)];

    /// <summary>Profile göre malzemeyi kaldırır. inner=false: dıştan, true: içten.</summary>
    public void Cut(IReadOnlyList<PathPt> pts, bool inner)
    {
        for (int k = 0; k < pts.Count - 1; k++)
        {
            var a = pts[k]; var b = pts[k + 1];
            double z1 = Math.Min(a.Z, b.Z), z2 = Math.Max(a.Z, b.Z);
            if (z2 - z1 < 1e-9) continue;

            int i1 = Math.Max(0, (int)Math.Ceiling((z1 - ZMin) / Step - 0.5));
            int i2 = Math.Min(Count - 1, (int)Math.Floor((z2 - ZMin) / Step - 0.5));
            for (int i = i1; i <= i2; i++)
            {
                double r = a.R + (b.R - a.R) * (ZAt(i) - a.Z) / (b.Z - a.Z);
                if (inner) { if (r > Inner[i]) Inner[i] = r; }
                else if (r < Outer[i]) Outer[i] = Math.Max(0, r);
            }
        }
    }
}

public sealed class ProcessResult
{
    public required StockModel Raw { get; init; }
    public List<StockModel> After { get; } = new();
    public StockModel Before(int i) => i <= 0 ? Raw : After[i - 1];
    public StockModel Final => After.Count > 0 ? After[^1] : Raw;
}

/// <summary>Operasyonları sırayla uygular; her işlemi kalan malzemeye göre konumlar.</summary>
/// <summary>Operasyonları sırayla uygular; her işlemi kalan malzemeye göre konumlar.</summary>
public static class CamProcess
{
    public static ProcessResult Resolve(CamProject project)
    {
        var st = project.Stock ?? new CamStock();
        var cur = StockModel.From(st);
        var res = new ProcessResult { Raw = cur };

        foreach (var op in project.Operations)
        {
            var tool = ToolCatalog.Find(op.ToolCode);
            if (tool is not null) op.Spindle = ToolCatalog.SpindleOf(tool);   // iş mili her zaman takımdan
            if (op.IsAxial && tool is { Diameter: > 0 }) op.X = tool.Diameter;   // delik = takım çapı

            op.FaceRight = 0;
            op.FaceLeft = -st.Len;
            Position(op, cur);

            var next = cur.Clone();
            foreach (var (pts, inner) in op.CutProfiles()) next.Cut(pts, inner);
            res.After.Add(next);
            cur = next;
        }
        return res;
    }

    private static double Surface(StockModel m, double z, bool inner, int zDir = 0)
    {
        double zs = Math.Clamp(z + zDir * m.Step, m.ZMin + m.Step * 0.5, m.ZMax - m.Step * 0.5);
        return inner ? m.InnerAt(zs) : m.OuterAt(zs);
    }

    /// <summary>[z1, z2] aralığındaki yüzey: dışta en büyük, içte en küçük yarıçap.</summary>
    private static double SurfaceOver(StockModel m, double z1, double z2, bool inner)
    {
        double best = inner ? double.MaxValue : 0;
        int n = Math.Max(2, (int)((z2 - z1) / m.Step));
        for (int k = 0; k <= n; k++)
        {
            double z = Math.Clamp(z1 + (z2 - z1) * k / n, m.ZMin + m.Step / 2, m.ZMax - m.Step / 2);
            double v = inner ? m.InnerAt(z) : m.OuterAt(z);
            best = inner ? Math.Min(best, v) : Math.Max(best, v);
        }
        return best;
    }

    private static void Position(CamOperation op, StockModel m)
    {
        bool auto = op.AutoPosition && op.HasAuto;

        if (op.IsGroove)
        {
            PositionGrooves(op, m, auto);
        }
        else if (op.IsThread)
        {
            if (auto) op.X = R4(2 * Surface(m, op.Z + op.ZSign * op.Length / 2, op.IsInner));
        }
        else if (op.IsCorner)
        {
            if (auto) op.X = R4(2 * Surface(m, op.Z, op.IsInner, op.CornerZDir));
            double mz = op.Z + op.CornerZDir * op.MirrorDistance;
            op.MirrorX = auto ? R4(2 * Surface(m, mz, op.IsInner, -op.CornerZDir)) : op.X;
        }
    }

    private static void PositionGrooves(CamOperation op, StockModel m, bool auto)
    {
        op.EnsureGrooves();
        foreach (var g in op.Grooves)
        {
            double s = SurfaceOver(m, g.Left, g.Right, op.IsInner);
            g.SurfaceR = s;
            if (auto) g.X = R4(2 * (op.IsInner ? s + g.Depth : Math.Max(0, s - g.Depth)));
        }

        // Eski kodla uyum: ilk kanalın değerleri operasyona yansır (takım çizimi, durum çubuğu)
        var f = op.Grooves[0];
        op.Z = f.Z; op.Length = f.Width; op.Depth = f.Depth; op.X = f.X; op.SurfaceR = f.SurfaceR;
    }

    private static double R4(double v) => Math.Round(v, 4);
}

