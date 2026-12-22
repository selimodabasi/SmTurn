using System.Globalization;
using System.Text;
using static System.Net.Mime.MediaTypeNames;

namespace SmTurn.Services;

public enum TelafiModu { Cam, Makine, Kapali }

/// <summary>Makine / çıktı ayarları.</summary>
public sealed class GCodeOptions
{
    public int ProgramNumber { get; set; } = 1;
    public string ProgramName { get; set; } = "SMTURN";
    public string ProjectFile { get; set; } = "";
    public double SafeZ { get; set; } = 2.0;
    public double ClearX { get; set; } = 2.0;
    public string HomeCommand { get; set; } = "G28 U0 W0";
    public bool HomeBeforeToolChange { get; set; } = true;
    public bool LineNumbers { get; set; } = false;
    public int LineStep { get; set; } = 10;

    public bool UseCycles { get; set; } = true;                 // G71/G73/G76 + G70
    public TelafiModu Telafi { get; set; } = TelafiModu.Cam;    // uç radyüsü telafisi
    public bool FeedPerRev { get; set; } = false;               // false: G98 mm/dk
    public double AngleMargin { get; set; } = 2.0;
    public string Control { get; set; } = "HSC";
    public string Operator { get; set; } = "";
    public bool Coolant { get; set; } = true;
    // takım arka kenar emniyet açısı (°)
}

/// <summary>G-kod üretici (Fanuc / GSK tarzı iki satırlı çevrimler).</summary>
public sealed class GCodeGenerator
{
    private readonly record struct P2(double Z, double R);

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly GCodeOptions _opt;
    private readonly StringBuilder _sb = new();
    private int _line;
    private int _label;

    /// <summary>Üretim sırasında bulunan uyarılar (takım açısı, telafi vb.).</summary>
    public List<string> Warnings { get; } = new();

    public GCodeGenerator(GCodeOptions? options = null) => _opt = options ?? new GCodeOptions();

    public string Generate(CamProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var res = CamProcess.Resolve(project);

        _sb.Clear();
        Warnings.Clear();
        _line = 0;
        _label = 100;

        var st = project.Stock ?? new CamStock();
        WriteHeader(project, st);

        var ops = project.Operations;
        var before = res.Raw;

        for (int i = 0; i < ops.Count; i++)
        {
            var op = ops[i];
            CamOperation? prev = i > 0 ? ops[i - 1] : null;               // ← önceki işlem
            CamOperation? next = i + 1 < ops.Count ? ops[i + 1] : null;   // ← sonraki işlem

            Note($"SMTURN_OP={i + 1}");

            BeginOperation(op, i + 1, prev);

            if (op.IsFacePart)
            {
                if (op.IsFacing) Facing(op, st);
                else Parting(op, st);
            }
            else
            {
                switch (op.Tip)
                {
                    case OpTip.DisTorna:
                    case OpTip.IcTorna: Turning(op, before); break;
                    case OpTip.KoseIsleme: Corner(op); break;
                    case OpTip.DisKanal:
                    case OpTip.IcKanal: Groove(op, st); break;
                    case OpTip.DisDisAcma:
                    case OpTip.IcDisAcma: Thread(op); break;
                    case OpTip.Delme: Drill(op); break;
                    case OpTip.Kilavuz: Tap(op); break;
                }
            }

            EndOperation(op, next);
            if (i < res.After.Count) before = res.After[i];
        }

        WriteFooter();
        return _sb.ToString();
    }


