using System.ComponentModel;
using System.Text.Json.Serialization;
using static SmTurn.Core.Models.ToolType;

namespace SmTurn.Core.Models;

internal static class Cat
{
    public const string General = "1. Genel";
    public const string Insert = "2. Kesici Uç";
    public const string Holder = "3. Tutucu";
    public const string Cutting = "4. Kesme Verileri";
    public const string Other = "5. Diğer";
}

[TypeDescriptionProvider(typeof(ToolTypeDescriptionProvider))]
public class CuttingTool
{
    private int toolNumber = 1, offsetNumber = 1;
    private double noseRadius = 0.8, width = 3, pitch = 1.5, diameter = 10, pointAngle = 118;

    [Browsable(false)]
    public Guid Id { get; set; } = Guid.NewGuid();

    // ───────── 1. GENEL ─────────
    [Category(Cat.General), DisplayName("Takım No"), Description("Taret istasyon numarası (1-99).")]
    public int ToolNumber { get => toolNumber; set => toolNumber = Math.Clamp(value, 1, 99); }

    [Category(Cat.General), DisplayName("Ofset No"), Description("Takım ofset (geometri/aşınma) numarası (0-99).")]
    public int OffsetNumber { get => offsetNumber; set => offsetNumber = Math.Clamp(value, 0, 99); }

    [Category(Cat.General), DisplayName("T Kodu"), Description("NC programında kullanılacak takım çağrısı."), JsonIgnore]
    public string TCode => $"T{ToolNumber:00}{OffsetNumber:00}";

    [Category(Cat.General), DisplayName("Takım Adı")]
    public string Name { get; set; } = "Yeni Takım";

    [Category(Cat.General), DisplayName("Takım Tipi"), RefreshProperties(RefreshProperties.All),
     Description("Tip değiştiğinde ilgili parametreler otomatik gösterilir.")]
    public ToolType Type { get; set; } = ODTurning;

    [Category(Cat.General), DisplayName("Kesme Yönü"), AppliesTo(ODTurning, IDBoring, Grooving, Parting, Threading)]
    public ToolHand Hand { get; set; } = ToolHand.Right;

    // ───────── 2. KESİCİ UÇ ─────────
    [Category(Cat.Insert), DisplayName("Uç Kodu (ISO)"), Description("Örn: CNMG 120408-PM"),
     AppliesTo(ODTurning, IDBoring, Grooving, Parting, Threading)]
    public string InsertCode { get; set; } = "";

    [Category(Cat.Insert), DisplayName("Uç Formu"), AppliesTo(ODTurning, IDBoring)]
    public InsertShape InsertShape { get; set; } = InsertShape.C;

    [Category(Cat.Insert), DisplayName("Uç Radyüsü (mm)"), Description("Kesici uç köşe radyüsü (rε)."),
     AppliesTo(ODTurning, IDBoring, Grooving, Parting, Threading)]
    public double NoseRadius { get => noseRadius; set => noseRadius = Math.Max(0, value); }

    [Category(Cat.Insert), DisplayName("Kalite (Grade)"), Description("Örn: GC4325, KC5010")]
    public string InsertGrade { get; set; } = "";

    [Category(Cat.Insert), DisplayName("Kesme Genişliği (mm)"), AppliesTo(Grooving, Parting)]
    public double Width { get => width; set => width = Math.Max(0.1, value); }

    [Category(Cat.Insert), DisplayName("Maks. Derinlik (mm)"), Description("Ulaşılabilecek maksimum kanal/kesme derinliği."),
     AppliesTo(Grooving, Parting)]
    public double MaxDepth { get; set; } = 5;

    [Category(Cat.Insert), DisplayName("Hatve (mm)"), AppliesTo(Threading, Tapping)]
    public double Pitch { get => pitch; set => pitch = Math.Max(0.1, value); }

    [Category(Cat.Insert), DisplayName("Çap (mm)"), AppliesTo(Drilling, Tapping)]
    public double Diameter { get => diameter; set => diameter = Math.Max(0.1, value); }

