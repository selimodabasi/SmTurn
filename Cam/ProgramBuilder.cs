using System.Globalization;

namespace SmTurn;

public sealed record GResult(string Code, IReadOnlyList<GWarning> Warnings, string Extension)
{
    public bool HasErrors => Warnings.Any(w => w.Level == WarnLevel.Hata);
}

public sealed class ProgramBuilder
{
    private readonly JobInfo job;
    private readonly IReadOnlyList<JobOp> ops;
    private readonly MachineSettings set;
    private readonly PostDefinition post;
    private readonly NcWriter w;
    private readonly List<GWarning> warns = new();
    private JobOp op = null!;
    private int xs = 1;      // X işareti (+1 / -1)
    private int curRpm;

    private ProgramBuilder(JobInfo job, IReadOnlyList<JobOp> ops, MachineSettings set, PostDefinition post)
    {
        this.job = job; this.ops = ops; this.set = set; this.post = post;
        w = new NcWriter(post);
    }

    public static GResult Build(JobInfo job, IReadOnlyList<JobOp> ops,
                                MachineSettings? set = null, PostDefinition? post = null)
    {
        set ??= MachineSettings.Current;
        post ??= PostLibrary.Get(set.PostName);
        var b = new ProgramBuilder(job, ops, set, post);
        b.Run();
        return new GResult(b.w.ToString(), b.warns, post.Extension);
    }

    // =====================================================================
    private void Run()
    {
        Validate();
        Header();

        w.Line(post.SafetyBlock);
        if (set.WriteG50 && set.MaxRpm > 0)
            w.Line(post.MaxRpmFormat.Replace("{S}", set.MaxRpm.ToString(CultureInfo.InvariantCulture)));
        GoSafe();

        if (job.BarFeed && set.BarFeedPos == BoruSurmeYeri.ProgramBasi) BarFeed();

        JobTool? tool = null;
        SpindleDir? spin = null;

        for (int i = 0; i < ops.Count; i++)
        {
            op = ops[i];
            var t = op.Tool;

            w.Comment($"{i + 1}. {op.Name} - {ToolCode(t)}");
            foreach (var x in op.Warnings) w.Comment(x.LevelText + ": " + x.Message);

            // ---- Takım: farklıysa güvenli konuma git, sonra T0202 ----
            bool sameTool = tool != null && tool.Number == t.Number && tool.OffsetOrNumber == t.OffsetOrNumber;
            if (!sameTool)
            {
                if (tool != null) GoSafe();
                w.Line(ToolCode(t));
                w.ResetModal();
                tool = t;
            }
            xs = XSign(t);

            // ---- İş mili: yön aynıysa M05 yok, farklıysa M05 ----
            if (spin != null && spin != t.Spindle) { w.Line(post.SpindleStop); spin = null; }
            if (spin == null)
            {
                w.Line($"G97 S{op.Rpm} {SpindleCode(t.Spindle)}");
                spin = t.Spindle; curRpm = op.Rpm;
            }
            else if (curRpm != op.Rpm) { w.Line($"G97 S{op.Rpm}"); curRpm = op.Rpm; }

            // ---- Soğutma: her operasyon başında aç ----
            if (job.Coolant) w.Line(set.CoolantOn);

            // ---- Yaklaşma: parça dışı nokta ----
            double ax = ApproachX() * xs;
            w.Move("G00", ax, null);
            w.Move("G00", null, set.ClearZ);

            foreach (var it in op.Items) Emit(it, null, false);

            // ---- Geri çekilme: önce X (dışta dışarı, içte merkeze), sonra Z ----
            w.Move("G00", ax, null);
            w.Move("G00", null, set.ClearZ);

            // ---- Soğutma: her operasyon sonunda kapat ----
            if (job.Coolant) w.Line(set.CoolantOff);
        }

        w.Comment("PROGRAM SONU");
        GoSafe();
        if (spin != null) w.Line(post.SpindleStop);
        if (job.BarFeed && set.BarFeedPos == BoruSurmeYeri.ProgramSonu) BarFeed();
        foreach (var l in post.Footer) w.Raw(Expand(l));
    }