    // ================================================================
    //  PROGRAM BAŞI / SONU
    // ================================================================
    private void WriteHeader(CamProject p, CamStock st)
    {
        Raw("%");
        Raw($"O{_opt.ProgramNumber:0000} ({Clean(_opt.ProgramName)})");
        Note("==============================");
        Note($"PROGRAM  : {_opt.ProgramName}");
        if (!string.IsNullOrWhiteSpace(_opt.ProjectFile))
            Note($"PROJE    : {Path.GetFileName(_opt.ProjectFile)}");
        Note($"TARIH    : {DateTime.Now.ToString("dd.MM.yyyy HH:mm", Inv)}");
        Note("YAZILIM  : SMTURN CAM");
        Note($"KONTROL  : {_opt.Control}");
        if (!string.IsNullOrWhiteSpace(_opt.Operator)) Note($"OPERATOR : {_opt.Operator}");
        Note(_opt.Coolant ? "SOGUTMA  : ACIK (M08/M09)" : "SOGUTMA  : KAPALI");

        Note(st.IsRing
            ? $"STOK     : HALKA OD{N(st.OD)} ID{N(st.ID)} W{N(st.Len)}"
            : $"STOK     : CUBUK D{N(st.OD)} L{N(st.Len)}");
        Note("SIFIR    : Z0 ON ALIN - X CAPTA");
        Note("EKSEN    : X+ UST - Z+ SAG");
        Note(_opt.FeedPerRev ? "ILERLEME : G99 MM/DEV" : "ILERLEME : G98 MM/DK");
        Note(_opt.UseCycles ? "PASO     : CEVRIM G71/G73/G76 + G70" : "PASO     : ACIK PASOLAR G1");
        Note(_opt.Telafi switch
        {
            TelafiModu.Cam => "TELAFI   : CAM - UC RADYUSU PROGRAMDA HESAPLANDI",
            TelafiModu.Makine => "TELAFI   : G41/G42 - OFSETE UC RADYUSU R VE UC NO T GIRILMELI",
            _ => "TELAFI   : KAPALI"
        });
        if (_opt.Telafi == TelafiModu.Cam)
            Note("UYARI    : MAKINE OFSETINDE UC RADYUSU R=0 OLMALI");
        Note("TORNA REF: X CAPTAN - Z ALINDAN SIFIRLAMA (HAYALI UC)");
        Note("KANAL REF: TAKIMIN SOL KENARI (ALINDAN SIFIRLAMA)");

        Note("------------------------------");
        Note("TAKIMLAR");
        foreach (var code in p.Operations.Select(ToolOf).Distinct())
        {
            var t = ToolCatalog.Find(code);
            if (t is null) { Note($"{code}  KUTUPHANEDE YOK"); continue; }

            var info = new StringBuilder();
            double nr = ToolCatalog.NoseRadius(t), w = ToolCatalog.Width(t);
            if (nr > 0) info.Append($"  R{N(nr)}");
            if (w > 0 && ToolCatalog.KindOf(t) is OpTip.DisKanal or OpTip.IcKanal) info.Append($"  W{N(w)}");
            if (ToolCatalog.KindOf(t) is OpTip.DisTorna or OpTip.IcTorna)
            {
                var (k, e, _) = ToolCatalog.Angles(t);
                info.Append($"  K{N(k)} E{N(e)}");
            }
            Note($"{code}  {t.Name}{info}");
        }

        Note("------------------------------");
        Note("ISLEMLER");
        int i = 0;
        foreach (var op in p.Operations)
            Note($"{++i}. {op.Name}  {ToolOf(op)}  S{op.Speed}  F{N(op.Feed)}");
        Note("==============================");

        Line($"G21 G18 G40 G80 {(_opt.FeedPerRev ? "G99" : "G98")}");
        Line(_opt.HomeCommand);
    }

    private void WriteFooter()
    {
        Raw("");
        Line("M05");
        Line(_opt.HomeCommand);
        Line("M30");
        Raw("%");
    }


    private static bool SameSetup(CamOperation? a, CamOperation? b) =>
    a is not null && b is not null && ToolOf(a) == ToolOf(b) && a.Spindle == b.Spindle;

    private void BeginOperation(CamOperation op, int index, CamOperation? prev)
    {
        Raw("");
        Comment($"{index}. {op.Name} - {op.SideText}");
        if (SameSetup(prev, op))
        {
            if (prev!.Speed != op.Speed) Line($"G97 S{op.Speed}");   // aynı takım: yalnız devir
        }
        else
        {
            Line(ToolOf(op));
            Line($"G97 S{op.Speed} {op.Spindle}");
        }
        if (_opt.Coolant) Line("M08");
    }

    private void EndOperation(CamOperation op, CamOperation? next)
    {
        if (_opt.Coolant) Line("M09");
        if (next is null) return;                         // son işlem: WriteFooter halleder
        if (SameSetup(op, next)) return;                  // aynı takım + aynı yön: hiçbir şey yok
        if (next.Spindle != op.Spindle) Line("M05");      // yalnız dönüş yönü değişirse dur
        if (_opt.HomeBeforeToolChange) Line(_opt.HomeCommand);
    }



    private static string ToolOf(CamOperation op) =>
        string.IsNullOrWhiteSpace(op.ToolCode) ? "T0101" : op.ToolCode.Trim().ToUpperInvariant();