    [Category(Cat.Insert), DisplayName("Uç Açısı (°)"), Description("Matkap uç açısı (genelde 118° veya 140°)."),
     AppliesTo(Drilling)]
    public double PointAngle { get => pointAngle; set => pointAngle = Math.Clamp(value, 60, 180); }

    // ───────── 3. TUTUCU ─────────
    [Category(Cat.Holder), DisplayName("Tutucu Kodu"), Description("Örn: PCLNR 2525M12")]
    public string HolderCode { get; set; } = "";

    [Category(Cat.Holder), DisplayName("Yaklaşma Açısı κr (°)"), AppliesTo(ODTurning, IDBoring)]
    public double ApproachAngle { get; set; } = 95;

    [Category(Cat.Holder), DisplayName("Sarkma Boyu (mm)"), Description("Takımın taretten çıkış uzunluğu.")]
    public double Overhang { get; set; } = 30;

    [Category(Cat.Holder), DisplayName("Min. Delik Çapı (mm)"), AppliesTo(IDBoring)]
    public double MinBoreDiameter { get; set; } = 20;

    // ───────── 4. KESME VERİLERİ ─────────
    [Category(Cat.Cutting), DisplayName("Sabit Kesme Hızı (G96)"), AppliesTo(ODTurning, IDBoring, Grooving, Parting)]
    public bool UseCss { get; set; } = true;

    [Category(Cat.Cutting), DisplayName("Kesme Hızı Vc (m/dk)")]
    public double CuttingSpeed { get; set; } = 200;

    [Category(Cat.Cutting), DisplayName("İlerleme f (mm/dev)"), AppliesTo(ODTurning, IDBoring, Grooving, Parting, Drilling)]
    public double FeedPerRev { get; set; } = 0.2;

    [Category(Cat.Cutting), DisplayName("Maks. Talaş Derinliği ap (mm)"), AppliesTo(ODTurning, IDBoring)]
    public double MaxDepthOfCut { get; set; } = 2;

    [Category(Cat.Cutting), DisplayName("Maks. Devir (dev/dk)"), Description("G50 / G92 devir sınırı.")]
    public int MaxRpm { get; set; } = 3000;

    [Category(Cat.Cutting), DisplayName("İş Mili Yönü")]
    public SpindleDirection SpindleDirection { get; set; } = SpindleDirection.CW;

    [Category(Cat.Cutting), DisplayName("Soğutma")]
    public CoolantMode Coolant { get; set; } = CoolantMode.Flood;

    // ───────── 5. DİĞER ─────────
    [Category(Cat.Other), DisplayName("Takım Ömrü (dk)")]
    public double ToolLifeMinutes { get; set; } = 15;

    [Category(Cat.Other), DisplayName("Notlar")]
    public string Notes { get; set; } = "";

    [Browsable(false), JsonIgnore]
    public string SpecSummary => Type switch
    {
        ODTurning or IDBoring => InsertShape == InsertShape.R
            ? $"R{NoseRadius:0.0#} • Yuvarlak"
            : $"R{NoseRadius:0.0#} • {InsertShape.IncludedAngle():0}°",
        Grooving or Parting => $"W{Width:0.0#} • D{MaxDepth:0.#}",
        Threading => $"P{Pitch:0.0#}",
        Drilling => $"Ø{Diameter:0.0#} • {PointAngle:0}°",
        Tapping => $"M{Diameter:0.#}×{Pitch:0.0#}",
        _ => ""
    };

    public bool Matches(string q)
    {
        bool Has(string? s) => s?.Contains(q, StringComparison.CurrentCultureIgnoreCase) == true;
        return Has(Name) || Has(InsertCode) || Has(HolderCode) || Has(TCode)
            || Has(InsertGrade) || Has(Notes) || Has(Type.GetDescription());
    }

