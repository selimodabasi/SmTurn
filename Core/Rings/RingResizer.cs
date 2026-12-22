namespace SmTurn;

/// <summary>Projeye kaydedilen Kolay Mod ayarı.</summary>
public sealed class RingSettings
{
    public bool Enabled { get; set; }
    public RingSystem System { get; set; } = RingSystem.Turk;
}

/// <summary>
/// Boy değişimi: bütün çaplar Δd kadar KAYAR (derinlik, pah, radüs sabit).
/// Genişlik değişimi: Z konumları ve kanal genişlikleri ORANLA değişir
/// (halkada halka genişliği, çubuk/boruda Kesme işleminin parça genişliği).
/// </summary>
public static class RingResizer
{
    private static double R(double v) => Math.Round(v, 4);

    private static void SetOD(CamStock s, double v) { if (s.IsRing) s.RingOuter = v; else s.Diameter = v; }
    private static void SetID(CamStock s, double v) { if (s.IsRing) s.RingInner = v; else s.Bore = v; }

    /// <summary>Kolay Mod'daki genişlik. 0 = düzenlenemez.</summary>
    public static double RingWidthOf(CamProject p) =>
        p.Stock is { IsRing: true } s ? s.RingWidth : FacePart.Parting(p)?.PartWidth ?? 0;

    /// <summary>Bitmiş parçanın en dar iç çapı (kumpasla ölçülen boy). Delik yoksa 0.</summary>
    public static double MeasureInnerDia(CamProject p, ProcessResult res)
    {
        var m = res.After.Count > 0 ? res.After[^1] : res.Raw;
        double len = p.Stock?.Len ?? 0;
        if (len <= 0 || m is null) return 0;

        // Çubuk/boruda yalnız parça bölgesi ölçülür
        double zLo = -len, zHi = 0;
        if (p.Stock is { IsRing: false } && FacePart.Parting(p) is { } part)
        {
            zHi = -FacePart.FaceTotal(p);
            zLo = zHi - part.PartWidth;
        }
        double lo = Math.Max(zLo, m.ZMin) + m.Step;
        double hi = Math.Min(zHi, m.ZMax) - m.Step;
        if (hi <= lo) return 0;

        double min = double.MaxValue;
        for (double z = lo; z <= hi; z += m.Step) min = Math.Min(min, m.InnerAt(z));
        return min > 0 && min < double.MaxValue ? Math.Round(2 * min, 3) : 0;
    }

    public static bool ApplyInnerDia(CamProject p, ProcessResult res, double target)
    {
        var st = p.Stock;
        if (st is null) return false;

        double cur = MeasureInnerDia(p, res);
        if (cur <= 0) return false;

        double d = Math.Round(target - cur, 4);
        if (Math.Abs(d) < 1e-4) return true;
        if (st.OD + d <= 0.1) return false;
        if (st.ID > 0 && st.ID + d <= 0.1) return false;

        SetOD(st, R(st.OD + d));
        if (st.ID > 0) SetID(st, R(st.ID + d));

        foreach (var op in p.Operations)
        {
            if (op.IsAxial) continue;                         // matkap/kılavuz: çap takımdan
            if (op.IsFacePart && op.X <= 0) continue;         // dolu çubukta merkeze kadar kalsın
            op.X = R(Math.Max(0, op.X + d));
            op.MirrorX = R(Math.Max(0, op.MirrorX + d));
            if (op.IsGroove)
            {
                op.EnsureGrooves();
                foreach (var g in op.Grooves) g.X = R(Math.Max(0, g.X + d));
            }
        }
        return true;
    }

    public static bool ApplyWidth(CamProject p, double newW)
    {
        var st = p.Stock;
        if (st is null || newW <= 0) return false;

        var part = FacePart.Parting(p);
        double zR, w0;                       // zR: temizlenmiş sağ alın, w0: eski genişlik
        if (st.IsRing) { zR = -FacePart.FaceTotal(p); w0 = st.RingWidth; }
        else if (part is not null) { zR = -FacePart.FaceTotal(p); w0 = part.PartWidth; }
        else return false;
        if (w0 <= 0) return false;

        double k = newW / w0;
        if (Math.Abs(k - 1) < 1e-6) return true;
        double dW = newW - w0;
        double zL = zR - w0;                 // eski sol alın

        // Parça içi oranla; sağ alın dışı sabit; sol alın dışı sol alınla birlikte kayar
        double Map(double z) =>
            z >= zR ? z
          : z <= zL ? z - dW
          : zR + (z - zR) * k;

        if (st.IsRing) st.RingWidth = R(newW); else part!.PartWidth = R(newW);

        foreach (var op in p.Operations)
        {
            if (op.IsFacePart) continue;                      // alın / kesme kendi hesaplanır

            if (op.IsCorner)
            {
                // Position() ile aynı tanım: ayna köşe = Z + CornerZDir * MirrorDistance
                double nz = Map(op.Z);
                double nm = Map(op.Z + op.CornerZDir * op.MirrorDistance);
                op.Z = R(nz);
                op.MirrorDistance = R(Math.Abs(nm - nz));
                continue;
            }

            if (op.IsGroove)
            {
                op.EnsureGrooves();
                foreach (var g in op.Grooves)
                {
                    g.Z = R(Map(g.Z));
                    g.Width = R(Math.Max(0.1, g.Width * k));  // mevcut davranış korundu
                }
                op.MirrorDistance = R(op.MirrorDistance * k);
                continue;                                     // op.Z/Length: PositionGrooves yeniden yazar
            }

            // Tornalama, diş, delme: iki ucu ayrı dönüştür, uzunluğu yeniden hesapla
            double n1 = Map(op.Z);
            double n2 = Map(op.Z + op.ZSign * op.Length);
            op.Z = R(n1);
            op.Length = R(Math.Abs(n2 - n1));
            op.MirrorDistance = R(op.MirrorDistance * k);
        }
        return true;
    }

}