    // ================================================================
    //  TAKIM GEOMETRİSİ
    // ================================================================
    /// <summary>Rn: telafide kullanılacak uç radyüsü, Lim: izin verilen en dik iniş açısı.</summary>
    /// <summary>Rn: telafide kullanılacak uç radyüsü, Lim: izin verilen en dik iniş açısı.</summary>
    private (double Rn, double Lim, bool Known) ToolGeo(CamOperation op)
    {
        var t = ToolCatalog.Find(op.ToolCode);
        double rn = t is null || _opt.Telafi != TelafiModu.Cam ? 0 : ToolCatalog.NoseRadius(t);
        var (k, e, known) = t is null ? (93.0, 55.0, false) : ToolCatalog.Angles(t);

        double lim = 180 - k - e - _opt.AngleMargin;
        if (lim < 1)
        {
            Warn($"{ToolOf(op)}: κ{N(k)}° + ε{N(e)}° ≥ 180°, takım geometrisi tutarsız. " +
                 "Kütüphanedeki açıları kontrol edin. Açı kontrolü bu takım için yapılmadı.");
            lim = 89;   // kontrolü fiilen devre dışı bırak
        }
        return (rn, lim, known);
    }


    private void WarnAngles(CamOperation op, bool known)
    {
        if (!known)
            Warn($"{ToolOf(op)}: uç açısı / yaklaşma açısı kütüphanede yok, κ93° ε55° varsayıldı.");
    }

    // ================================================================
    //  TORNALAMA: kaba pasolar + son paso
    // ================================================================
    private void Turning(CamOperation op, StockModel before)
    {
        bool inner = op.IsInner;
        int ts = inner ? -1 : 1;                     // takım tarafı (yarıçap yönünde)
        int zs = op.ZSign > 0 ? 1 : -1;              // kesme yönü
        var tg = ToolGeo(op);

        double z1 = op.Z, z2 = op.ZEnd, r1 = op.X / 2, r2 = op.X / 2, rad = 0;
        bool hasArc = false, ccw = false;
        if (op.TurnArc() is { } ai)
        {
            hasArc = true; ccw = ai.Ccw; rad = ai.Radius;
            r1 = ai.R1; r2 = ai.R2; z2 = ai.Z2;
        }
        Comment($"DEBUG Z{N(op.Z)} ZEND{N(op.ZEnd)} Z2{N(z2)} R1{N(r1 * 2)} R2{N(r2 * 2)} RAD{N(rad)}");

        Func<double, double> prof = hasArc
            ? ArcProfile(z1, r1, z2, r2, rad, ccw)
            : _ => op.X / 2;

        

        // ---- Takım açısı: arka kenar profile çarpmasın ----
        if (hasArc)
        {
            WarnAngles(op, tg.Known);
            if (Math.Sign(z2 - z1) == zs && AngleLimit(prof, z1, z2, ts, tg.Lim) is double zc)
            {
                Warn($"{op.Name}: profil Z{N(zc)} sonrasında {N(tg.Lim)}°'den dik iniyor, takımın arka kenarı çarpar. " +
                     $"Yay Z{N(zc)}'de kesildi. Kalan kısmı ters yönlü (sol) takımla veya daha dar uçla (VBMT 35°) işleyin.");
                Comment($"TAKIM ACISI SINIRI {N(tg.Lim)} DERECE - YAY Z{N(zc)} DE KESILDI");
                z2 = zc;
                r2 = prof(zc);
                if (Math.Abs(z2 - z1) < 0.01)
                {
                    Comment("ISLENEBILIR KISIM YOK - ATLANDI");
                    return;
                }
            }
        }

        double stock;
        double rawD;

        if (inner)
        {
            var measured = MeasureInnerTurningStock(before, prof, z1, z2);
            stock = measured.Stock;
            rawD = measured.RawD;

            if (!double.IsNaN(measured.MinIdZ))
            {
                Comment($"IC STOK MIN ID {N(rawD)} Z{N(measured.MinIdZ)} " +
                        $"BOS HUCRE {measured.EmptyCells}");
            }
        }
        else
        {
            stock = MaxStock(before, prof, z1, z2, false);
            rawD = RawD(before, z1, z2, false);
        }

        if (stock < 0.001)
        {
            Comment("KALDIRILACAK MALZEME YOK - ATLANDI");
            return;
        }

        double zApp = z1 - zs * _opt.SafeZ;
        double x1 = 2 * r1, x2 = 2 * r2;
        double clr = inner
            ? Math.Max(0, Math.Min(rawD, Math.Min(x1, x2) - 2 * stock) - _opt.ClearX)
            : Math.Max(rawD, Math.Max(x1, x2) + 2 * stock) + _opt.ClearX;

        double u = Math.Clamp(op.SonPasoX, 0, stock);
        double w = hasArc ? 0 : Math.Max(0, op.SonPasoZ);
        double d = op.PasoDerinligi > 0 ? op.PasoDerinligi : Math.Max(stock - u, 0.001);
        int n = stock - u > 1e-4 ? (int)Math.Ceiling((stock - u) / d - 1e-9) : 0;
        double fFin = FinishFeed(op);
        string? comp = Comp(inner, zs > 0, op.Side);

        // o: profile bırakılan pay (yarıçapta). Dönen: telafili başlangıç noktası + kesme satırı
        (P2 S, string Cut) Pass(double o, double zEndStraight)
        {
            var a = new P2(z1, r1 + ts * o);
            if (!hasArc) return (a, $"G1 Z{N(zEndStraight)}");
            var b = new P2(z2, r2 + ts * o);
            var (s, e, rc) = CompArc(a, b, rad, ccw, ts, tg.Rn, zs, op.Name);
            return (s, ArcCode(ccw, 2 * e.R, e.Z, rc));
        }

        Comment($"TALAS {N(stock)}  PASO {N(d)} x {n}  SON PASO X{N(u)} Z{N(w)}" +
                (tg.Rn > 0 && hasArc ? $"  UC R{N(tg.Rn)} TELAFILI" : ""));

        // ---------- ÇEVRİM ----------
        if (_opt.UseCycles)
        {
            var (s, cut) = Pass(0, z2);
            var profile = new List<string>
            {
                $"G0 X{N(2 * s.R)}",
                $"G1 Z{N(s.Z)} F{N(fFin)}",
                cut,
                $"G1 X{N(clr)}"
            };

            Move("G0", comp, clr, zApp);
            var (ns, nf) = Labels(2, profile.Count);
            if (!hasArc)
            {
                Line($"G71 U{N(d)} R0.5");
                Line($"G71 P{ns} Q{nf} U{N(ts * 2 * u)} W{N(-zs * w)} F{N(op.Feed)}");
            }
            else
            {
                Line($"G73 U{N(ts * (stock - u))} W0 R{Math.Max(1, n)}");
                Line($"G73 P{ns} Q{nf} U{N(ts * 2 * u)} W0 F{N(op.Feed)}");
            }
            EmitProfile(ns, profile);
            Line($"G70 P{ns} Q{nf}");
            Move("G0", comp is null ? null : "G40", null, zApp - zs);
            return;
        }

        // ---------- AÇIK PASOLAR ----------
        Rapid(clr, zApp);
        bool finishIsLastRough = u < 1e-4;          // pay yoksa son kaba paso = son paso
        int roughCount = finishIsLastRough ? n - 1 : n;

        for (int k = 1; k <= roughCount; k++)
        {
            double o = u + (stock - u) * (n - k) / n;
            var (s, cut) = Pass(o, z2 - zs * w);
            Comment($"KABA PASO {k}/{n}");
            Rapid(2 * s.R, null);
            Line($"G1 Z{N(s.Z)} F{N(op.Feed)}");
            Line(cut);
            Rapid(clr, null);
            Rapid(null, zApp);
        }

        var (fs, fcut) = Pass(0, z2);
        Comment(finishIsLastRough ? $"SON PASO ({n}/{n})" : "SON PASO");
        Move("G0", comp, 2 * fs.R, null);
        Line($"G1 Z{N(fs.Z)} F{N(fFin)}");
        Line(fcut);
        Line($"G1 X{N(clr)}");
        Move("G0", comp is null ? null : "G40", null, zApp);

    }

