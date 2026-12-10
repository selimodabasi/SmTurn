using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmTurn;

/// <summary>Bitmiş parçanın 2B yarım kesit görseli.</summary>
public static class ProjectPreview
{
    public const int W = 480, H = 320;

    public static Bitmap Render(CamProject p, ProcessResult res, int w = W, int h = H)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(24, 28, 36));

        var st = p.Stock;
        var m = res.After.Count > 0 ? res.After[^1] : res.Raw;
        if (st is null || m is null || st.Len <= 0) return bmp;

        double z0 = Math.Max(-st.Len, m.ZMin), z1 = Math.Min(0, m.ZMax);
        if (z1 <= z0) return bmp;

        int n = Math.Clamp((int)((z1 - z0) / m.Step), 60, 1500);
        var zs = new double[n + 1];
        var ro = new double[n + 1];
        var ri = new double[n + 1];
        double lo = m.ZMin + m.Step / 2, hi = m.ZMax - m.Step / 2;
        for (int k = 0; k <= n; k++)
        {
            double z = z0 + (z1 - z0) * k / n;
            double zc = lo < hi ? Math.Clamp(z, lo, hi) : z;
            zs[k] = z;
            ro[k] = Math.Max(0, m.OuterAt(zc));
            ri[k] = Math.Clamp(m.InnerAt(zc), 0, ro[k]);
        }

        double rMax = ro.Max();
        if (rMax <= 0) return bmp;

        const float pad = 20;
        double sc = Math.Min((w - 2 * pad) / (z1 - z0), (h - 2 * pad) / (2 * rMax));
        float cx = w / 2f, cy = h / 2f;
        double zMid = (z0 + z1) / 2;
        float X(double z) => (float)(cx + (z - zMid) * sc);
        float Yt(double r) => (float)(cy - r * sc);
        float Yb(double r) => (float)(cy + r * sc);

        var (cHi, cMid, cLo) = Palette(st.Material);

        // ---- Alt yarı: dış görünüş (silindir parlaklığı) ----
        var outer = new List<PointF>();
        for (int k = 0; k <= n; k++) outer.Add(new PointF(X(zs[k]), Yb(ro[k])));
        outer.Add(new PointF(X(z1), cy));
        outer.Add(new PointF(X(z0), cy));

        var gr = new RectangleF(0, cy - 1, w, (float)(rMax * sc) + 2);
        using (var lg = new LinearGradientBrush(gr, cHi, cLo, LinearGradientMode.Vertical))
        {
            lg.InterpolationColors = new ColorBlend
            {
                Colors = [cHi, cHi, cMid, cLo],
                Positions = [0f, 0.15f, 0.55f, 1f]
            };
            g.FillPolygon(lg, outer.ToArray());
        }
        using (var pen = new Pen(Color.FromArgb(220, cLo), 1.3f)) g.DrawPolygon(pen, outer.ToArray());

        // Profil kırılımlarında dikey kenar çizgileri
        using (var pe = new Pen(Color.FromArgb(120, cLo), 1f))
            for (int k = 1; k <= n; k++)
                if (Math.Abs(ro[k] - ro[k - 1]) > rMax * 0.01)
                {
                    float x = X(zs[k]);
                    g.DrawLine(pe, x, cy, x, Yb(Math.Min(ro[k], ro[k - 1])));
                }

        // ---- Üst yarı: kesit (taralı) ----
        var sec = new List<PointF>();
        for (int k = 0; k <= n; k++) sec.Add(new PointF(X(zs[k]), Yt(ro[k])));
        for (int k = n; k >= 0; k--) sec.Add(new PointF(X(zs[k]), Yt(ri[k])));
        var secArr = sec.ToArray();

        using (var b = new SolidBrush(cMid)) g.FillPolygon(b, secArr);
        using (var hb = new HatchBrush(HatchStyle.WideDownwardDiagonal, Color.FromArgb(110, cLo), Color.Transparent))
            g.FillPolygon(hb, secArr);
        using (var pen = new Pen(cLo, 1.4f)) g.DrawPolygon(pen, secArr);

        // ---- Eksen çizgisi ----
        using (var ax = new Pen(Color.FromArgb(120, 140, 170), 1f) { DashPattern = [12f, 3f, 2f, 3f] })
            g.DrawLine(ax, 6, cy, w - 6, cy);

        return bmp;
    }

    private static (Color Hi, Color Mid, Color Lo) Palette(string? material)
    {
        string s = (material ?? "").ToLowerInvariant();
        if (s.Contains("rose") || s.Contains("roze") || s.Contains("pembe"))
            return (Color.FromArgb(255, 220, 205), Color.FromArgb(214, 142, 122), Color.FromArgb(118, 70, 58));
        if (s.Contains("alt") || s.Contains("gold") || s.Contains("sarı") || s.Contains("sari"))
            return (Color.FromArgb(255, 238, 175), Color.FromArgb(222, 180, 72), Color.FromArgb(128, 94, 26));
        return (Color.FromArgb(246, 248, 251), Color.FromArgb(178, 185, 195), Color.FromArgb(92, 100, 112));
    }

    public static string ToBase64(CamProject p, ProcessResult res)
    {
        using var b = Render(p, res);
        using var ms = new MemoryStream();
        b.Save(ms, ImageFormat.Png);
        return Convert.ToBase64String(ms.ToArray());
    }

    public static Image? FromBase64(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        try
        {
            using var ms = new MemoryStream(Convert.FromBase64String(s));
            using var img = Image.FromStream(ms);
            return new Bitmap(img);              // akıştan bağımsız kopya
        }
        catch { return null; }
    }
}

