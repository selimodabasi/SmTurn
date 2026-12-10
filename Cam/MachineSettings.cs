using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmTurn;

public enum XYerlesim { HepsiPozitif, M03Pozitif_M04Negatif, M03Negatif_M04Pozitif }
public enum RadyusTelafisi { CAM, G41_G42 }
public enum KabaIsleme { G71_Cevrimi, CAM_Pasolari }
public enum BoruSurmeYeri { ProgramBasi, ProgramSonu }
public enum ProgramSonKodu { M30, M99 }

/// <summary>Makine ve program ayarları. %AppData%\SmTurn\settings.json içinde saklanır.</summary>
public sealed class MachineSettings
{
    // ---------------- 1. Genel ----------------
    [Category("1. Genel"), DisplayName("Operatör adı"), Description("G-kod başlığına yazılır.")]
    public string Operator { get; set; } = "";

    [Category("1. Genel"), DisplayName("Program numarası"), Description("1–9999. Örn. 1 → O0001")]
    public int ProgramNumber { get; set; } = 1;

    [Category("1. Genel"), DisplayName("Post (kontrol ünitesi)"), TypeConverter(typeof(PostNameConverter)),
     Description("Posts klasöründeki tanımlardan biri. Yeni makine için klasöre yeni bir .json post dosyası eklenir.")]
    public string PostName { get; set; } = "Fanuc 0-T";

    [Category("1. Genel"), DisplayName("Program sonu"),
     Description("M30: program biter. M99: program başa döner (boru sürmeli seri üretim).")]
    public ProgramSonKodu EndCode { get; set; } = ProgramSonKodu.M30;

    // ---------------- 2. Güvenli mesafe ----------------
    [Category("2. Güvenli Mesafe"), DisplayName("Güvenli X (çap)"),
     Description("Program başı/sonu ve takım değiştirme konumu, çap (mm).")]
    public double SafeX { get; set; } = 100;

    [Category("2. Güvenli Mesafe"), DisplayName("Güvenli Z"),
     Description("Program başı/sonu ve takım değiştirme konumu (mm).")]
    public double SafeZ { get; set; } = 50;

    [Category("2. Güvenli Mesafe"), DisplayName("Parça dışı pay X (çap)"),
     Description("Aynı takımla yapılan işlemler arasında ve yaklaşmada ham çapın ne kadar dışında durulacağı (çap, mm).")]
    public double ClearX { get; set; } = 2;

    [Category("2. Güvenli Mesafe"), DisplayName("Parça önü pay Z"),
     Description("Yaklaşma ve geri çekilmede parça alnının önündeki mesafe (mm).")]
    public double ClearZ { get; set; } = 2;

    // ---------------- 3. İş mili ----------------
    [Category("3. İş Mili"), DisplayName("Azami devir (G50)")]
    public int MaxRpm { get; set; } = 4000;

    [Category("3. İş Mili"), DisplayName("G50 devir sınırı yaz")]
    public bool WriteG50 { get; set; } = true;

    [Category("3. İş Mili"), DisplayName("X yerleşimi"),
     Description("Takımların merkezin hangi tarafında çalıştığı. Negatif tarafta X işareti, G02/G03 ve I otomatik ters çevrilir.")]
    public XYerlesim XSide { get; set; } = XYerlesim.HepsiPozitif;

    // ---------------- 4. Soğutma ----------------
    [Category("4. Soğutma"), DisplayName("Soğutma aç")]
    public string CoolantOn { get; set; } = "M08";

    [Category("4. Soğutma"), DisplayName("Soğutma kapat")]
    public string CoolantOff { get; set; } = "M09";

    // ---------------- 5. Boru sürme ----------------
    [Category("5. Boru Sürme"), DisplayName("M kodu")]
    public string BarFeedMCode { get; set; } = "M50";

    [Category("5. Boru Sürme"), DisplayName("Satır biçimi"),
     Description("{M} = M kodu, {L} = sürme boyu. Birden çok satır için | kullanın. Örn: #500={L}|{M}")]
    public string BarFeedFormat { get; set; } = "{M} Z{L}";

    [Category("5. Boru Sürme"), DisplayName("Yeri")]
    public BoruSurmeYeri BarFeedPos { get; set; } = BoruSurmeYeri.ProgramSonu;

    // ---------------- 6. Takım yolu ----------------
    [Category("6. Takım Yolu"), DisplayName("Radüs telafisi")]
    public RadyusTelafisi NoseComp { get; set; } = RadyusTelafisi.CAM;

    [Category("6. Takım Yolu"), DisplayName("Kaba işleme")]
    public KabaIsleme Roughing { get; set; } = KabaIsleme.G71_Cevrimi;

    [Category("6. Takım Yolu"), DisplayName("G71 geri çekilme (R)")]
    public double RoughRetract { get; set; } = 0.5;

    [Category("6. Takım Yolu"), DisplayName("Takım açısı emniyet payı (°)")]
    public double AngleMargin { get; set; } = 3;

    // ---------------- Kayıt ----------------
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn", "settings.json");

    private static MachineSettings? current;
    public static MachineSettings Current => current ??= Load();

    private static MachineSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<MachineSettings>(File.ReadAllText(FilePath), Json) ?? new();
        }
        catch { }
        return new();
    }

    public MachineSettings Clone() =>
        JsonSerializer.Deserialize<MachineSettings>(JsonSerializer.Serialize(this, Json), Json)!;

    public static void Replace(MachineSettings s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(s, Json));
        current = s;
    }
}

/// <summary>PropertyGrid'de post listesini açılır liste olarak gösterir.</summary>
internal sealed class PostNameConverter : StringConverter
{
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? c) => true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? c) => true;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? c) =>
        new(PostLibrary.Names);
}