    // ================================================================
    //  KÖŞE (pah / radüs) – telafili tek paso
    // ================================================================
    private void Corner(CamOperation op)
    {
        var tg = ToolGeo(op);
        int ts = op.IsInner ? -1 : 1;
        int zs = op.ZSign > 0 ? 1 : -1;
        WarnAngles(op, tg.Known);

        foreach (var c in op.CornerSpecs())
        {
            var pts = op.CornerPath(c, 2);
            var A = new P2(pts[0].Z, pts[0].R);
            var B = new P2(pts[^1].Z, pts[^1].R);

            double zApp = A.Z - c.ZDir * _opt.SafeZ;
            double clr = op.IsInner
                ? Math.Max(0, 2 * Math.Min(A.R, B.R) - _opt.ClearX)
                : 2 * Math.Max(A.R, B.R) + _opt.ClearX;
            string? comp = Comp(op.IsInner, c.ZDir > 0, op.Side);

            P2 qa;
            string cut;
            if (op.CornerArcOf(c) is { } ca)
            {
                var end = new P2(ca.Z2, ca.R2);
                var (s, e, rc) = CompArc(A, end, ca.Radius, ca.Ccw, ts, tg.Rn, zs, op.Name);
                qa = s;
                cut = ArcCode(ca.Ccw, 2 * e.R, e.Z, rc);
                CheckAngle(op, A, end, ArcProfile(A.Z, A.R, end.Z, end.R, ca.Radius, ca.Ccw), ts, zs, tg.Lim);
            }
            else
            {
                var (s, e) = CompLine(A, B, ts, tg.Rn, zs);
                qa = s;
                cut = $"G1 X{N(2 * e.R)} Z{N(e.Z)}";
                CheckAngle(op, A, B, null, ts, zs, tg.Lim);
            }

            if (c.ZDir > 0) Comment("AYNALANMIS KOSE");
            if (tg.Rn > 0) Comment($"UC R{N(tg.Rn)} TELAFILI");
            Rapid(clr, zApp);
            Move("G0", comp, 2 * qa.R, null);
            Line($"G1 Z{N(qa.Z)} F{N(FinishFeed(op))}");
            Line(cut);
            Rapid(clr, null);
            Move("G0", comp is null ? null : "G40", null, zApp);
        }
    }