/// <summary>Proje klasörü, kaydetme öncesi görsel ve galeri için küçük resim okuma.</summary>
public static class ProjectFiles
{
    private static readonly string cfgPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn", "gallery.txt");

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SmTurn Projeler");

    /// <summary>Galerinin gösterdiği klasör (en son kaydedilen yer).</summary>
    public static string Folder
    {
        get
        {
            try
            {
                if (File.Exists(cfgPath))
                {
                    string d = File.ReadAllText(cfgPath).Trim();
                    if (Directory.Exists(d)) return d;
                }
                Directory.CreateDirectory(DefaultFolder);
            }
            catch { }
            return DefaultFolder;
        }
        set
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath)!);
                File.WriteAllText(cfgPath, value);
            }
            catch { }
        }
    }

    /// <summary>Kaydetmeden hemen önce çağır: görseli günceller, klasörü hatırlar.</summary>
    public static void BeforeSave(CamProject p, ProcessResult res, string path)
    {
        try { p.Preview = ProjectPreview.ToBase64(p, res); } catch { p.Preview = null; }
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Folder = dir;
    }

    private static readonly JsonSerializerOptions readOpt = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }    // sayı veya metin enum'ları okur
    };
    /// <summary>Form1 açılışta kendi JSON ayarlarını buraya verir.</summary>
    public static JsonSerializerOptions? JsonOptions { get; set; }


    /// <summary>Dosyadaki görseli okur; yoksa (eski dosya) projeyi hesaplayıp çizer.</summary>
    public static Image? LoadThumb(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            using var doc = JsonDocument.Parse(fs);

            foreach (var prop in doc.RootElement.EnumerateObject())
                if (prop.Name.Equals(nameof(CamProject.Preview), StringComparison.OrdinalIgnoreCase) &&
                    prop.Value.ValueKind == JsonValueKind.String)
                    return ProjectPreview.FromBase64(prop.Value.GetString());

            var p = doc.RootElement.Deserialize<CamProject>(JsonOptions ?? readOpt);
            if (p is null) return null;
            FacePart.Resolve(p);                               // ← YENİ
            return ProjectPreview.Render(p, CamProcess.Resolve(p));
        }
        catch { return null; }
    }

}
/// <summary>Son açılan / kaydedilen projeler (AppData\SmTurn\recent.txt).</summary>
public static class RecentFiles
{
    public const int Max = 12;

    private static readonly string file = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn", "recent.txt");

    public static List<string> Load()
    {
        try
        {
            if (!File.Exists(file)) return new();
            return File.ReadAllLines(file)
                       .Select(l => l.Trim())
                       .Where(l => l.Length > 0 && File.Exists(l))
                       .Distinct(StringComparer.OrdinalIgnoreCase)
                       .Take(Max).ToList();
        }
        catch { return new(); }
    }

    public static void Add(string path)
    {
        string full = Path.GetFullPath(path);
        var list = Load();
        list.RemoveAll(x => x.Equals(full, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, full);
        Save(list.Take(Max));
    }

    public static void Remove(string path)
    {
        var list = Load();
        list.RemoveAll(x => x.Equals(path, StringComparison.OrdinalIgnoreCase));
        Save(list);
    }

    private static void Save(IEnumerable<string> list)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllLines(file, list);
        }
        catch { }
    }
}
