using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Serialization;

namespace SmTurn;

// ====================================================================
//  ENUM'LAR
// ====================================================================
[TypeConverter(typeof(EnumDescConverter))]
public enum OpTip
{
    [Description("Dış Tornalama")] DisTorna,
    [Description("İç Tornalama")] IcTorna,
    [Description("Pah / Radüs")] KoseIsleme,
    [Description("Dış Kanal")] DisKanal,
    [Description("İç Kanal")] IcKanal,
    [Description("Dış Diş")] DisDisAcma,
    [Description("İç Diş")] IcDisAcma,
    [Description("Delme (Matkap)")] Delme,
    [Description("Kılavuz")] Kilavuz,
    [Description("Alın Temizleme")] AlinTemizleme,
    [Description("Kesme")] Kesme
}

[TypeConverter(typeof(EnumDescConverter))]
public enum MilYonu { [Description("M03")] M03, [Description("M04")] M04 }

[TypeConverter(typeof(EnumDescConverter))]
public enum ZYonu
{
    [Description("Sağdan sola (Z−)")] ZEksi,
    [Description("Soldan sağa (Z+)")] ZArti
}

[TypeConverter(typeof(EnumDescConverter))]
public enum ProfilTipi
{
    [Description("Bombeli (dışbükey)")] Bombeli,
    [Description("Çukur (içbükey)")] Cukur
}

[TypeConverter(typeof(EnumDescConverter))]
public enum KoseKonumu
{
    [Description("Dış çap - ön yüz")] DisOn,
    [Description("Dış çap - arka yüz")] DisArka,
    [Description("İç çap - ön yüz")] IcOn,
    [Description("İç çap - arka yüz")] IcArka
}

[TypeConverter(typeof(EnumDescConverter))]
public enum KoseTipi { [Description("Pah")] Pah, [Description("Radüs")] Radus }

[TypeConverter(typeof(EnumDescConverter))]
public enum StokTipi
{
    [Description("Çubuk malzeme")] Cubuk,
    [Description("Halka / Alyans")] Halka
}

// ====================================================================
//  GEOMETRİ
// ====================================================================
/// <summary>Z ve yarıçap (R ≥ 0).</summary>
public readonly record struct PathPt(double Z, double R);

public readonly record struct ArcInfo(double Z1, double R1, double Z2, double R2,
                                      double Zc, double Rc, double Radius,
                                      double ZMid, double RMid)
{
    /// <summary>Z sağa, X yukarı bakarken saat yönü tersi mi? (G3)</summary>
    public bool Ccw => (Z1 - Zc) * (RMid - Rc) - (R1 - Rc) * (ZMid - Zc) > 0;
}

/// <summary>Tek köşe: yüz Z'si, köşe yarıçapı, malzemenin Z yönü ve radyal yönü.</summary>
public readonly record struct CornerSpec(double Z, double Rc, int ZDir, int RDir);

// ====================================================================
//  OPERASYON
// ====================================================================
[TypeConverter(typeof(FilteredObjectConverter))]
public sealed partial class CamOperation : IPropertyFilter
{
    // ---------- 1. Genel ----------
    [Category("1. Genel"), DisplayName("Ad")]
    public string Name { get; set; } = "";

    [Category("1. Genel"), DisplayName("Operasyon Tipi"), RefreshProperties(RefreshProperties.All)]
    public OpTip Tip { get; set; } = OpTip.DisTorna;

    [Category("1. Genel"), DisplayName("Takım"), RefreshProperties(RefreshProperties.All),
     Description("Takım kütüphanesinden T kodu. İş mili yönü ve kesme yönü takımdan alınır."),
     TypeConverter(typeof(ToolCodeConverter))]
    public string ToolCode { get; set; } = "";

    // ---------- 2. Kesim ----------
    [Category("2. Kesim"), DisplayName("İş Mili Yönü (takımdan)"), ReadOnly(true),
     Description("Seçili takımdan alınır. Değiştirmek için Takım Kütüphanesi'nde takımın iş mili yönünü değiştirin.")]
    public MilYonu Spindle { get; set; } = MilYonu.M03;

    [Category("2. Kesim"), DisplayName("Kesme Yönü"), Description("Z ilerleme yönü.")]
    public ZYonu CutDir { get; set; } = ZYonu.ZEksi;

    [Category("2. Kesim"), DisplayName("Devir S (dev/dk)")]
    public int Speed { get; set; } = 1200;

