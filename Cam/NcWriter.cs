using System.Globalization;
using System.Text;

namespace SmTurn;

/// <summary>Satırları biçimlendirir: sayı formatı, N numarası, açıklama, modal G ve F takibi.</summary>
internal sealed class NcWriter
{
    private const double Eps = 1e-6;
    private readonly PostDefinition post;
    private readonly List<string> lines = new();
    private int counter;
    private string? modalG;
    private double? lastX, lastZ, lastF;

    private static readonly (char From, char To)[] Tr =
    [
        ('ç','c'), ('Ç','C'), ('ğ','g'), ('Ğ','G'), ('ı','i'), ('İ','I'),
        ('ö','o'), ('Ö','O'), ('ş','s'), ('Ş','S'), ('ü','u'), ('Ü','U')
    ];

    public NcWriter(PostDefinition post) => this.post = post;

    public int Count => lines.Count;
    public int NewLabel() => counter += post.LineStep;

    public void Raw(string s) => lines.Add(s);

    public void Line(string s, int? label = null)
    {
        if (string.IsNullOrWhiteSpace(s)) return;
        int? n = label ?? (post.LineNumbers ? NewLabel() : null);
        lines.Add(n is int k ? $"N{k} {s.Trim()}" : s.Trim());
    }

    public void Patch(int index, string token, string value) =>
        lines[index] = lines[index].Replace(token, value);

    public void Comment(string text) => lines.Add("(" + CleanComment(text) + ")");

    public string CleanComment(string t)
    {
        if (post.CommentsAscii) foreach (var (a, b) in Tr) t = t.Replace(a, b);
        if (post.CommentsUpper) t = t.ToUpperInvariant();
        t = t.Replace("(", "").Replace(")", "").Replace("%", "");
        if (post.CommentsAscii) t = new string(t.Where(c => c >= 32 && c < 127).ToArray());
        return t.Length > post.CommentMaxLen ? t[..post.CommentMaxLen] : t;
    }

    public string Num(double v)
    {
        v = Math.Round(v, post.Decimals, MidpointRounding.AwayFromZero);
        if (Math.Abs(v) < 1e-12) v = 0;
        string s = v.ToString("0." + new string('#', post.Decimals), CultureInfo.InvariantCulture);
        return s.Contains('.') ? s : s + ".";
    }

    public void ResetModal() { modalG = null; lastX = lastZ = lastF = null; }

    /// <summary>Hareket satırı. Değişmeyen G, X, Z, F yazılmaz (force = hepsini yaz).</summary>
    public void Move(string g, double? x, double? z, double? f = null, string extra = "",
                     int? label = null, bool force = false)
    {
        bool xNew = x.HasValue && (force || !lastX.HasValue || Math.Abs(x.Value - lastX.Value) > Eps);
        bool zNew = z.HasValue && (force || !lastZ.HasValue || Math.Abs(z.Value - lastZ.Value) > Eps);
        if (!xNew && !zNew && extra.Length == 0 && !force) return;

        bool fNew = f.HasValue && (force || !lastF.HasValue || Math.Abs(f.Value - lastF.Value) > Eps);

        var sb = new StringBuilder();
        if (force || g != modalG) sb.Append(g).Append(' ');
        if (xNew) sb.Append('X').Append(Num(x!.Value)).Append(' ');
        if (zNew) sb.Append('Z').Append(Num(z!.Value)).Append(' ');
        if (extra.Length > 0) sb.Append(extra).Append(' ');
        if (fNew) sb.Append('F').Append(Num(f!.Value));

        modalG = g;
        if (xNew) lastX = x;
        if (zNew) lastZ = z;
        if (fNew) lastF = f;
        Line(sb.ToString(), label);
    }

    public override string ToString() => string.Join("\r\n", lines) + "\r\n";
}
