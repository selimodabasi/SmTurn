using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmTurn.Core.Models;
using System.Text.RegularExpressions;

namespace SmTurn;

/// <summary>Takım kütüphanesi (%AppData%\SmTurn\tools.json) okuyucu.</summary>
public static class ToolCatalog
{

    public static List<CuttingTool> Tools { get; private set; } = new();

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn", "tools.json");

    public static void Load()
    {
        Tools = new();
        try
        {
            if (!File.Exists(FilePath)) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(FilePath));
            JsonElement arr = doc.RootElement;
            if (arr.ValueKind == JsonValueKind.Object)
                arr = arr.EnumerateObject().Select(p => p.Value)
                         .FirstOrDefault(v => v.ValueKind == JsonValueKind.Array);
            if (arr.ValueKind != JsonValueKind.Array) return;

            var opt = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            };
            Tools = arr.Deserialize<List<CuttingTool>>(opt) ?? new();
        }
        catch
        {
            Tools = new();
        }
    }

    public static CuttingTool? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null
        : Tools.FirstOrDefault(t => string.Equals(t.TCode, code.Trim(), StringComparison.OrdinalIgnoreCase));

    public static CuttingTool? FirstFor(OpTip tip) => Tools.FirstOrDefault(t => KindOf(t) == tip);

    public static void ApplyTo(CamOperation op, CuttingTool t, bool keepTip)
    {
        op.ToolCode = t.TCode;
        op.Spindle = SpindleOf(t);

        if (op.IsCorner)
        {
            // Pah/Radüs tipini koru; iç takım seçildiyse köşeyi iç köşeye çevir
            if (!keepTip)
            {
                bool innerTool = KindOf(t) is OpTip.IcTorna or OpTip.IcKanal or OpTip.IcDisAcma;
                op.Corner = (innerTool, op.Corner) switch
                {
                    (true, KoseKonumu.DisOn) => KoseKonumu.IcOn,
                    (true, KoseKonumu.DisArka) => KoseKonumu.IcArka,
                    (false, KoseKonumu.IcOn) => KoseKonumu.DisOn,
                    (false, KoseKonumu.IcArka) => KoseKonumu.DisArka,
                    _ => op.Corner
                };
            }
            return;
        }

        if (!keepTip) op.Tip = KindOf(t);
        op.CutDir = t.Hand.ToString().StartsWith("L", StringComparison.OrdinalIgnoreCase)
            ? ZYonu.ZArti : ZYonu.ZEksi;
    }

    public static OpTip KindOf(CuttingTool t)
    {
        object? v = Read(t, "Type", "ToolType", "Kind", "Category", "ToolCategory");
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        string en = (v?.ToString() ?? "").ToLowerInvariant();
        string txt = (v is Enum e ? CamUi.EnumText(e) : v?.ToString() ?? t.Name ?? "").ToLower(tr);

        bool Has(params string[] keys) => keys.Any(k => en.Contains(k) || txt.Contains(k));
        bool inner = Has("internal", "inner", "inside", "boring", "bore", "iç", "delik kater");

        if (Has("tap", "kılavuz", "kilavuz")) return OpTip.Kilavuz;
        if (Has("drill", "matkap", "punta", "delme")) return OpTip.Delme;
        if (Has("thread", "diş")) return inner ? OpTip.IcDisAcma : OpTip.DisDisAcma;
        if (Has("groov", "parting", "cutoff", "kanal")) return inner ? OpTip.IcKanal : OpTip.DisKanal;
        return inner ? OpTip.IcTorna : OpTip.DisTorna;
    }

    public static MilYonu SpindleOf(CuttingTool t)
    {
        string s = (Read(t, "Spindle", "SpindleDirection", "SpindleDir", "Rotation")?.ToString() ?? "")
                   .ToUpperInvariant();
        return s.Contains("M04") || s.Contains("CCW") ? MilYonu.M04 : MilYonu.M03;
    }
    /// <summary>Uç radyüsü (Rε). Kütüphanede yoksa 0.</summary>
    /// <summary>Uç radyüsü (Rε). Yoksa 0.</summary>
    public static double NoseRadius(CuttingTool t) =>
        Num(Read(t, "NoseRadius", "CornerRadius", "TipRadius", "Radius")) ?? 0;

    /// <summary>Kanal / kesme ucu genişliği. Yoksa 0.</summary>
    public static double Width(CuttingTool t) =>
        Num(Read(t, "InsertWidth", "CuttingWidth", "ToolWidth", "Width")) ?? 0;

    /// <summary>Yaklaşma açısı κ ve uç açısı ε. Geçersizse ISO kodundan, o da yoksa 93° / 55°.</summary>
    public static (double Kapr, double Eps, bool Known) Angles(CuttingTool t)
    {
        double? k = Num(Read(t, "ApproachAngle", "Kapr", "Kappa", "LeadAngle", "EntryAngle", "CuttingEdgeAngle"));
        double? e = Num(Read(t, "InsertAngle", "IncludedAngle", "NoseAngle"));   // PointAngle/TipAngle = matkap, okunmaz

        if (k is < 45 or > 120) k = null;   // tornalama takımında yaklaşma açısı 45–120°
        if (e is < 25 or > 90) e = null;    // tornalama ucu 35°(V) – 90°(S); 118 gibi değerler geçersiz

        if (e is null)   // ISO kodundan: DCMT → 55°, VBMT → 35° ...
        {
            string txt = $"{Read(t, "Insert", "InsertCode", "Iso", "IsoCode")} {t.Name}".ToUpperInvariant();
            var m = Regex.Match(txt, @"\b([CDKSTVW])[A-Z]{3}\s?\d");
            if (m.Success)
                e = m.Groups[1].Value[0] switch
                {
                    'C' or 'W' => 80,
                    'D' or 'K' => 55,
                    'S' => 90,
                    'T' => 60,
                    'V' => 35,
                    _ => 55
                };
        }
        return (k ?? 93, e ?? 55, k is not null && e is not null);
    }


    private static double? Num(object? v) =>
        v is not null && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && d > 0 ? d : null;


    private static object? Read(object obj, params string[] names)
    {
        var type = obj.GetType();
        foreach (var n in names)
        {
            var p = type.GetProperty(n, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (p is not null && p.CanRead && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
        }
        return null;
    }
}
