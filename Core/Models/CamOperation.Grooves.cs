using System.ComponentModel;
using System.Text.Json.Serialization;

namespace SmTurn;

/// <summary>Tek bir kanal.</summary>
public sealed class GrooveItem
{
    public double Z { get; set; }              // kanal ortası
    public double Width { get; set; } = 3;
    public double Depth { get; set; } = 2;
    public double X { get; set; }              // dip çapı (otomatikte hesaplanır)

    [JsonIgnore] public double SurfaceR { get; set; }   // CamProcess doldurur
    [JsonIgnore] public double Left => Z - Width / 2;
    [JsonIgnore] public double Right => Z + Width / 2;
}

public interface IExtraProperties
{
    IEnumerable<PropertyDescriptor> GetExtraProperties();
}

public sealed partial class CamOperation : IExtraProperties
{
    [Browsable(false)]
    public List<GrooveItem> Grooves { get; set; } = new();

    /// <summary>Parçanın sağ (Z0) ve sol yüzü. CamProcess doldurur.</summary>
    [Browsable(false), JsonIgnore] public double FaceRight { get; set; }
    [Browsable(false), JsonIgnore] public double FaceLeft { get; set; } = -100;

    [Category("3. Geometri"), DisplayName("Kanal Sayısı"), RefreshProperties(RefreshProperties.All), JsonIgnore,
     Description("Bu işlemdeki kanal adedi. Her kanal ayrı konumlandırılır ve ölçülendirilir.")]
    public int GrooveCount
    {
        get { EnsureGrooves(); return Grooves.Count; }
        set
        {
            EnsureGrooves();
            int n = Math.Clamp(value, 1, 50);
            while (Grooves.Count > n) Grooves.RemoveAt(Grooves.Count - 1);
            while (Grooves.Count < n)
            {
                var last = Grooves[^1];
                double w = last.Width, step = w + Math.Max(w, 1.0);
                double z = last.Z - step;                          // sola ekle
                if (z - w / 2 < FaceLeft) z = last.Z + step;       // sığmazsa sağa
                double lo = FaceLeft + w / 2, hi = FaceRight - w / 2;
                if (lo <= hi) z = Math.Clamp(z, lo, hi);
                Grooves.Add(new GrooveItem { Z = Math.Round(z, 3), Width = w, Depth = last.Depth, X = last.X });
            }
        }
    }

    /// <summary>Eski projeler için: kanal listesi boşsa Z/Boy/Derinlik'ten bir kanal oluşturur.</summary>
    public void EnsureGrooves()
    {
        if (Grooves.Count > 0) return;
        Grooves.Add(new GrooveItem
        {
            Z = Z,
            Width = Length > 0 ? Length : 3,
            Depth = Depth > 0 ? Depth : 2,
            X = X
        });
    }

    private List<List<PathPt>> GroovePaths()
    {
        EnsureGrooves();
        var list = new List<List<PathPt>>();
        foreach (var g in Grooves)
        {
            double from = IsInner ? Math.Max(0, g.SurfaceR - 1) : g.SurfaceR + 1;
            list.Add([new(g.Z, from), new(g.Z, g.X / 2)]);
        }
        return list;
    }

    private IEnumerable<(List<PathPt> Pts, bool Inner)> GrooveCutProfiles()
    {
        EnsureGrooves();
        foreach (var g in Grooves)
            yield return (new List<PathPt> { new(g.Left, g.X / 2), new(g.Right, g.X / 2) }, IsInner);
    }

    public IEnumerable<PropertyDescriptor> GetExtraProperties()
    {
        if (!IsGroove) yield break;
        EnsureGrooves();
        for (int i = 0; i < Grooves.Count; i++)
            foreach (var f in Enum.GetValues<GrooveField>())
                yield return new GrooveFieldDescriptor(this, i, f);
    }
}

public enum GrooveField { Z, Width, Depth, X, RightGap, LeftGap }

/// <summary>PropertyGrid'de her kanal için ayrı kategori oluşturan dinamik özellik.</summary>
internal sealed class GrooveFieldDescriptor : PropertyDescriptor
{
    private readonly CamOperation _op;
    private readonly int _i;
    private readonly GrooveField _f;

    public GrooveFieldDescriptor(CamOperation op, int i, GrooveField f)
        : base($"Groove{i}_{f}", new Attribute[]
        {
            new CategoryAttribute($"5. Kanal {i + 1:00}"),
            new DisplayNameAttribute(Title(f)),
            new DescriptionAttribute(Desc(f))
        })
    {
        _op = op; _i = i; _f = f;
    }

    private static string Title(GrooveField f) => f switch
    {
        GrooveField.Z => "Z Merkez",
        GrooveField.Width => "Genişlik",
        GrooveField.Depth => "Derinlik",
        GrooveField.X => "Dip Çapı (Ø)",
        GrooveField.RightGap => "Sağ Yüze Mesafe",
        _ => "Sol Yüze Mesafe"
    };

    private static string Desc(GrooveField f) => f switch
    {
        GrooveField.Z => "Kanal ortasının Z konumu.",
        GrooveField.Width => "Kanal genişliği (orta sabit kalır).",
        GrooveField.Depth => "Kalan yüzeyden itibaren kanal derinliği.",
        GrooveField.X => "Kanal dip çapı. Otomatik Konum açıkken hesaplanır.",
        GrooveField.RightGap => "Kanalın sağ kenarından parçanın sağ yüzüne (Z0) mesafe. Değiştirince kanal kayar.",
        _ => "Kanalın sol kenarından parçanın sol yüzüne mesafe. Değiştirince kanal kayar."
    };

    public override Type ComponentType => typeof(CamOperation);
    public override Type PropertyType => typeof(double);
    public override bool IsReadOnly => _f == GrooveField.X && _op.AutoPosition;
    public override bool CanResetValue(object component) => false;
    public override void ResetValue(object component) { }
    public override bool ShouldSerializeValue(object component) => false;

    public override object? GetValue(object? component)
    {
        var op = component as CamOperation ?? _op;
        if (_i >= op.Grooves.Count) return 0d;
        var g = op.Grooves[_i];
        double v = _f switch
        {
            GrooveField.Z => g.Z,
            GrooveField.Width => g.Width,
            GrooveField.Depth => g.Depth,
            GrooveField.X => g.X,
            GrooveField.RightGap => op.FaceRight - g.Right,
            _ => g.Left - op.FaceLeft
        };
        return Math.Round(v, 4);
    }

    public override void SetValue(object? component, object? value)
    {
        var op = component as CamOperation ?? _op;
        if (_i >= op.Grooves.Count || value is null) return;
        var g = op.Grooves[_i];
        double v = Convert.ToDouble(value);

        switch (_f)
        {
            case GrooveField.Z: g.Z = v; break;
            case GrooveField.Width: g.Width = Math.Max(0.05, v); break;
            case GrooveField.Depth: g.Depth = Math.Max(0, v); break;
            case GrooveField.X: g.X = Math.Max(0, v); break;
            case GrooveField.RightGap: g.Z = op.FaceRight - v - g.Width / 2; break;
            case GrooveField.LeftGap: g.Z = op.FaceLeft + v + g.Width / 2; break;
        }
        OnValueChanged(component, EventArgs.Empty);
    }
}