    // =====================================================================
    private void Header()
    {
        foreach (var l in post.Header) w.Raw(Expand(l));
        w.Comment("PROJE: " + job.ProjectName);
        w.Comment("TARIH: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(set.Operator)) w.Comment("OPERATOR: " + set.Operator);
        w.Comment("POST: " + post.Name);
        if (job.StockText.Length > 0) w.Comment("HAM: " + job.StockText);
        w.Comment("SOGUTMA: " + (job.Coolant ? "ACIK" : "KAPALI"));
        if (job.BarFeed) w.Comment($"BORU SURME: {w.Num(job.BarFeedLength)} MM");
        w.Comment("OPERASYONLAR:");
        for (int i = 0; i < ops.Count; i++)
            w.Comment($"{i + 1}. {ops[i].Name} - {ToolCode(ops[i].Tool)} {ops[i].Tool.Name}");
        foreach (var x in warns) w.Comment($"{x.LevelText}: {x.Op} - {x.Message}");
    }

    private void Validate()
    {
        if (ops.Count == 0) warns.Add(new("Program", "Hiç operasyon yok.", WarnLevel.Hata));
        if (job.BarFeed && job.BarFeedLength <= 0)
            warns.Add(new("Boru Sürme", "Sürme boyu girilmedi.", WarnLevel.Hata));
        if (job.BarFeed && string.IsNullOrWhiteSpace(set.BarFeedMCode))
            warns.Add(new("Boru Sürme", "Ayarlarda boru sürme M kodu boş.", WarnLevel.Hata));

        foreach (var o in ops)
        {
            void Add(string m, WarnLevel l = WarnLevel.Hata) => warns.Add(new(o.Name, m, l));

            if (o.Tool.Number is <= 0 or > 99) Add("Takım numarası geçersiz (1–99).");
            if (o.Rpm <= 0) Add("Devir girilmedi.");
            if (o.Feed <= 0) Add("İlerleme (mm/dak) girilmedi.");
            if (set.WriteG50 && o.Rpm > set.MaxRpm)
                Add($"Devir {o.Rpm}, G50 sınırı {set.MaxRpm}. Makine {set.MaxRpm} devirde çalışır.", WarnLevel.Uyari);
            if (o.FinishAllowance > 0 && (o.FinishRpm <= 0 || o.FinishFeed <= 0))
                Add("Finiş pasosu girildi ama finiş devri veya finiş ilerlemesi boş.");
            if (o.Items.Count == 0) Add("Takım yolu üretilmedi.", WarnLevel.Uyari);

            foreach (var t in o.Items.OfType<NcThread>())
            {
                if (t.Lead <= 0) Add("Diş hatvesi girilmedi.");
                if (t.Height <= 0 || t.FirstDepth <= 0) Add("Diş yüksekliği veya ilk paso derinliği girilmedi.");
                if (t.FinishPasses is < 1 or > 99 || t.Chamfer is < 0 or > 99) Add("G76 P değerleri 0–99 aralığında olmalı.");
            }
            warns.AddRange(o.Warnings);
        }
    }

    // =====================================================================
    private void Emit(NcItem it, int? label, bool force)
    {
        switch (it)
        {
            case NcRapid r:
                w.Move("G00", r.X * xs, r.Z, null, "", label, force);
                break;
            case NcLine l:
                w.Move("G01", l.X * xs, l.Z, l.F, "", label, force);
                break;
            case NcArc a:
                bool cw = xs > 0 ? a.CW : !a.CW;          // X− tarafında yön ters
                w.Move(cw ? "G02" : "G03", a.X * xs, a.Z, a.F,
                       $"I{w.Num(a.I * xs)} K{w.Num(a.K)}", label, true);
                break;
            case NcDwell d:
                w.Line(post.DwellFormat
                    .Replace("{SEC}", w.Num(d.Seconds))
                    .Replace("{MS}", ((int)Math.Round(d.Seconds * 1000)).ToString(CultureInfo.InvariantCulture)), label);
                break;
            case NcComment c:
                w.Comment(c.Text);
                break;
            case NcRough r:
                EmitRough(r);
                break;
            case NcThread t:
                EmitThread(t);
                break;
        }
    }

    private void EmitRough(NcRough r)
    {
        var c = r.Contour;
        if (c.Count == 0) { Warn("G71 konturu boş.", WarnLevel.Hata); return; }
        if (c[0] is not (NcRapid { Z: null } or NcLine { Z: null }))
            Warn("G71 konturunun ilk satırı yalnız X içermeli (Fanuc Tip I).", WarnLevel.Hata);
        CheckTypeI(c);

        string u = w.Num(r.AllowX * (op.Internal ? -1 : 1) * xs);
        string wz = w.Num(r.AllowZ);

        if (post.Cycles == CycleFormat.IkiBlok)
        {
            w.Line($"G71 U{w.Num(r.Depth)} R{w.Num(r.Retract)}");
            w.Line($"G71 P{{NS}} Q{{NF}} U{u} W{wz} F{w.Num(op.Feed)}");
        }
        else
            w.Line($"G71 P{{NS}} Q{{NF}} U{u} W{wz} D{Um(r.Depth)} F{w.Num(op.Feed)}");
        int idx = w.Count - 1;

        w.ResetModal();
        int ns = 0, nf = 0;
        for (int i = 0; i < c.Count; i++)
        {
            int? lab = null;
            if (i == 0) lab = ns = w.NewLabel();
            if (i == c.Count - 1) { if (i == 0) nf = ns; else lab = nf = w.NewLabel(); }
            Emit(c[i], lab, i == 0 || i == c.Count - 1);
        }
        w.Patch(idx, "{NS}", ns.ToString(CultureInfo.InvariantCulture));
        w.Patch(idx, "{NF}", nf.ToString(CultureInfo.InvariantCulture));
        w.ResetModal();

        if (r.Finish)
        {
            if (op.FinishRpm > 0 && op.FinishRpm != curRpm) { w.Line($"G97 S{op.FinishRpm}"); curRpm = op.FinishRpm; }
            w.Line($"G70 P{ns} Q{nf}");          // finiş ilerlemesi kontur satırlarındaki F'den gelir
            w.ResetModal();
        }
    }

    /// <summary>Fanuc 0 G71 Tip I: X tek yönde, Z yalnız eksi yönde ilerlemeli (çukur yok).</summary>
    private void CheckTypeI(IReadOnlyList<NcItem> c)
    {
        double? px = null, pz = null;
        int dir = op.Internal ? -1 : 1;
        foreach (var it in c)
        {
            var (x, z) = it switch
            {
                NcRapid r => (r.X, r.Z),
                NcLine l => (l.X, l.Z),
                NcArc a => ((double?)a.X, (double?)a.Z),
                _ => ((double?)null, (double?)null)
            };
            if (x is double xv)
            {
                if (px is double p && (xv - p) * dir < -1e-4)
                {
                    Warn("Kontur çukur (geri dönüş) içeriyor. Fanuc 0 G71 bunu işleyemez. " +
                         "Ayarlar > Kaba işleme > CAM_Pasolari seçin.", WarnLevel.Hata);
                    return;
                }
                px = xv;
            }
            if (z is double zv)
            {
                if (pz is double q && zv > q + 1e-4)
                {
                    Warn("Konturda Z yönünde geri dönüş var (G71 Tip I desteklemez).", WarnLevel.Hata);
                    return;
                }
                pz = zv;
            }
        }
    }

    private void EmitThread(NcThread t)
    {
        if (post.ThreadPerRev) w.Line(post.FeedPerRev);
        w.Move("G00", t.XStart * xs, t.ZStart);

        bool taper = Math.Abs(t.Taper) > 1e-9;
        if (post.Cycles == CycleFormat.IkiBlok)
        {
            w.Line($"G76 P{t.FinishPasses:00}{t.Chamfer:00}{t.Angle:00} Q{Um(t.MinDepth)} R{w.Num(t.FinishAllow)}");
            w.Line($"G76 X{w.Num(t.XRoot * xs)} Z{w.Num(t.ZEnd)}" +
                   (taper ? $" R{w.Num(t.Taper * xs)}" : "") +
                   $" P{Um(t.Height)} Q{Um(t.FirstDepth)} F{w.Num(t.Lead)}");     // F = hatve
        }
        else
        {
            w.Line($"G76 X{w.Num(t.XRoot * xs)} Z{w.Num(t.ZEnd)}" +
                   (taper ? $" I{w.Num(t.Taper * xs)}" : "") +
                   $" K{Um(t.Height)} D{Um(t.FirstDepth)} F{w.Num(t.Lead)} A{t.Angle}");
        }

        if (post.ThreadPerRev) w.Line(post.FeedPerMin);
        w.ResetModal();
    }

    // =====================================================================
    private void GoSafe()
    {
        w.Move("G00", null, set.SafeZ);          // önce Z: takım parçadan / delikten çıkar
        w.Move("G00", set.SafeX * xs, null);
    }

    private void BarFeed()
    {
        w.Comment($"BORU SURME {w.Num(job.BarFeedLength)} MM");
        string txt = set.BarFeedFormat
            .Replace("{M}", set.BarFeedMCode)
            .Replace("{L}", w.Num(job.BarFeedLength));
        foreach (var l in txt.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            w.Line(l);
        w.ResetModal();
    }

    private double ApproachX() =>
        op.Internal ? Math.Max(0, op.EnvelopeX - set.ClearX) : op.EnvelopeX + set.ClearX;

    private int XSign(JobTool t) => set.XSide switch
    {
        XYerlesim.M03Pozitif_M04Negatif => t.Spindle == SpindleDir.M03 ? 1 : -1,
        XYerlesim.M03Negatif_M04Pozitif => t.Spindle == SpindleDir.M03 ? -1 : 1,
        _ => 1
    };

    private string ToolCode(JobTool t) => post.ToolFormat
        .Replace("{T2}", t.Number.ToString("00", CultureInfo.InvariantCulture))
        .Replace("{O2}", t.OffsetOrNumber.ToString("00", CultureInfo.InvariantCulture));

    private string SpindleCode(SpindleDir d) => d == SpindleDir.M03 ? post.SpindleCW : post.SpindleCCW;

    private string Expand(string l) => l
        .Replace("{PROG}", set.ProgramNumber.ToString("0000", CultureInfo.InvariantCulture))
        .Replace("{END}", set.EndCode.ToString());

    private static string Um(double mm) =>
        ((int)Math.Round(mm * 1000)).ToString(CultureInfo.InvariantCulture);   // Fanuc: µm, ondalık noktasız

    private void Warn(string msg, WarnLevel lvl)
    {
        var g = new GWarning(op.Name, msg, lvl);
        warns.Add(g);
        w.Comment(g.LevelText + ": " + msg);
    }
}
