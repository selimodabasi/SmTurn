namespace SmTurn;

public enum SpindleDir { M03, M04 }
public enum WarnLevel { Bilgi, Uyari, Hata }

public sealed record GWarning(string Op, string Message, WarnLevel Level = WarnLevel.Uyari)
{
    public string LevelText => Level switch { WarnLevel.Hata => "HATA", WarnLevel.Uyari => "UYARI", _ => "BİLGİ" };
    public override string ToString() => $"{LevelText} • {Op}: {Message}";
}

public sealed class JobTool
{
    public int Number { get; init; }
    public int Offset { get; init; }              // 0 → takım numarası kullanılır (T0202)
    public string Name { get; init; } = "";
    public SpindleDir Spindle { get; init; } = SpindleDir.M03;
    public double NoseRadius { get; init; }
    public double Width { get; init; }
    public int OffsetOrNumber => Offset > 0 ? Offset : Number;
}

public sealed class JobOp
{
    public string Name { get; init; } = "";
    public JobTool Tool { get; init; } = new();
    public int Rpm { get; init; }
    public double Feed { get; init; }             // mm/dak
    public bool Internal { get; init; }           // iç işlem: geri çekilme merkeze doğru
    public double EnvelopeX { get; init; }        // dış: ham çap, iç: delik çapı (çap)
    public double FinishAllowance { get; init; }
    public int FinishRpm { get; init; }
    public double FinishFeed { get; init; }
    public List<NcItem> Items { get; } = new();
    public List<GWarning> Warnings { get; } = new();
}

public sealed class JobInfo
{
    public string ProjectName { get; init; } = "";
    public string StockText { get; init; } = "";
    public bool Coolant { get; init; } = true;
    public bool BarFeed { get; init; }
    public double BarFeedLength { get; init; }
}

// ---------- Takım yolu öğeleri (X = çap, işaretsiz; işaret yazarken verilir) ----------
public abstract record NcItem;
public sealed record NcRapid(double? X, double? Z) : NcItem;
public sealed record NcLine(double? X, double? Z, double F) : NcItem;
/// <summary>I = merkezin başlangıca göre X farkı (yarıçap), K = Z farkı.</summary>
public sealed record NcArc(double X, double Z, double I, double K, bool CW, double F) : NcItem;
public sealed record NcDwell(double Seconds) : NcItem;
public sealed record NcComment(string Text) : NcItem;
/// <summary>G71 kaba çevrim (+ Finish ise G70). AllowX çap, AllowZ eksenel finiş payı.</summary>
public sealed record NcRough(double Depth, double Retract, double AllowX, double AllowZ,
                             bool Finish, IReadOnlyList<NcItem> Contour) : NcItem;
/// <summary>G76 diş çevrimi. Height/FirstDepth/MinDepth yarıçap mm, Chamfer 0–99 (0,1×hatve), Angle 0/29/30/55/60/80.</summary>
public sealed record NcThread(double XStart, double ZStart, double XRoot, double ZEnd, double Lead,
                              double Height, double FirstDepth, double MinDepth, double FinishAllow,
                              int FinishPasses, int Chamfer, int Angle, double Taper = 0) : NcItem;
