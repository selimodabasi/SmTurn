using System.ComponentModel;
using System.Text.Json.Serialization;

namespace SmTurn;

public sealed partial class CamOperation
{
    [Category("3. Geometri"), DisplayName("Alın Temizleme Miktarı"),
     Description("Z0'dan Z− yönüne temizlenecek miktar. Diğer bütün işlemler bu kadar sola kayar.")]
    public double FaceAmount { get; set; } = 0.5;

    [Category("3. Geometri"), DisplayName("Parça Genişliği"),
     Description("Kesilecek parçanın boyu (temizlenmiş alından itibaren).")]
    public double PartWidth { get; set; } = 6;

    [Category("3. Geometri"), DisplayName("Takım Genişliği (takımdan)"), ReadOnly(true), JsonIgnore,
     Description("Kesme takımının genişliği. Takım Kütüphanesi'nden gelir.")]
    public double ToolWidth => ToolCatalog.Find(ToolCode) is { } t && t.Width > 0 ? t.Width : 3;

    [Category("3. Geometri"), DisplayName("Kesme Z (otomatik)"), ReadOnly(true), JsonIgnore,
     Description("−(alın temizleme + parça genişliği + takım genişliği). Takımın ayna tarafındaki köşesi.")]
    public double PartZ => Z;

    [Browsable(false), JsonIgnore] public double StartR { get; set; } = 30;
    [Browsable(false), JsonIgnore] public bool IsFacing => Tip == OpTip.AlinTemizleme;
    [Browsable(false), JsonIgnore] public bool IsParting => Tip == OpTip.Kesme;
    [Browsable(false), JsonIgnore] public bool IsFacePart => IsFacing || IsParting;

    /// <summary>Takım yolu: dış çaptan bitiş/kesme çapına dalış.</summary>
    private List<List<PathPt>> FacePartPaths()
    {
        double r = Math.Max(0, X / 2);
        double z = IsFacing ? -FaceAmount : Z;
        return [[new(z, StartR), new(z, r)]];
    }

    private IEnumerable<(List<PathPt> Pts, bool Inner)> FacePartCutProfiles()
    {
        double r = Math.Max(0, X / 2);
        if (IsFacing)
        {
            if (FaceAmount > 0)
                yield return (new List<PathPt> { new(0, r), new(-FaceAmount, r) }, false);
        }
        else
            yield return (new List<PathPt> { new(Z, r), new(Z + ToolWidth, r) }, false);
    }
}

/// <summary>Alın temizleme kayması ve kesme konumunun hesabı.</summary>
public static class FacePart
{
    public const double Clearance = 1.0;
    private static double R(double v) => Math.Round(v, 4);

    public static double FaceTotal(CamProject p) =>
        p.Operations.Where(o => o.IsFacing).Sum(o => Math.Max(0, o.FaceAmount));

    public static CamOperation? Parting(CamProject p) => p.Operations.FirstOrDefault(o => o.IsParting);

    /// <summary>CamProcess.Resolve'dan ÖNCE çağrılır.</summary>
    public static void Resolve(CamProject p)
    {
        var st = p.Stock;
        if (st is null) return;
        double face = FaceTotal(p), startR = st.OD / 2 + Clearance;

        foreach (var op in p.Operations)
        {
            if (!op.IsFacePart) continue;
            op.StartR = startR;
            op.Z = op.IsFacing
                ? R(-Math.Max(0, op.FaceAmount))
                : R(-(face + Math.Max(0.1, op.PartWidth) + op.ToolWidth));
        }
        var part = Parting(p);
        st.FeedLength = part is null ? 0 : R(face + part.PartWidth + part.ToolWidth);
    }

    /// <summary>Alın/kesme dışındaki bütün işlemleri delta kadar Z− yönüne kaydırır.</summary>
    public static void Shift(CamProject p, double delta)
    {
        if (Math.Abs(delta) < 1e-9) return;
        foreach (var op in p.Operations)
        {
            if (op.IsFacePart) continue;
            op.Z = R(op.Z - delta);
            if (op.IsGroove)
            {
                op.EnsureGrooves();
                foreach (var g in op.Grooves) g.Z = R(g.Z - delta);
            }
        }
    }

    public static void SetFaceAmount(CamProject p, CamOperation face, double v)
    {
        v = R(Math.Max(0, v));
        double d = v - face.FaceAmount;
        face.FaceAmount = v;
        Shift(p, d);
    }
}