    public CuttingTool Clone()
    {
        var c = (CuttingTool)MemberwiseClone();
        c.Id = Guid.NewGuid();
        return c;
    }

    public static CuttingTool CreateDefault(ToolType type, int number)
    {
        var t = new CuttingTool { Type = type, ToolNumber = number, OffsetNumber = number };

        switch (type)
        {
            case ODTurning:
                t.Name = "Dış Kaba Tornalama"; t.InsertCode = "CNMG 120408-PM"; t.InsertShape = InsertShape.C;
                t.NoseRadius = 0.8; t.InsertGrade = "GC4325"; t.HolderCode = "PCLNR 2525M12";
                t.ApproachAngle = 95; t.CuttingSpeed = 220; t.FeedPerRev = 0.25; t.MaxDepthOfCut = 3;
                break;
            case IDBoring:
                t.Name = "İç Çap Tornalama"; t.InsertCode = "DCMT 11T304-PF"; t.InsertShape = InsertShape.D;
                t.NoseRadius = 0.4; t.HolderCode = "S16R-SDUCR11"; t.ApproachAngle = 93; t.Overhang = 50;
                t.MinBoreDiameter = 20; t.CuttingSpeed = 180; t.FeedPerRev = 0.12; t.MaxDepthOfCut = 1.5;
                break;
            case Grooving:
                t.Name = "Dış Kanal 3 mm"; t.InsertCode = "MGMN300-M"; t.Hand = ToolHand.Neutral;
                t.Width = 3; t.MaxDepth = 6; t.NoseRadius = 0.2; t.HolderCode = "MGEHR2525-3";
                t.CuttingSpeed = 120; t.FeedPerRev = 0.08;
                break;
            case Parting:
                t.Name = "Kesme 2.5 mm"; t.InsertCode = "MGMN250-G"; t.Hand = ToolHand.Neutral;
                t.Width = 2.5; t.MaxDepth = 20; t.NoseRadius = 0.2; t.HolderCode = "MGEHR2525-2.5";
                t.CuttingSpeed = 100; t.FeedPerRev = 0.06; t.MaxRpm = 2500;
                break;
            case Threading:
                t.Name = "Dış Diş 1.5"; t.InsertCode = "16ER 1.5 ISO"; t.Pitch = 1.5; t.NoseRadius = 0.2;
                t.HolderCode = "SER2525M16"; t.CuttingSpeed = 120; t.UseCss = false;
                break;
            case Drilling:
                t.Name = "Matkap Ø10"; t.Diameter = 10; t.PointAngle = 118; t.HolderCode = "ER32 Pens";
                t.CuttingSpeed = 25; t.FeedPerRev = 0.15; t.UseCss = false; t.Overhang = 60;
                break;
            case Tapping:
                t.Name = "Kılavuz M10×1.5"; t.Diameter = 10; t.Pitch = 1.5; t.HolderCode = "Kılavuz Pensi";
                t.CuttingSpeed = 10; t.UseCss = false; t.MaxRpm = 800;
                break;
        }
        return t;
    }

    public static List<CuttingTool> CreateSampleLibrary() => new()
    {
        CreateDefault(ODTurning, 1),
        Configure(CreateDefault(ODTurning, 2), t =>
        {
            t.Name = "Dış Finiş Tornalama"; t.InsertCode = "VNMG 160404-PF"; t.InsertShape = InsertShape.V;
            t.NoseRadius = 0.4; t.HolderCode = "SVJBR 2525M16"; t.ApproachAngle = 93;
            t.CuttingSpeed = 260; t.FeedPerRev = 0.1; t.MaxDepthOfCut = 0.8;
        }),
        CreateDefault(Grooving, 3),
        CreateDefault(Threading, 4),
        CreateDefault(Parting, 5),
        CreateDefault(IDBoring, 6),
        CreateDefault(Drilling, 7),
        CreateDefault(Tapping, 8),
    };

    private static CuttingTool Configure(CuttingTool t, Action<CuttingTool> cfg) { cfg(t); return t; }
}
