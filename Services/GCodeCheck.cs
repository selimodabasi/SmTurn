using System.Text.RegularExpressions;

namespace SmTurn.Services;

/// <summary>G-kod üretmeden önce eksik / hatalı ayarları bulur.</summary>
public static class GCodeCheck
{
    private static readonly Regex TCode = new(@"^T\d{4}$", RegexOptions.IgnoreCase);

    public static List<string> Run(CamProject p, GCodeOptions? o = null)
    {
        o ??= new GCodeOptions();
        var w = new List<string>();
        if (p.Operations.Count == 0)
        {
            w.Add("Projede işlem yok.");
            return w;
        }

        bool ring = p.Stock?.IsRing == true;
        int i = 0;
        foreach (var op in p.Operations)
        {
            string n = $"{++i}. {op.Name}";
            string code = op.ToolCode?.Trim() ?? "";
            bool pitch = op.IsThread || op.Tip == OpTip.Kilavuz;
            bool turn = op.Tip is OpTip.DisTorna or OpTip.IcTorna;
            var tool = ToolCatalog.Find(code);

            if (code.Length == 0) w.Add($"{n}: takım seçilmemiş, T0101 yazıldı.");
            else
            {
                if (!TCode.IsMatch(code)) w.Add($"{n}: takım kodu '{code}' T0101 biçiminde değil.");
                if (tool is null) w.Add($"{n}: {code} takım kütüphanesinde yok.");
            }

            if (op.Speed <= 0) w.Add($"{n}: devir (S) sıfır.");

            if (op.Feed <= 0) w.Add(pitch ? $"{n}: hatve (F) sıfır." : $"{n}: ilerleme (F) sıfır.");
            else if (!pitch)
            {
                if (o.FeedPerRev && op.Feed > 1)
                    w.Add($"{n}: ilerleme {op.Feed} mm/dev çok yüksek. Değerler mm/dk ise G99 seçeneğini kapatın.");
                if (!o.FeedPerRev && op.Feed < 5)
                    w.Add($"{n}: ilerleme {op.Feed} mm/dk çok düşük. Değerler mm/dev ise G99 seçeneğini açın.");
            }

            if (turn && op.PasoDerinligi <= 0)
                w.Add($"{n}: paso derinliği 0, talaşın tamamı tek pasoda alınacak.");
            if (op.IsThread && op.Depth <= 0)
                w.Add($"{n}: diş derinliği 0.");
            if (o.Telafi != TelafiModu.Kapali && (turn || op.IsCorner) && tool is not null && ToolCatalog.NoseRadius(tool) <= 0)
                w.Add(o.Telafi == TelafiModu.Cam
                    ? $"{n}: {code} için uç radyüsü kütüphanede yok, telafi yapılamadı."
                    : $"{n}: {code} için uç radyüsü kütüphanede yok. Makine ofsetine R ve T değerleri girilmeli.");

            if (ring && op.IsFacePart)
                w.Add($"{n}: halka stokta alın temizleme ve kesme kullanılmaz.");
        }
        return w;
    }
}