    private void CheckAngle(CamOperation op, P2 a, P2 b, Func<double, double>? prof, int ts, int zs, double lim)
    {
        if (Math.Sign(b.Z - a.Z) != zs) return;   // takım ters yönde gidiyorsa bu kontrol geçerli değil

        double? z;
        if (prof is not null) z = AngleLimit(prof, a.Z, b.Z, ts, lim);
        else
        {
            double ang = Math.Atan2(-ts * (b.R - a.R), Math.Abs(b.Z - a.Z)) * 180 / Math.PI;
            z = ang > lim ? a.Z : null;
        }

        if (z is double zc)
            Warn($"{op.Name}: Z{N(zc)} sonrasında eğim takımın izin verdiği {N(lim)}°'yi aşıyor, " +
                 "takımın arka kenarı parçaya çarpabilir. Daha dar uçlu takım kullanın veya ters yönden işleyin.");
    }

    // ================================================================
    //  KANAL – takımın sol kenarı referans, gerekirse çoklu dalış
    // ================================================================
    private void Groove(CamOperation op, CamStock st)
    {
        op.EnsureGrooves();
        var tool = ToolCatalog.Find(op.ToolCode);
        double tw = tool is null ? 0 : ToolCatalog.Width(tool);
        if (tw <= 0) tw = op.ToolWidth;

        double zSafe = _opt.SafeZ;
        int i = 0;

        foreach (var g in op.Grooves.OrderByDescending(x => x.Right))
        {
            double width = g.Right - g.Left;
            double t = tw > 0 ? tw : width;
            if (tw <= 0)
                Warn($"{op.Name}: takım genişliği bilinmiyor, kanal genişliği ({N(width)}) kabul edildi.");
            else if (t > width + 1e-4)
                Warn($"{op.Name}: takım ({N(t)}) kanaldan ({N(width)}) geniş, kanal {N(t)} olarak açılır.");

            double clr = op.IsInner
                ? Math.Max(0, 2 * g.SurfaceR - _opt.ClearX)
                : 2 * g.SurfaceR + _opt.ClearX;
            double travel = op.IsInner ? clr : Math.Max(clr, st.OD + _opt.ClearX);
            var plunges = Plunges(g.Left, g.Right, t);

            Comment($"KANAL {++i}  Z{N(g.Right)} / Z{N(g.Left)}  W{N(width)}  D{N(g.Depth)}  " +
                    $"TAKIM {N(t)}  {plunges.Count} DALIS");

            if (op.IsInner) Rapid(clr, zSafe);
            else Rapid(travel, null);

            foreach (double z in plunges)
            {
                Rapid(null, z);
                Rapid(clr, null);
                Line($"G1 X{N(g.X)} F{N(op.Feed)}");
                Rapid(clr, null);
            }

            if (op.IsInner) Rapid(null, zSafe);
            else Rapid(travel, null);
        }
    }

    /// <summary>Sol kenar referanslı dalış Z'leri: sağdan sola, en fazla %80 bindirme.</summary>
    private static List<double> Plunges(double left, double right, double tw)
    {
        double zr = right - tw, zl = left;
        if (zr <= zl + 1e-4) return new List<double> { R4(zl) };

        int n = (int)Math.Ceiling((zr - zl) / (0.8 * tw) - 1e-9);
        var list = new List<double>();
        for (int k = 0; k <= n; k++) list.Add(R4(zr - (zr - zl) * k / n));
        return list;
    }