    [Category("2. Kesim"), DisplayName("İlerleme F / Adım"), Description("mm/dev. Diş/kılavuzda hatve.")]
    public double Feed { get; set; } = 0.2;

    // ---------- 3. Geometri ----------
    [Category("3. Geometri"), DisplayName("Otomatik Konum"), RefreshProperties(RefreshProperties.All),
     Description("Açık: X çapı önceki işlemlerden KALAN malzemeye göre hesaplanır.")]
    public bool AutoPosition { get; set; } = true;

    [Category("3. Geometri"), DisplayName("X Çap (Ø)"),
     Description("Tornalama: son çap. Kanal: dip çapı. Pah/Radüs: köşe çapı. Alın: bitiş çapı. Kesme: kesme çapı.")]
    public double X { get; set; }

    [Category("3. Geometri"), DisplayName("X Çap (Ø) - otomatik"), ReadOnly(true), JsonIgnore]
    public double XAuto => X;

    [Category("3. Geometri"), DisplayName("Z Başlangıç"),
     Description("Kanal: kanal ortası. Pah/Radüs: köşenin bulunduğu yüzün Z konumu.")]
    public double Z { get; set; }

    [Category("3. Geometri"), DisplayName("Boy / Kanal Genişliği")]
    public double Length { get; set; } = 20;

    [Category("3. Geometri"), DisplayName("Derinlik"),
     Description("Tornalama: paso derinliği. Kanal: kalan yüzeyden derinlik. Diş: diş derinliği. Alın: paso.")]
    public double Depth { get; set; } = 1;

    [Category("3. Geometri"), DisplayName("Z Bitiş"), JsonIgnore]
    public double ZEnd => IsGroove || IsCorner || IsFacePart ? Z : Z + ZSign * Length;

    // ---------- 4. Profil ----------
    [Category("4. Profil"), DisplayName("Profil Radüsü (R)"),
     Description("0 = düz tornalama. > 0 ise yay. R en az boy/2 olmalı.")]
    public double ProfileRadius { get; set; }

    [Category("4. Profil"), DisplayName("Profil Tipi")]
    public ProfilTipi ProfileType { get; set; } = ProfilTipi.Bombeli;

    // ---------- 4. Köşe ----------
    [Category("4. Köşe"), DisplayName("Köşe"), RefreshProperties(RefreshProperties.All)]
    public KoseKonumu Corner { get; set; } = KoseKonumu.DisOn;

    [Category("4. Köşe"), DisplayName("İşlem"), RefreshProperties(RefreshProperties.All)]
    public KoseTipi CornerType { get; set; } = KoseTipi.Pah;

    [Category("4. Köşe"), DisplayName("Ölçü"), Description("Pah: Z kenar boyu. Radüs: yarıçap.")]
    public double CornerSize { get; set; } = 1;

    [Category("4. Köşe"), DisplayName("Pah Açısı (°)"), Description("Z eksenine göre. 45° = eşit kenar.")]
    public double ChamferAngle { get; set; } = 45;

    [Category("4. Köşe"), DisplayName("Aynala"), RefreshProperties(RefreshProperties.All),
     Description("Aynı pah/radüsü belirtilen mesafedeki karşı köşeye de uygular.")]
    public bool Mirror { get; set; }

    [Category("4. Köşe"), DisplayName("Ayna Mesafesi"),
     Description("İlk köşeden aynalanan köşeye Z mesafesi (örn. halka genişliği).")]
    public double MirrorDistance { get; set; } = 10;

    // ---------- Çalışma zamanı (CamProcess doldurur) ----------
    [Browsable(false), JsonIgnore] public double SurfaceR { get; set; }
    [Browsable(false), JsonIgnore] public double MirrorX { get; set; }

    // ---------- Hesaplanan ----------
    [Browsable(false), JsonIgnore] public bool IsAxial => Tip is OpTip.Delme or OpTip.Kilavuz;
    [Browsable(false), JsonIgnore] public bool IsGroove => Tip is OpTip.DisKanal or OpTip.IcKanal;
    [Browsable(false), JsonIgnore] public bool IsThread => Tip is OpTip.DisDisAcma or OpTip.IcDisAcma;
    [Browsable(false), JsonIgnore] public bool IsTurning => Tip is OpTip.DisTorna or OpTip.IcTorna;
    [Browsable(false), JsonIgnore] public bool IsCorner => Tip == OpTip.KoseIsleme;
    [Browsable(false), JsonIgnore] public bool HasAuto => IsCorner || IsGroove || IsThread;

