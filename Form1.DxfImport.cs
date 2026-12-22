using SmTurn.Dxf;
using SmTurn.Services;
using SmTurn.UI.Controls;

namespace SmTurn;

public partial class Form1
{
    private FrmDxfPick? dxfPick;
    private readonly Dictionary<OpTip, string> dxfLastTool = new();

    private void InitDxfImport()
    {
        var mnuDxf = new ToolStripMenuItem("DXF'ten İşlem Ekle…", null, (_, _) => ImportDxf());
        if (menuMain.Items.Count > 0 && menuMain.Items[0] is ToolStripMenuItem file)
            file.DropDownItems.Insert(Math.Min(3, file.DropDownItems.Count), mnuDxf);

        var btnDxf = new ToolStripButton("DXF")
        {
            DisplayStyle = ToolStripItemDisplayStyle.Text,
            ToolTipText = "DXF çizimini aç, çizgi seçerek işlem ekle"
        };
        btnDxf.Click += (_, _) => ImportDxf();
        toolMain.Items.Add(btnDxf);
    }

    private void ImportDxf()
    {
        EndDimEdit(true);
        StopSimulation();

        // Pencere açıksa öne getir (modeless: stok paneli kullanılabilir kalır)
        if (dxfPick is { IsDisposed: false })
        {
            dxfPick.Activate();
            return;
        }

        dxfPick = new FrmDxfPick(
            () => project,
            AddFromDxf,
            tip => dxfLastTool.TryGetValue(tip, out var c) ? c : null);
        dxfPick.FormClosed += (_, _) => dxfPick = null;
        dxfPick.Show(this);
    }

    // ------------------------------------------------------------------
    //  Seçilen çizgiden işlem oluştur
    // ------------------------------------------------------------------
    private DxfPickResult AddFromDxf(DxfPickRequest req)
    {
        var s = req.Sel;

        string? error = Validate(req.Tip, s);
        if (error is not null) return new DxfPickResult(false, error);

        EndDimEdit(true);
        StopSimulation();

        // Normal "Operasyon Ekle" akışını kullan, yeni eklenen işlemi bul
        var before = project.Operations.ToHashSet();
        AddOperation(req.Tip);
        var op = project.Operations.FirstOrDefault(o => !before.Contains(o));
        if (op is null) return new DxfPickResult(false, "İşlem eklenemedi.");

        ApplyGeometry(op, req.Tip, s);
        ApplyTool(op, req.ToolCode);

        process = CamProcess.Resolve(project);
        dirty = true;
        dxfLastTool[req.Tip] = req.ToolCode;

        SelectOperation(op);
        opList.Invalidate();
        picCanvas.Invalidate();

        return new DxfPickResult(true,
            $"{CamUi.EnumText(req.Tip)} eklendi · {req.ToolCode} · Ø{DxfUi.F(op.X)} · Z{DxfUi.F(op.Z)}");
    }

    private static string? Validate(OpTip tip, DxfSel s)
    {
        const double tol = 0.01;
        bool turn = tip is OpTip.DisTorna or OpTip.IcTorna or OpTip.DisDisAcma or OpTip.IcDisAcma;

        if (turn && s.AllVertical) return "Dikey çizgi bu işlem için uygun değil; yatay çizgiyi seçin.";
        if (turn && s.Length < tol) return "Seçimin boyu sıfır.";
        if (tip is OpTip.DisKanal or OpTip.IcKanal && s.Length < tol)
            return "Kanal için kanal dibindeki yatay çizgiyi seçin (veya Ctrl ile iki yanağı + dibi).";
        if (tip is OpTip.Delme or OpTip.Kilavuz && s.FlatR < tol)
            return "Delik çizgisini (eksene paralel iç çizgi) seçin.";
        return null;
    }

    private static void ApplyGeometry(CamOperation op, OpTip tip, DxfSel s)
    {
        const double tol = 0.01;

        // DXF ölçüleri kalsın; kalan malzemeye göre otomatik çap hesabı kapatılır
        op.AutoPosition = false;
        op.CutDir = ZYonu.ZEksi;

        switch (tip)
        {
            case OpTip.DisTorna:
            case OpTip.IcTorna:
                op.X = 2 * s.FlatR;
                op.Z = s.ZFront;
                op.Length = s.Length;
                if (s.HasArc && s.ProfileArc)
                {
                    op.ProfileRadius = s.ArcRadius;
                    // Dışta ortası yüksek yay = bombeli; içte tersi
                    op.ProfileType = s.ArcMidHigh != s.Inner ? ProfilTipi.Bombeli : ProfilTipi.Cukur;
                }
                else op.ProfileRadius = 0;
                break;

            case OpTip.KoseIsleme:
                op.Corner = s.Inner
                    ? (s.CornerFront ? KoseKonumu.IcOn : KoseKonumu.IcArka)
                    : (s.CornerFront ? KoseKonumu.DisOn : KoseKonumu.DisArka);
                op.X = 2 * (s.Inner ? s.RMin : s.RMax);
                op.Z = s.CornerFront ? s.ZFront : s.ZBack;
                if (s.CornerIsArc)
                {
                    op.CornerType = KoseTipi.Radus;
                    op.CornerSize = s.ArcRadius;
                }
                else
                {
                    op.CornerType = KoseTipi.Pah;
                    op.CornerSize = s.CornerDz > tol ? s.CornerDz : s.CornerDr;
                    op.ChamferAngle = s.CornerDz > tol ? Math.Round(s.CornerAngle, 2) : 45;
                }
                break;

            case OpTip.DisKanal:
            case OpTip.IcKanal:
                op.Z = (s.ZFront + s.ZBack) / 2;        // kanal ortası
                op.Length = s.Length;                    // kanal genişliği
                op.X = 2 * (s.Inner ? s.RMax : s.RMin);  // dip çapı
                break;

            case OpTip.DisDisAcma:
            case OpTip.IcDisAcma:
                op.X = 2 * (s.Inner ? s.RMin : s.RMax);
                op.Z = s.ZFront;
                op.Length = s.Length;
                break;

            case OpTip.Delme:
            case OpTip.Kilavuz:
                op.X = 2 * s.FlatR;
                op.Z = Math.Min(0, s.ZFront);
                op.Length = Math.Max(tol, op.Z - s.ZBack);
                break;

            case OpTip.AlinTemizleme:
                op.X = 2 * s.RMin;                       // bitiş çapı (dolu parçada 0)
                op.Z = 0;
                break;

            case OpTip.Kesme:
                op.X = 2 * s.RMin;                       // kesme çapı (dolu parçada 0)
                op.Z = s.ZBack;                          // parçanın arka yüzü
                break;
        }
    }

    private static void ApplyTool(CamOperation op, string code)
    {
        op.ToolCode = code;

        // İş mili yönünü takımdan al (CuttingTool'daki MilYonu tipindeki özellik)
        var tool = ToolCatalog.Find(code);
        if (tool is null) return;
        var p = tool.GetType().GetProperties().FirstOrDefault(x => x.PropertyType == typeof(MilYonu) && x.CanRead);
        if (p?.GetValue(tool) is MilYonu m) op.Spindle = m;
    }
}