    // ================================================================
    //  DİŞ – G76 veya çok pasolu G32
    // ================================================================
    private void Thread(CamOperation op)
    {
        bool inner = op.IsInner;
        int into = inner ? 1 : -1;
        double h = Math.Max(0, op.Depth);
        double root = op.X + into * 2 * h;
        double zApp = op.Z - op.ZSign * Math.Max(_opt.SafeZ, 3 * op.Feed);
        double clr = inner ? Math.Max(0, op.X - _opt.ClearX) : op.X + _opt.ClearX;
        double first = Math.Clamp(op.PasoDerinligi, 0.02, Math.Max(0.02, h / 3));

        Comment($"DIS HATVE {N(op.Feed)}  H{N(h)}  ILK PASO {N(first)}");
        Rapid(clr, zApp);

        if (h <= 0)
        {
            Comment("DIS DERINLIGI 0 - TEK PASO");
            Rapid(op.X, null);
            Line($"G32 Z{N(op.ZEnd)} F{N(op.Feed)}");
            Rapid(clr, null);
            Rapid(null, zApp);
            return;
        }

        if (_opt.UseCycles)
        {
            Line("G76 P010060 Q20 R0.02");
            Line($"G76 X{N(root)} Z{N(op.ZEnd)} P{Um(h)} Q{Um(first)} F{N(op.Feed)}");
            return;
        }

        var depths = new List<double>();
        for (int k = 1; k < 500; k++)
        {
            double dk = Math.Min(h, first * Math.Sqrt(k));
            depths.Add(dk);
            if (dk >= h - 1e-6) break;
        }
        depths.Add(h);

        int i = 0;
        foreach (double dk in depths)
        {
            Comment($"DIS PASO {++i}/{depths.Count}");
            Rapid(op.X + into * 2 * dk, null);
            Line($"G32 Z{N(op.ZEnd)} F{N(op.Feed)}");
            Rapid(clr, null);
            Rapid(null, zApp);
        }
    }

    // ================================================================
    //  DELME / KILAVUZ / ALIN / KESME
    // ================================================================
    private void Drill(CamOperation op)
    {
        Rapid(0, op.Z + _opt.SafeZ);
        Line($"G1 Z{N(op.ZEnd)} F{N(op.Feed)}");
        Rapid(null, op.Z + _opt.SafeZ);
    }

    private void Tap(CamOperation op)
    {
        string rev = op.Spindle == MilYonu.M03 ? "M04" : "M03";
        double zApp = op.Z + _opt.SafeZ + 1;

        Rapid(0, zApp);
        Line($"G32 Z{N(op.ZEnd)} F{N(op.Feed)}");
        Line("M05");
        Line($"G97 S{op.Speed} {rev}");
        Line($"G32 Z{N(zApp)} F{N(op.Feed)}");
    }

    private void Facing(CamOperation op, CamStock st)
    {
        double z = -op.FaceAmount;
        double clr = st.OD + _opt.ClearX;

        Comment($"ALIN TEMIZLEME F{N(op.FaceAmount)}");
        Rapid(clr, z + _opt.SafeZ);
        Rapid(null, z);
        Line($"G1 X{N(op.X)} F{N(op.Feed)}");
        Rapid(null, z + _opt.SafeZ);
        Rapid(clr, null);
    }

    private void Parting(CamOperation op, CamStock st)
    {
        double clr = st.OD + _opt.ClearX;

        Comment($"KESME W{N(op.PartWidth)} T{N(op.ToolWidth)} - REFERANS SOL KENAR");
        Rapid(clr, null);
        Rapid(null, op.Z);
        Line($"G1 X{N(op.X)} F{N(op.Feed)}");
        Rapid(clr, null);
    }

    // ================================================================
    //  TELAFİ (CAM): uç merkezi yolu → hayali uç
    // ================================================================
    /// <summary>
    /// Yay telafisi. Uç merkezi eş merkezli yayda (R ± rn) gider; program hayali ucu yazar:
    /// hayali uç = merkez + (zs·rn, −ts·rn).
    /// </summary>
    private (P2 S, P2 E, double R) CompArc(P2 a, P2 b, double radius, bool ccw, int ts, double rn, int zs, string opName)
    {
        double R = Math.Abs(radius);
        if (rn <= 0 || R <= 0) return (a, b, R);

        var (cz, cr, ok) = ArcCenter(a.Z, a.R, b.Z, b.R, R, ccw);
        if (!ok) return (a, b, R);

        // Merkez malzeme tarafındaysa dışbükey (R + rn), takım tarafındaysa içbükey (R − rn)
        bool convex = ((a.R + b.R) / 2 - cr) * ts >= 0;
        double rc = convex ? R + rn : R - rn;
        if (rc <= 1e-3)
        {
            Warn($"{opName}: içbükey radüs R{N(R)} uç radyüsünden (R{N(rn)}) küçük, işlenemez. Telafisiz yazıldı.");
            return (a, b, R);
        }

        double k = rc / R;
        P2 Off(P2 p) => new(cz + (p.Z - cz) * k + zs * rn, cr + (p.R - cr) * k - ts * rn);
        return (Off(a), Off(b), rc);
    }