    [Browsable(false), JsonIgnore]
    public bool IsInner => Tip is OpTip.IcTorna or OpTip.IcKanal or OpTip.IcDisAcma
                           || (IsCorner && Corner is KoseKonumu.IcOn or KoseKonumu.IcArka);

    /// <summary>Üstten kesim mi? Dış: M04, İç: M03.</summary>
    [Browsable(false), JsonIgnore]
    public bool FromAbove => !IsAxial && (IsInner ? Spindle == MilYonu.M03 : Spindle == MilYonu.M04);

    [Browsable(false), JsonIgnore]
    public int CornerZDir => Corner is KoseKonumu.DisOn or KoseKonumu.IcOn ? -1 : 1;

    [Browsable(false), JsonIgnore]
    public int CornerRDir => Corner is KoseKonumu.DisOn or KoseKonumu.DisArka ? -1 : 1;

    [Browsable(false), JsonIgnore]
    public int ZSign => IsAxial ? -1 : IsCorner ? CornerZDir : CutDir == ZYonu.ZEksi ? -1 : 1;

    [Browsable(false), JsonIgnore]
    public double Side => IsAxial ? 0 : FromAbove ? 1 : -1;

    [Browsable(false), JsonIgnore]
    public string SideText => IsAxial ? "Eksen" : FromAbove ? "Üstten" : "Alttan";

    [Browsable(false), JsonIgnore]
    public double EffectiveProfileRadius =>
        !IsTurning || ProfileRadius <= 0 || Length <= 0 ? 0 : Math.Max(ProfileRadius, Length / 2);

    private int ProfileDir => (IsInner, ProfileType) switch
    {
        (false, ProfilTipi.Bombeli) => -1,
        (false, ProfilTipi.Cukur) => 1,
        (true, ProfilTipi.Bombeli) => 1,
        _ => -1
    };

    // ================================================================
    //  GEOMETRİ
    // ================================================================
    public ArcInfo? TurnArc()
    {
        double R = EffectiveProfileRadius;
        if (R <= 0) return null;
        double h = Length / 2, sag = R - Math.Sqrt(Math.Max(0, R * R - h * h));
        double r = X / 2, zm = Z + ZSign * h;
        int dir = ProfileDir;
        double rEdge = r + dir * sag;
        return new ArcInfo(Z, rEdge, ZEnd, rEdge, zm, r + dir * R, R, zm, r);
    }

    /// <summary>Asıl köşe ve (varsa) aynalanmış köşe.</summary>
    public List<CornerSpec> CornerSpecs()
    {
        var list = new List<CornerSpec> { new(Z, X / 2, CornerZDir, CornerRDir) };
        if (Mirror && MirrorDistance > 0)
        {
            double mx = AutoPosition ? MirrorX : X;
            list.Add(new(Z + CornerZDir * MirrorDistance, mx / 2, -CornerZDir, CornerRDir));
        }
        return list;
    }

    public ArcInfo? CornerArcOf(CornerSpec c)
    {
        if (CornerType != KoseTipi.Radus || CornerSize <= 0) return null;
        double s = CornerSize, k = Math.Sqrt(0.5);
        double zc = c.Z + c.ZDir * s, rcen = c.Rc + c.RDir * s;
        return new ArcInfo(c.Z, rcen, zc, c.Rc, zc, rcen, s, zc - c.ZDir * s * k, rcen - c.RDir * s * k);
    }

    public List<PathPt> CornerPath(CornerSpec c, int seg = 32)
    {
        double s = Math.Max(0, CornerSize);
        if (s <= 0) return [new(c.Z, c.Rc)];
        if (CornerArcOf(c) is ArcInfo a) return SampleArc(a, seg);
        double cr = s * Math.Tan(Math.Clamp(ChamferAngle, 1, 89) * Math.PI / 180);
        return [new(c.Z, Math.Max(0, c.Rc + c.RDir * cr)), new(c.Z + c.ZDir * s, c.Rc)];
    }

    /// <summary>Takım yolları (aynalı pahta iki ayrı yol olur).</summary>
    public List<List<PathPt>> BuildPaths(int seg = 32)
    {
        double r = X / 2;
        if (IsAxial) return [[new(Z, 0), new(ZEnd, 0)]];
        if (IsFacePart) return FacePartPaths();
        if (IsGroove) return GroovePaths();

        if (IsCorner) return CornerSpecs().Select(c => CornerPath(c, seg)).ToList();
        if (TurnArc() is ArcInfo a) return [SampleArc(a, seg)];
        return [[new(Z, r), new(ZEnd, r)]];
    }

    /// <summary>Malzemeden kaldırılacak sınır profilleri (Inner = iç yüzey).</summary>
    public IEnumerable<(List<PathPt> Pts, bool Inner)> CutProfiles()
    {
        double r = X / 2;
        switch (Tip)
        {
            case OpTip.DisKanal:
            case OpTip.IcKanal:
                foreach (var gp in GrooveCutProfiles()) yield return gp;
                break;

            case OpTip.AlinTemizleme:
            case OpTip.Kesme:
                foreach (var fp in FacePartCutProfiles()) yield return fp;
                break;

            case OpTip.Delme:
                yield return (new List<PathPt> { new(Z, r), new(ZEnd, r) }, true);
                break;
            case OpTip.Kilavuz:
                double rm = Math.Max(0, r - 0.54 * Feed);
                yield return (new List<PathPt> { new(Z, rm), new(ZEnd, rm) }, true);
                break;
            default:
                foreach (var p in BuildPaths(64)) yield return (p, IsInner);
                break;
        }
    }

    public static List<PathPt> SampleArc(ArcInfo a, int n)
    {
        double a1 = Math.Atan2(a.R1 - a.Rc, a.Z1 - a.Zc);
        double a2 = Math.Atan2(a.R2 - a.Rc, a.Z2 - a.Zc);
        double am = Math.Atan2(a.RMid - a.Rc, a.ZMid - a.Zc);
        double d = Norm(a2 - a1), dm = Norm(am - a1);
        bool inside = d >= 0 ? dm >= 0 && dm <= d : dm <= 0 && dm >= d;
        if (!inside) d += d >= 0 ? -2 * Math.PI : 2 * Math.PI;

        n = Math.Max(2, n);
        var list = new List<PathPt>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            double t = a1 + d * i / n;
            list.Add(new PathPt(a.Zc + a.Radius * Math.Cos(t), Math.Max(0, a.Rc + a.Radius * Math.Sin(t))));
        }
        return list;

        static double Norm(double x)
        {
            while (x <= -Math.PI) x += 2 * Math.PI;
            while (x > Math.PI) x -= 2 * Math.PI;
            return x;
        }
    }

    public bool ShowProperty(string n) => n switch
    {
        nameof(ProfileRadius) or nameof(ProfileType) => IsTurning,
        nameof(Corner) or nameof(CornerType) or nameof(CornerSize) or nameof(Mirror) => IsCorner,
        nameof(MirrorDistance) => IsCorner && Mirror,
        nameof(ChamferAngle) => IsCorner && CornerType == KoseTipi.Pah,
        nameof(GrooveCount) => IsGroove,
        nameof(AutoPosition) => HasAuto,
        nameof(X) => !IsGroove && !IsAxial && !(HasAuto && AutoPosition),
        nameof(XAuto) => !IsGroove && !IsAxial && HasAuto && AutoPosition,
        nameof(ToolDiameter) => IsAxial,

        nameof(FaceAmount) => IsFacing,
        nameof(PartWidth) or nameof(ToolWidth) or nameof(PartZ) => IsParting,

        nameof(Z) => !IsGroove && !IsFacePart,
        nameof(CutDir) => !IsAxial && !IsCorner && !IsGroove && !IsFacePart,
        nameof(Length) => !IsCorner && !IsGroove && !IsFacePart,
        nameof(Depth) => !IsAxial && !IsCorner && !IsGroove && !IsParting,
        nameof(ZEnd) => !IsGroove && !IsCorner && !IsFacePart,
        _ => true
    };

    public override string ToString() => Name;
}

// ====================================================================
//  HAM MALZEME
// ====================================================================
[TypeConverter(typeof(FilteredObjectConverter))]
public sealed class CamStock : IPropertyFilter
{
    [Category("1. Tip"), DisplayName("Malzeme Tipi"), RefreshProperties(RefreshProperties.All)]
    public StokTipi Kind { get; set; } = StokTipi.Cubuk;

    [Category("2. Çubuk"), DisplayName("Çap (Ø)")] public double Diameter { get; set; } = 50;
    [Category("2. Çubuk"), DisplayName("Boy")] public double Length { get; set; } = 100;
    [Category("2. Çubuk"), DisplayName("İç Delik Çapı"), Description("0 = dolu, > 0 = boru")] public double Bore { get; set; }
    [Category("2. Çubuk"), DisplayName("Bağlama Boyu")] public double ClampLength { get; set; } = 20;