    /// <summary>Doğru (pah) telafisi: normal yönünde rn kaydır, hayali uca taşı.</summary>
    private static (P2 S, P2 E) CompLine(P2 a, P2 b, int ts, double rn, int zs)
    {
        if (rn <= 0) return (a, b);
        double dz = b.Z - a.Z, dr = b.R - a.R, L = Math.Sqrt(dz * dz + dr * dr);
        if (L < 1e-9) return (a, b);

        double nz = -dr / L, nr = dz / L;
        if (Math.Abs(nr) < 1e-9) { nz = 1; nr = 0; }          // dik alın: takım önde
        else if (nr * ts < 0) { nz = -nz; nr = -nr; }          // normal takım tarafına baksın

        P2 Off(P2 p) => new(p.Z + rn * nz + zs * rn, p.R + rn * nr - ts * rn);
        return (Off(a), Off(b));
    }

    /// <summary>Kesme yönünde ilerlerken iniş açısının sınırı aştığı ilk Z (yoksa null).</summary>
    private static double? AngleLimit(Func<double, double> prof, double z1, double z2, int ts, double limDeg)
    {
        const int n = 400;
        double dz = (z2 - z1) / n;
        if (Math.Abs(dz) < 1e-9) return null;
        double tan = Math.Tan(Math.Clamp(limDeg, 0, 89) * Math.PI / 180);

        for (int k = 0; k < n; k++)
        {
            double za = z1 + dz * k;
            double desc = -ts * (prof(za + dz) - prof(za)) / Math.Abs(dz);
            if (desc > tan) return R4(za);
        }
        return null;
    }

    private string? Comp(bool inner, bool towardZPlus, double side)
    {
        if (_opt.Telafi != TelafiModu.Makine) return null;
        bool g42 = inner == towardZPlus;
        if (side < 0) g42 = !g42;
        return g42 ? "G42" : "G41";
    }

    // ================================================================
    //  GEOMETRİ YARDIMCILARI
    // ================================================================

    private static (double Stock, double RawD, double MinIdZ, int EmptyCells)
    MeasureInnerTurningStock(
        StockModel m, Func<double, double> prof, double z1, double z2)
    {
        double lo = Math.Max(Math.Min(z1, z2), m.ZMin);
        double hi = Math.Min(Math.Max(z1, z2), m.ZMax);

        if (hi <= lo || m.Count == 0)
            return (0, 0, double.NaN, 0);

        double maxStock = 0;
        double minInnerR = double.PositiveInfinity;
        double minIdZ = double.NaN;
        int emptyCells = 0;

        int first = Math.Clamp((int)Math.Floor((lo - m.ZMin) / m.Step), 0, m.Count - 1);
        int last = Math.Clamp((int)Math.Ceiling((hi - m.ZMin) / m.Step) - 1, 0, m.Count - 1);

        for (int i = first; i <= last; i++)
        {
            double cellLo = m.ZMin + i * m.Step;
            double a = Math.Max(lo, cellLo);
            double b = Math.Min(hi, cellLo + m.Step);
            if (b <= a) continue;

            double innerR = m.Inner[i];
            double outerR = m.Outer[i];

            // Yalnızca duvarı kalmamış kesiti atla.
            // İç yarıçap 0 ama dış yarıçap pozitifse kesit DOLUDUR.
            if (outerR <= innerR)
            {
                emptyCells++;
                continue;
            }

            double mid = (a + b) * 0.5;

            if (innerR < minInnerR)
            {
                minInnerR = innerR;
                minIdZ = mid;
            }

            double targetR = Math.Max(prof(a), Math.Max(prof(mid), prof(b)));
            maxStock = Math.Max(maxStock, targetR - innerR);
        }

        if (double.IsPositiveInfinity(minInnerR))
            return (0, 0, double.NaN, emptyCells);

        return (maxStock, 2 * minInnerR, minIdZ, emptyCells);
    }

    private static double MaxStock(StockModel m, Func<double, double> prof, double z1, double z2, bool inner)
    {
        double lo = Math.Max(Math.Min(z1, z2), m.ZMin), hi = Math.Min(Math.Max(z1, z2), m.ZMax);
        if (hi <= lo) return 0;
        int n = Math.Max(4, (int)((hi - lo) / m.Step));
        double best = 0;
        for (int k = 0; k <= n; k++)
        {
            double z = Math.Clamp(lo + (hi - lo) * k / n, m.ZMin + m.Step / 2, m.ZMax - m.Step / 2);
            double raw = inner ? m.InnerAt(z) : m.OuterAt(z);
            best = Math.Max(best, inner ? prof(z) - raw : raw - prof(z));
        }
        return best;
    }