    [Category("2. Çubuk"), DisplayName("Boru Sürme"), RefreshProperties(RefreshProperties.All),
     Description("Açık: her parça kesildikten sonra malzeme dayama takımına (Z0) kadar otomatik sürülür.")]
    public bool BarFeed { get; set; }

    [Category("2. Çubuk"), DisplayName("Dayama Takımı"), TypeConverter(typeof(ToolCodeConverter)),
     Description("Arkasında sensör bulunan boru dayama takımının T kodu.")]
    public string StopToolCode { get; set; } = "";

    [Category("2. Çubuk"), DisplayName("Sürme Miktarı (otomatik)"), ReadOnly(true), JsonIgnore,
     Description("Alın temizleme + parça genişliği + kesme takımı genişliği.")]
    public double FeedLength { get; set; }

    [Category("2. Halka"), DisplayName("Dış Çap (Ø)")] public double RingOuter { get; set; } = 22;
    [Category("2. Halka"), DisplayName("İç Çap (Ø)")] public double RingInner { get; set; } = 17;
    [Category("2. Halka"), DisplayName("Genişlik")] public double RingWidth { get; set; } = 6;

    [Category("3. Genel"), DisplayName("Malzeme")] public string Material { get; set; } = "Çelik";

    [Browsable(false), JsonIgnore] public bool IsRing => Kind == StokTipi.Halka;
    [Browsable(false), JsonIgnore] public bool BarFeedActive => !IsRing && BarFeed;
    [Browsable(false), JsonIgnore] public double OD => IsRing ? RingOuter : Diameter;
    [Browsable(false), JsonIgnore] public double ID => IsRing ? RingInner : Bore;
    [Browsable(false), JsonIgnore] public double Len => IsRing ? RingWidth : Length;

    public bool ShowProperty(string n) => n switch
    {
        nameof(Diameter) or nameof(Length) or nameof(Bore) or nameof(ClampLength) or nameof(BarFeed) => !IsRing,
        nameof(StopToolCode) or nameof(FeedLength) => !IsRing && BarFeed,
        nameof(RingOuter) or nameof(RingInner) or nameof(RingWidth) => IsRing,
        _ => true
    };

    public override string ToString() => "Ham Malzeme";
}

public sealed class CamProject
{
    public CamStock Stock { get; set; } = new();
    public List<CamOperation> Operations { get; set; } = new();
    public RingSettings Ring { get; set; } = new();

    /// <summary>Bitmiş parçanın PNG görseli (base64). Kaydederken güncellenir.</summary>
    [JsonPropertyOrder(100)]
    public string? Preview { get; set; }
}

// ====================================================================
//  PROPERTYGRID YARDIMCILARI
// ====================================================================
public interface IPropertyFilter { bool ShowProperty(string propertyName); }

public sealed class FilteredObjectConverter : TypeConverter
{
    public override bool GetPropertiesSupported(ITypeDescriptorContext? context) => true;

    public override PropertyDescriptorCollection GetProperties(
    ITypeDescriptorContext? context, object value, Attribute[]? attributes)
    {
        IEnumerable<PropertyDescriptor> all =
            TypeDescriptor.GetProperties(value, attributes ?? [], true).Cast<PropertyDescriptor>();
        if (value is IPropertyFilter f) all = all.Where(p => f.ShowProperty(p.Name));
        if (value is IExtraProperties x) all = all.Concat(x.GetExtraProperties());
        return new PropertyDescriptorCollection(all.ToArray());
    }
}

internal static class CamUi
{
    public static string EnumText(Enum v)
    {
        var f = v.GetType().GetField(v.ToString());
        return f?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? v.ToString();
    }
}

public sealed class EnumDescConverter(Type type) : EnumConverter(type)
{
    public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture,
                                      object? value, Type destinationType)
    {
        if (destinationType == typeof(string) && value is Enum e) return CamUi.EnumText(e);
        return base.ConvertTo(context, culture, value, destinationType);
    }

    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        if (value is string s)
            foreach (Enum e in Enum.GetValues(EnumType))
                if (CamUi.EnumText(e) == s) return e;
        return base.ConvertFrom(context, culture, value);
    }
}

public sealed class ToolCodeConverter : StringConverter
{
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => false;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) =>
        new(ToolCatalog.Tools.Select(t => t.TCode).Distinct().ToArray());
}