    private static double RawD(StockModel m, double z1, double z2, bool inner)
    {
        if (z1 > z2) (z1, z2) = (z2, z1);
        double best = inner ? double.MaxValue : 0;
        int n = Math.Max(2, (int)((z2 - z1) / m.Step));
        for (int k = 0; k <= n; k++)
        {
            double z = Math.Clamp(z1 + (z2 - z1) * k / n, m.ZMin + m.Step / 2, m.ZMax - m.Step / 2);
            double v = inner ? m.InnerAt(z) : m.OuterAt(z);
            best = inner ? Math.Min(best, v) : Math.Max(best, v);
        }
        return 2 * best;
    }

    /// <summary>Yay merkezi. G3: merkez hareket yönünün solunda (X+ üst, Z+ sağ).</summary>
    private static (double Cz, double Cr, bool Ok) ArcCenter(double z1, double r1, double z2, double r2, double radius, bool ccw)
    {
        double R = Math.Abs(radius), dz = z2 - z1, dr = r2 - r1, c = Math.Sqrt(dz * dz + dr * dr);
        if (c < 1e-9 || R < c / 2 - 1e-9) return (0, 0, false);
        double h = Math.Sqrt(Math.Max(0, R * R - c * c / 4));
        double side = ccw ? 1 : -1;
        return ((z1 + z2) / 2 - side * dr / c * h, (r1 + r2) / 2 + side * dz / c * h, true);
    }

    private static Func<double, double> ArcProfile(double z1, double r1, double z2, double r2, double radius, bool ccw)
    {
        var (cz, cr, ok) = ArcCenter(z1, r1, z2, r2, radius, ccw);
        double dz = z2 - z1, dr = r2 - r1;
        if (!ok) return z => Math.Abs(dz) < 1e-9 ? r1 : r1 + dr * (z - z1) / dz;

        double R = Math.Abs(radius);
        double s = r1 + r2 >= 2 * cr ? 1 : -1;
        return z => cr + s * Math.Sqrt(Math.Max(0, R * R - (z - cz) * (z - cz)));
    }

    private static double FinishFeed(CamOperation op) =>
        op.SonPasoIlerleme > 0 ? op.SonPasoIlerleme : op.Feed;

    // ================================================================
    //  SATIR YARDIMCILARI
    // ================================================================
    private (int ns, int nf) Labels(int headLines, int count)
    {
        if (_opt.LineNumbers)
        {
            int ns = _line + _opt.LineStep * (headLines + 1);
            return (ns, ns + _opt.LineStep * (count - 1));
        }
        int s = _label;
        _label += Math.Max(100, count);
        return (s, s + count - 1);
    }

    private void EmitProfile(int ns, List<string> lines)
    {
        for (int k = 0; k < lines.Count; k++)
        {
            if (_opt.LineNumbers) Line(lines[k]);
            else Raw($"N{ns + k} {lines[k]}");
        }
    }

    private static string ArcCode(bool ccw, double x, double z, double r) =>
        $"{(ccw ? "G3" : "G2")} X{N(x)} Z{N(z)} R{N(r)}";

    private void Move(string g, string? extra, double? x, double? z)
    {
        var s = new StringBuilder(g);
        if (extra is not null) s.Append(' ').Append(extra);
        if (x is double xv) s.Append(" X").Append(N(xv));
        if (z is double zv) s.Append(" Z").Append(N(zv));
        Line(s.ToString());
    }

    private void Rapid(double? x, double? z) => Move("G0", null, x, z);
    private void Warn(string s) { if (!Warnings.Contains(s)) Warnings.Add(s); }
    private void Comment(string text) => Line($"({Clean(text)})");
    private void Note(string text) => Raw($"({Clean(text)})");

    private void Line(string code)
    {
        if (_opt.LineNumbers)
        {
            _line += _opt.LineStep;
            _sb.Append('N').Append(_line).Append(' ');
        }
        _sb.AppendLine(code);
    }

    private void Raw(string text) => _sb.AppendLine(text);

    private static double R4(double v) => Math.Round(v, 4);
    private static string N(double v) => Math.Round(v, 4).ToString("0.###", Inv);
    private static string Um(double mm) => ((int)Math.Round(mm * 1000)).ToString(Inv);
    private static string Clean(string s) => Ascii(s ?? "").ToUpperInvariant();

    private static string Ascii(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            sb.Append(c switch
            {
                'ç' => 'c',
                'Ç' => 'C',
                'ğ' => 'g',
                'Ğ' => 'G',
                'ı' => 'i',
                'İ' => 'I',
                'ö' => 'o',
                'Ö' => 'O',
                'ş' => 's',
                'Ş' => 'S',
                'ü' => 'u',
                'Ü' => 'U',
                'κ' => 'K',
                'ε' => 'E',
                '°' => ' ',
                '(' or ')' => ' ',
                _ => c
            });
        }
        return sb.ToString();
    }
}
