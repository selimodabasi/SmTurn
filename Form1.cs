using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmTurn.Services;
using SmTurn.UI.Controls;

namespace SmTurn;

public partial class Form1 : Form
{
    // ================================================================
    //  RENKLER
    // ================================================================
    private static readonly Color C_Back = Color.FromArgb(18, 23, 30);
    private static readonly Color C_Grid = Color.FromArgb(26, 32, 42);
    private static readonly Color C_GridMajor = Color.FromArgb(36, 44, 56);
    private static readonly Color C_Axis = Color.FromArgb(200, 70, 70);
    private static readonly Color C_Stock = Color.FromArgb(70, 0, 122, 204);
    private static readonly Color C_StockEdge = Color.FromArgb(0, 140, 230);
    private static readonly Color C_Chuck = Color.FromArgb(70, 76, 88);
    private static readonly Color C_ChuckEdge = Color.FromArgb(110, 118, 132);
    private static readonly Color C_Op = Color.Orange;
    private static readonly Color C_OpSel = Color.Lime;
    private static readonly Color C_Shank = Color.FromArgb(120, 128, 142);
    private static readonly Color C_ShankEdge = Color.FromArgb(170, 178, 190);
    private static readonly Color C_Insert = Color.FromArgb(214, 160, 40);
    private static readonly Color C_InsertEdg = Color.FromArgb(140, 100, 20);
    private static readonly Color C_TextDim = Color.FromArgb(140, 150, 165);

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly JsonSerializerOptions ProjectJson = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    // ================================================================
    //  DURUM
    // ================================================================
    private CamProject project = new();
    private ProcessResult process;
    private CamOperation? selectedOperation;
    private string? currentFile;
    private bool dirty;
    private int opCounter;

    private float viewScale = 3f;
    private PointF viewOrigin;
    private bool userView, panning;
    private Point lastMouse;

    private readonly System.Windows.Forms.Timer simTimer = new() { Interval = 30 };
    private int simIndex = -1;
    private float simT;

    private readonly ContextMenuStrip cmsAddOp = new();
    private readonly OperationListView opList;

    public Form1()
    {
        InitializeComponent();
        Icon = AppIcon.Value;
        ShowIcon = true;

        // Eski FlowLayoutPanel yerine animasyonlu liste
        opList = new OperationListView { Dock = DockStyle.Fill };
        pnlLeft.Controls.Remove(flpOperations);
        flpOperations.Dispose();
        pnlLeft.Controls.Add(opList);
        opList.BringToFront();

        ToolCatalog.Load();                       // önce takımlar (başlangıç sayfası durum çubuğunu günceller)
        process = CamProcess.Resolve(project);
        BuildAddOperationMenus();
        ApplyTheme();
        WireEvents();
        InitInteraction();
        InitEasyMode();
        InitDimensions();
        InitFacePart();
        InitDxfImport();

        ProjectFiles.JsonOptions = ProjectJson;
        InitStartPage();                          // EN SONDA: açılışta başlangıç sayfası
    }


    // ================================================================
    //  KURULUM
    // ================================================================
    private void ApplyTheme()
    {
        var r = new CamDarkRenderer();
        ToolStripManager.Renderer = r;
        r.Apply(menuMain);
        r.Apply(toolMain);
        r.Apply(statusMain);
        r.Apply(cmsAddOp);
    }

    private void BuildAddOperationMenus()
    {
        foreach (OpTip tip in Enum.GetValues<OpTip>())
        {
            var a = new ToolStripMenuItem(CamUi.EnumText(tip));
            a.Click += (_, _) => AddOperation(tip);
            btnAddOp.DropDownItems.Add(a);

            var b = new ToolStripMenuItem(CamUi.EnumText(tip));
            b.Click += (_, _) => AddOperation(tip);
            cmsAddOp.Items.Add(b);
        }
    }
    private void OpenSimulation()
{
    if (!hasProject || project.Stock == null) return;

    if (project.Operations.Count == 0)
    {
        MessageBox.Show(this, "Simülasyon için en az bir operasyon ekleyin.", "SmTurn");
        return;
    }

    try
    {
        EndDimEdit(true);
        string nc = GCodeForm.GenerateForSimulation(project);

        // Modal: simülasyon açıkken ana projedeki operasyon sırası değişmesin.
        using var sim = new FrmSimulation(project, nc);
        sim.ShowDialog(this);
    }
    catch (Exception ex) when (ex is NotSupportedException or FormatException
                                  or InvalidOperationException)
    {
        MessageBox.Show(this, ex.Message, "Simülasyon başlatılamadı",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}


    private void WireEvents()
    {
        Load += (_, _) => OpenFromCommandLine();   // Gezginde .smt'ye çift tıklandıysa onu aç
        FormClosing += (_, e) =>
        {
            EndDimEdit(true);
            StopSimulation();
            if (!ConfirmDiscard()) e.Cancel = true;
        };

        FormClosed += (_, _) => { simTimer.Dispose(); cmsAddOp.Dispose(); };

        mnuNew.Click += (_, _) => NewProject(false);
        btnNew.Click += (_, _) => NewProject(false);
        mnuOpen.Click += (_, _) => OpenProject();
        btnOpen.Click += (_, _) => OpenProject();
        mnuSave.Click += (_, _) => SaveProject(false);
        btnSave.Click += (_, _) => SaveProject(false);
        mnuSaveAs.Click += (_, _) => SaveProject(true);
        mnuExit.Click += (_, _) => Close();

        mnuFit.Click += (_, _) => FitView();
        btnFit.Click += (_, _) => FitView();

        mnuToolLibrary.Click += (_, _) => OpenToolLibrary();
        btnTools.Click += (_, _) => OpenToolLibrary();
        btnStock.Click += (_, _) => SelectOperation(null);

        mnuGCode.Click += (_, _) => ShowGCode();
        btnGCode.Click += (_, _) => ShowGCode();
        btnSimulation.Click += (_, _) => OpenSimulation();


        btnDeleteOp.Click += (_, _) => DeleteSelected();
        btnDeleteOperation.Click += (_, _) => DeleteSelected();
        btnMoveUp.Click += (_, _) => MoveSelected(-1);
        btnMoveDown.Click += (_, _) => MoveSelected(1);
        btnAddOperation.Click += (_, _) =>
            cmsAddOp.Show(btnAddOperation, new Point(0, 0), ToolStripDropDownDirection.AboveRight);

        opList.SelectionChanged += (_, _) => SelectOperation(opList.SelectedItem);
        opList.ItemMoved += OpList_ItemMoved;
        opList.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) DeleteSelected(); };

        propertyGrid1.PropertyValueChanged += PropertyGrid1_PropertyValueChanged;

        picCanvas.Paint += PicCanvas_Paint;
        picCanvas.MouseDown += PicCanvas_MouseDown;
        picCanvas.MouseMove += PicCanvas_MouseMove;
        picCanvas.MouseUp += (_, _) => panning = false;
        picCanvas.MouseWheel += PicCanvas_MouseWheel;
        picCanvas.Resize += (_, _) => { if (!userView) FitView(); else picCanvas.Invalidate(); };
        picCanvas.KeyDown += PicCanvas_KeyDown;

        simTimer.Tick += SimTimer_Tick;

        // ---- YENİ: Ayarlar ve geçici G-kod testi (Takım Kütüphanesi menüsünün altına) ----
        var mnuSettings = new ToolStripMenuItem("Ayarlar…", null, (_, _) => OpenSettings());
        var mnuGTest = new ToolStripMenuItem("G-Kod Testi (geçici)", null, (_, _) => GCodeTest.Show(this));
        if (mnuToolLibrary.OwnerItem is ToolStripMenuItem parent)
        {
            int at = parent.DropDownItems.IndexOf(mnuToolLibrary) + 1;
            parent.DropDownItems.Insert(at, mnuSettings);
            parent.DropDownItems.Insert(at + 1, mnuGTest);
        }
        else
        {
            mnuToolLibrary.Owner?.Items.Add(mnuSettings);
            mnuToolLibrary.Owner?.Items.Add(mnuGTest);
        }
        

    }
    private void OpenSettings()
    {
        using var f = new FrmSettings();
        if (f.ShowDialog(this) == DialogResult.OK) UpdateStatus();
    }


    // ================================================================
    //  PROJE
    // ================================================================
    /// <summary>demo = örnek proje; değilse başlangıç sayfasına döner (şablon orada seçilir).</summary>
    private void NewProject(bool demo, bool askSave = true)
    {
        if (askSave && hasProject && !ConfirmDiscard()) return;
        if (demo) CreateProject(StokTipi.Cubuk, demo: true);
        else ShowStartPage();
    }

    /// <summary>Yeni proje oluşturur ve çalışma alanını açar.</summary>
    private void CreateProject(StokTipi kind, bool demo)
    {
        ResetEditState();

        project = new CamProject { Stock = new CamStock { Kind = kind } };
        selectedOperation = null;
        opCounter = 0;
        currentFile = null;

        HideStartPage();

        if (demo)
        {
            AddOperation(OpTip.DisTorna, select: false);
            AddOperation(OpTip.KoseIsleme, select: false);
            AddOperation(OpTip.Delme, select: false);
            AddOperation(OpTip.IcTorna, select: false);
            AddOperation(OpTip.DisKanal, select: false);
        }

        Recompute();
        opList.SetItems(project.Operations);
        SelectOperation(project.Operations.FirstOrDefault());   // boş projede null → ham malzeme
        dirty = false;
        FitView();
        UpdateToolPreview();
        UpdateStatus();
        UpdateTitle();
    }

    private void OpenProject()
    {
        if (hasProject && !ConfirmDiscard()) return;

        string path;
        using (var gal = new frmProjectGallery())
        {
            if (gal.ShowDialog(this) != DialogResult.OK || gal.SelectedPath is null) return;
            path = gal.SelectedPath;
        }
        LoadProjectFile(path, confirm: false);
    }

    private void LoadProjectFile(string path, bool confirm = true)
    {
        if (confirm && hasProject && !ConfirmDiscard()) return;

        if (!File.Exists(path))
        {
            RecentFiles.Remove(path);
            if (!hasProject) startPage.RefreshRecent();
            MessageBox.Show(this, "Dosya bulunamadı:\n" + path, "SmTurn",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var p = JsonSerializer.Deserialize<CamProject>(File.ReadAllText(path), ProjectJson);
            ResetEditState();

            project = p ?? new CamProject();
            project.Stock ??= new CamStock();
            project.Operations ??= new List<CamOperation>();
            project.Ring ??= new RingSettings();          // eski dosyalarda yok
            foreach (var op in project.Operations) op.EnsureGrooves();

            opCounter = project.Operations.Count;
            currentFile = path;
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) ProjectFiles.Folder = dir;
            RecentFiles.Add(path);

            HideStartPage();
            Recompute();
            opList.SetItems(project.Operations);
            SelectOperation(project.Operations.FirstOrDefault());
            dirty = false;
            FitView();
            UpdateToolPreview();
            UpdateStatus();
            UpdateTitle();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Proje açılamadı:\n" + ex.Message, "SmTurn",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool SaveProject(bool saveAs)
    {
        if (!hasProject) return false;
        EndDimEdit(true);                         // yazılmakta olan ölçü varsa önce uygula

        string? path = currentFile;
        if (saveAs || path is null)
        {
            using var dlg = new SaveFileDialog
            {
                Filter = "SmTurn Proje (*.smt)|*.smt|JSON (*.json)|*.json",
                DefaultExt = "smt",
                AddExtension = true,
                InitialDirectory = currentFile is null
                    ? ProjectFiles.Folder
                    : Path.GetDirectoryName(currentFile) ?? ProjectFiles.Folder,
                FileName = currentFile is null ? "proje.smt" : Path.GetFileName(currentFile)
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            path = dlg.FileName;
        }

        string tmp = path + ".tmp";
        try
        {
            Recompute();
            ProjectFiles.BeforeSave(project, process, path);   // bitmiş parça görseli + klasör

            // Güvenli yazma: yarım kalan kayıt eski dosyayı bozmasın
            File.WriteAllText(tmp, JsonSerializer.Serialize(project, ProjectJson));
            File.Move(tmp, path, overwrite: true);

            currentFile = path;
            RecentFiles.Add(path);
            dirty = false;
            UpdateTitle();
            return true;
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            MessageBox.Show(this, "Kaydedilemedi:\n" + ex.Message, "SmTurn",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    /// <summary>Simülasyon, ölçü kutusu, popup ve kanal sürükleme durumunu sıfırlar.</summary>
    private void ResetEditState()
    {
        StopSimulation();
        EndDimEdit(false);
        CloseCallout();
        grooveDrag = null;
        activeGroove = 0;
    }

    private bool ConfirmDiscard()
    {
        if (!hasProject || !dirty) return true;
        var r = MessageBox.Show(this, "Değişiklikler kaydedilsin mi?", "SmTurn",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        return r switch { DialogResult.Yes => SaveProject(false), DialogResult.No => true, _ => false };
    }

    private void MarkDirty()
    {
        if (!hasProject) return;
        dirty = true;
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        if (!hasProject) { Text = "SmTurn CAM"; return; }
        string name = currentFile is null ? "Yeni Proje" : Path.GetFileName(currentFile);
        Text = $"SmTurn CAM - {name}{(dirty ? " *" : "")}";
    }

    /// <summary>Kalan malzemeyi ve otomatik konumları yeniden hesaplar.</summary>
    private void Recompute()
    {
        FacePart.Resolve(project);              // kesme Z'si ve sürme miktarı
        process = CamProcess.Resolve(project);
        opList.Invalidate();
    }



    // ================================================================
    //  OPERASYONLAR
    // ================================================================
    private void AddOperation(OpTip tip, bool select = true)
    {
        var st = project.Stock;
        bool facePart = tip is OpTip.AlinTemizleme or OpTip.Kesme;

        if (facePart && st.IsRing)
        {
            MessageBox.Show(this, $"{CamUi.EnumText(tip)} işlemi yalnız çubuk / boru malzemede kullanılır.",
                            "SmTurn", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (facePart && project.Operations.FirstOrDefault(o => o.Tip == tip) is { } exist)
        {
            SelectOperation(exist);
            MessageBox.Show(this, $"Projede zaten bir {CamUi.EnumText(tip)} işlemi var.",
                            "SmTurn", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Recompute();
        var m = process.Final;
        bool ring = st.IsRing;
        double L = FacePart.Parting(project)?.PartWidth ?? st.Len;   // kesme varsa parça genişliği
        double D = 2 * m.Outer.Max();
        double hole = 2 * m.Inner.Max();
        double zIn = ring ? 0.5 : 0;

        var op = new CamOperation
        {
            Tip = tip,
            Name = $"{CamUi.EnumText(tip)} {++opCounter}",
            AutoPosition = true,
            MirrorDistance = Math.Round(L, 3)
        };

        switch (tip)
        {
            case OpTip.DisTorna:
                op.X = D - (ring ? 0.4 : 4); op.Z = zIn; op.Length = ring ? L + 1 : L * 0.4;
                op.Depth = ring ? 0.2 : 1.5; op.Feed = ring ? 0.08 : 0.25; op.Speed = ring ? 2500 : 1500;
                break;
            case OpTip.IcTorna:
                op.X = (hole > 0 ? hole : D * 0.3) + (ring ? 0.4 : 4); op.Z = zIn; op.Length = ring ? L + 1 : L * 0.25;
                op.Depth = ring ? 0.2 : 1.0; op.Feed = ring ? 0.06 : 0.15; op.Speed = ring ? 2000 : 1200;
                break;
            case OpTip.KoseIsleme:
                op.Corner = KoseKonumu.DisOn; op.CornerType = KoseTipi.Pah; op.Z = 0;
                op.CornerSize = ring ? 0.3 : 1; op.Mirror = ring;
                op.Feed = ring ? 0.05 : 0.1; op.Speed = ring ? 2500 : 1500;
                break;
            case OpTip.DisKanal:
                op.Z = -L * (ring ? 0.5 : 0.3); op.Length = ring ? 1 : 3;
                op.Depth = ring ? 0.5 : 3; op.Feed = 0.05; op.Speed = ring ? 1500 : 900;
                break;
            case OpTip.IcKanal:
                op.Z = -L * (ring ? 0.5 : 0.15); op.Length = ring ? 1 : 3;
                op.Depth = ring ? 0.5 : 2; op.Feed = 0.04; op.Speed = ring ? 1200 : 800;
                break;
            case OpTip.DisDisAcma:
                op.Z = zIn; op.Length = ring ? L + 1 : L * 0.25;
                op.Depth = ring ? 0.3 : 1.0; op.Feed = ring ? 0.5 : 1.5; op.Speed = 800;
                break;
            case OpTip.IcDisAcma:
                op.Z = zIn; op.Length = ring ? L + 1 : L * 0.2;
                op.Depth = ring ? 0.3 : 1.0; op.Feed = ring ? 0.5 : 1.5; op.Speed = 600;
                break;
            case OpTip.Delme:
                op.X = ring ? Math.Max(1, hole - 1) : 20; op.Z = 0; op.Length = ring ? L + 2 : L * 0.4;
                op.Depth = 0; op.Feed = 0.12; op.Speed = 900;
                break;
            case OpTip.Kilavuz:
                op.X = 10; op.Z = 0; op.Length = L * 0.2; op.Depth = 0; op.Feed = 1.5; op.Speed = 300;
                break;
            case OpTip.AlinTemizleme:
                op.FaceAmount = 0.5; op.X = st.ID > 0 ? Math.Max(0, st.ID - 1) : 0;
                op.Depth = 0.25; op.Feed = 0.1; op.Speed = 1200;
                break;
            case OpTip.Kesme:
                op.PartWidth = Math.Round(Math.Min(10, st.Len * 0.2), 3);
                op.X = st.ID > 0 ? Math.Max(0, st.ID - 1) : 0;
                op.Feed = 0.04; op.Speed = 800;
                break;
        }

        if (!facePart) op.Z -= FacePart.FaceTotal(project);   // temizlenmiş alından başla
        op.X = Math.Round(op.X, 3);
        op.Z = Math.Round(op.Z, 3);
        op.Length = Math.Round(op.Length, 3);

        var toolTip = tip switch
        {
            OpTip.KoseIsleme or OpTip.AlinTemizleme => OpTip.DisTorna,
            OpTip.Kesme => OpTip.DisKanal,
            _ => tip
        };
        var tool = tip == OpTip.Kesme
            ? ToolCatalog.Tools.FirstOrDefault(t => t.Name?.Contains("Kesme", StringComparison.OrdinalIgnoreCase) == true)
              ?? ToolCatalog.FirstFor(toolTip)
            : ToolCatalog.FirstFor(toolTip);
        if (tool is not null) ToolCatalog.ApplyTo(op, tool, keepTip: true);
        else op.ToolCode = $"T{opCounter:00}{opCounter:00}";

        // Alın temizleme başa, kesme sona; diğerleri kesmenin önüne
        int at = tip switch
        {
            OpTip.AlinTemizleme => 0,
            OpTip.Kesme => project.Operations.Count,
            _ => project.Operations.FindIndex(o => o.IsParting)
        };
        if (at < 0) at = project.Operations.Count;
        project.Operations.Insert(at, op);
        if (tip == OpTip.AlinTemizleme) FacePart.Shift(project, op.FaceAmount);
        Recompute();

        if (select)
        {
            opList.SetItems(project.Operations);
            SelectOperation(op);
            MarkDirty();
        }
    }


    private void DeleteSelected()
    {
        if (selectedOperation is not { } op) return;
        int i = project.Operations.IndexOf(op);
        project.Operations.Remove(op);
        Recompute();
        opList.SetItems(project.Operations);
        SelectOperation(project.Operations.Count == 0 ? null
            : project.Operations[Math.Clamp(i, 0, project.Operations.Count - 1)]);
        MarkDirty();
    }

    private void MoveSelected(int delta)
    {
        if (selectedOperation is not { } op) return;
        int i = project.Operations.IndexOf(op);
        if (i < 0) return;
        OpList_ItemMoved(i, Math.Clamp(i + delta, 0, project.Operations.Count - 1));
    }

    private void OpList_ItemMoved(int from, int to)
    {
        if (from == to || from < 0 || from >= project.Operations.Count) return;
        var op = project.Operations[from];
        project.Operations.RemoveAt(from);
        project.Operations.Insert(Math.Clamp(to, 0, project.Operations.Count), op);
        Recompute();
        opList.SetItems(project.Operations);
        SelectOperation(op);
        MarkDirty();
    }

    private void SelectOperation(CamOperation? op)
    {
        selectedOperation = op;
        opList.SelectedItem = op;
        propertyGrid1.SelectedObject = op is null ? project.Stock : op;
        lblProperties.Text = op is null ? "HAM MALZEME" : "OPERASYON ÖZELLİKLERİ";
        UpdateToolPreview();
        UpdateStatus();
        picCanvas.Invalidate();
    }

    private void PropertyGrid1_PropertyValueChanged(object? s, PropertyValueChangedEventArgs e)
    {
        string? prop = e.ChangedItem?.PropertyDescriptor?.Name;

        // Alın temizleme miktarı / işlem tipi değişince diğer işlemleri kaydır
        if (propertyGrid1.SelectedObject is CamOperation fo)
        {
            if (prop == nameof(CamOperation.FaceAmount) && e.OldValue is double oldA)
            {
                double nv = fo.FaceAmount;
                fo.FaceAmount = oldA;
                FacePart.SetFaceAmount(project, fo, nv);
            }
            else if (prop == nameof(CamOperation.Tip) && e.OldValue is OpTip oldTip &&
                     (oldTip == OpTip.AlinTemizleme) != fo.IsFacing)
                FacePart.Shift(project, fo.IsFacing ? fo.FaceAmount : -fo.FaceAmount);
        }

        if (propertyGrid1.SelectedObject is CamOperation op && prop == nameof(CamOperation.ToolCode))
        {
            var t = ToolCatalog.Find(op.ToolCode);
            if (t is not null) ToolCatalog.ApplyTo(op, t, keepTip: false);
        }

        Recompute();
        propertyGrid1.Refresh();

        if (propertyGrid1.SelectedObject is CamStock && (prop == nameof(CamStock.Kind) || !userView))
            FitView();

        MarkDirty();
        UpdateToolPreview();
        UpdateStatus();
        picCanvas.Invalidate();
    }


    private void OpenToolLibrary()
    {
        using (var frm = new frmToolBox()) frm.ShowDialog(this);
        ToolCatalog.Load();
        Recompute();
        propertyGrid1.Refresh();
        UpdateToolPreview();
        UpdateStatus();
        picCanvas.Invalidate();
    }

    private void UpdateToolPreview()
    {
        var t = ToolCatalog.Find(selectedOperation?.ToolCode);
        toolPreview.Tool = t;
        lblToolPreview.Text = selectedOperation is null ? "TAKIM"
            : t is null ? $"TAKIM  •  {selectedOperation.ToolCode} kütüphanede yok" : "TAKIM";
    }

    private static string F(double v) => v.ToString("0.###", Inv);

    private static string ExtraText(CamOperation op)
    {
        if (op.IsFacing) return $"Alın {F(op.FaceAmount)} mm";
        if (op.IsParting) return $"Parça {F(op.PartWidth)} + takım {F(op.ToolWidth)}  →  Z{F(op.Z)}";

        if (op.IsCorner)
        {
            string c = op.CornerType == KoseTipi.Pah
                ? $"Pah {F(op.CornerSize)} x {F(op.ChamferAngle)}°" : $"Radüs R{F(op.CornerSize)}";
            return op.Mirror ? $"{c}  +  ayna {F(op.MirrorDistance)}" : c;
        }
        if (op.IsTurning && op.ProfileRadius > 0)
            return op.ProfileRadius < op.Length / 2
                ? $"⚠ R < boy/2 → R{F(op.Length / 2)} kullanıldı"
                : $"R{F(op.ProfileRadius)} {CamUi.EnumText(op.ProfileType)}";
        return "";
    }


    private void UpdateStatus()
    {
        if (selectedOperation is { } op)
        {
            string dir = op.IsAxial || op.IsCorner || op.IsGroove ? "" : $"  •  {(op.ZSign < 0 ? "Z−" : "Z+")}";
            string extra = ExtraText(op);
            lblStatusEntity.Text = $"{op.Name}  •  {op.SideText} kesim  •  {op.Spindle}{dir}  •  Ø{F(op.X)}" +
                                   (extra.Length > 0 ? $"  •  {extra}" : "");
            var t = ToolCatalog.Find(op.ToolCode);
            lblStatusTool.Text = t is null ? $"Takım: {op.ToolCode} (yok → M03 varsayıldı)" : $"Takım: {t.TCode}  {t.Name}";
        }
        else
        {
            var st = project.Stock;
            lblStatusEntity.Text = st.IsRing
                ? $"Halka  Ø{F(st.OD)} / Ø{F(st.ID)}  x  {F(st.Len)}"
                : $"Çubuk  Ø{F(st.OD)} x {F(st.Len)}" + (st.ID > 0 ? $"  (delik Ø{F(st.ID)})" : "");
            lblStatusTool.Text = $"Kütüphane: {ToolCatalog.Tools.Count} takım";
        }
        SyncRingBar();
    }

    private void UpdateZoomLabel() => lblStatusZoom.Text = $"Ölçek: {viewScale.ToString("0.00", Inv)} px/mm";

    // ================================================================
    //  GÖRÜNÜM DÖNÜŞÜMLERİ  (yatay = Z, dikey = X yarıçap)
    // ================================================================
    private PointF W2S(double z, double xr) =>
        new((float)(viewOrigin.X + z * viewScale), (float)(viewOrigin.Y - xr * viewScale));

    private (double z, double xr) S2W(PointF p) =>
        ((p.X - viewOrigin.X) / viewScale, (viewOrigin.Y - p.Y) / viewScale);

    private RectangleF RectW(double z1, double z2, double x1, double x2)
    {
        var a = W2S(z1, x1);
        var b = W2S(z2, x2);
        return RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }

    private static double ChuckJaw(CamStock st) => Math.Max(8, st.OD * 0.18);

    private void FitView()
    {
        var st = project.Stock;
        double L = st.Len, R = st.OD / 2, zMin, zMax, xMax;

        if (st.IsRing)
        {
            double m = Math.Max(L, R * 0.5);
            zMin = -L - m; zMax = m * 1.6; xMax = R * 1.2 + 1;
        }
        else
        {
            zMin = -L - 35; zMax = Math.Max(40, L * 0.45); xMax = R + ChuckJaw(st) + 14;
        }

        double pad = st.IsRing ? 2 : 10;
        foreach (var op in project.Operations)
            foreach (var path in op.BuildPaths(8))
                foreach (var p in path)
                {
                    xMax = Math.Max(xMax, p.R * 1.1 + 1);
                    zMax = Math.Max(zMax, p.Z + pad);
                    zMin = Math.Min(zMin, p.Z - pad);
                }

        float w = Math.Max(50, picCanvas.ClientSize.Width);
        float h = Math.Max(50, picCanvas.ClientSize.Height);
        viewScale = (float)Math.Min(w * 0.92 / (zMax - zMin), h * 0.86 / (2 * xMax));
        viewOrigin = new PointF((float)(w / 2 - (zMin + zMax) / 2 * viewScale), h / 2f);
        userView = false;
        UpdateZoomLabel();
        picCanvas.Invalidate();
    }

    // ================================================================
    //  FARE / KLAVYE
    // ================================================================
    private void PicCanvas_MouseDown(object? sender, MouseEventArgs e)
    {
        picCanvas.Focus();
        if (e.Button is MouseButtons.Middle or MouseButtons.Right)
        {
            panning = true;
            lastMouse = e.Location;
            return;
        }
        if (e.Button == MouseButtons.Left) SelectOperation(HitTest(e.Location));
    }

    private void PicCanvas_MouseMove(object? sender, MouseEventArgs e)
    {
        if (panning)
        {
            viewOrigin = new PointF(viewOrigin.X + e.X - lastMouse.X, viewOrigin.Y + e.Y - lastMouse.Y);
            lastMouse = e.Location;
            userView = true;
            picCanvas.Invalidate();
        }
        var (z, xr) = S2W(e.Location);
        lblStatusPos.Text = string.Format(Inv, "X:{0:0.000}  Z:{1:0.000}", xr * 2, z);
    }

    private void PicCanvas_MouseWheel(object? sender, MouseEventArgs e)
    {
        var (z, xr) = S2W(e.Location);
        float f = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        viewScale = Math.Clamp(viewScale * f, 0.05f, 2000f);
        viewOrigin = new PointF((float)(e.X - z * viewScale), (float)(e.Y + xr * viewScale));
        userView = true;
        UpdateZoomLabel();
        picCanvas.Invalidate();
    }

    private void PicCanvas_KeyDown(object? sender, KeyEventArgs e)
    {
        if (!hasProject || dimBox is not null) return;

        switch (e.KeyCode)
        {
            case Keys.Delete: DeleteSelected(); break;
            case Keys.F: FitView(); break;
            case Keys.Escape: StopSimulation(); break;
        }
    }

    private CamOperation? HitTest(Point p)
    {
        foreach (var op in Enumerable.Reverse(project.Operations))
            foreach (var pts in PathScreen(op))
                for (int i = 0; i < pts.Count - 1; i++)
                    if (DistToSegment(p, pts[i], pts[i + 1]) < 8) return op;
        return null;
    }

    private static float DistToSegment(PointF p, PointF a, PointF b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
        float t = len2 < 1e-6f ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2, 0, 1);
        float cx = a.X + t * dx - p.X, cy = a.Y + t * dy - p.Y;
        return MathF.Sqrt(cx * cx + cy * cy);
    }

    // ================================================================
    //  YOLLAR
    // ================================================================
    private List<List<PointF>> PathScreen(CamOperation op) =>
        op.BuildPaths().Select(path => path.Select(q => W2S(q.Z, op.Side * q.R)).ToList()).ToList();

    private List<PointF> FlatPath(CamOperation op) => PathScreen(op).SelectMany(x => x).ToList();

    private static float Dist(PointF a, PointF b) =>
        MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    private static float PolyLength(IReadOnlyList<PointF> pts)
    {
        float t = 0;
        for (int i = 1; i < pts.Count; i++) t += Dist(pts[i - 1], pts[i]);
        return t;
    }

    private static PointF PointAlong(IReadOnlyList<PointF> pts, float t)
    {
        if (pts.Count == 0) return PointF.Empty;
        float total = PolyLength(pts);
        if (pts.Count == 1 || total < 1e-3f) return pts[0];
        float target = Math.Clamp(t, 0, 1) * total;
        for (int i = 1; i < pts.Count; i++)
        {
            float d = Dist(pts[i - 1], pts[i]);
            if (d > 0 && target <= d)
            {
                float k = target / d;
                return new PointF(pts[i - 1].X + (pts[i].X - pts[i - 1].X) * k,
                                  pts[i - 1].Y + (pts[i].Y - pts[i - 1].Y) * k);
            }
            target -= d;
        }
        return pts[^1];
    }

    // ================================================================
    //  ÇİZİM
    // ================================================================
    private void PicCanvas_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(C_Back);

        DrawGrid(g);
        DrawChuck(g);
        DrawMaterial(g);
        DrawAxis(g);

        foreach (var op in project.Operations)
            DrawOperation(g, op, op == selectedOperation);

        if (simIndex >= 0 && simIndex < project.Operations.Count)
        {
            var op = project.Operations[simIndex];
            DrawToolGlyph(g, op, PointAlong(FlatPath(op), simT));
        }
        else if (selectedOperation is { } sel)
        {
            var pts = FlatPath(sel);
            if (pts.Count > 0) DrawToolGlyph(g, sel, pts[0]);
        }

        DrawOverlay(g);
    }

    private void DrawGrid(Graphics g)
    {
        float[] nice = [0.1f, 0.2f, 0.5f, 1, 2, 5, 10, 20, 50, 100, 200, 500];
        float step = nice.FirstOrDefault(n => n * viewScale >= 18, 500);
        var (z0, x1) = S2W(new PointF(0, 0));
        var (z1, x0) = S2W(new PointF(picCanvas.Width, picCanvas.Height));

        using var pn = new Pen(C_Grid);
        using var pm = new Pen(C_GridMajor);
        for (double z = Math.Floor(z0 / step) * step; z <= z1; z += step)
        {
            float x = W2S(z, 0).X;
            g.DrawLine((long)Math.Round(z / step) % 5 == 0 ? pm : pn, x, 0, x, picCanvas.Height);
        }
        for (double xr = Math.Floor(x0 / step) * step; xr <= x1; xr += step)
        {
            float y = W2S(0, xr).Y;
            g.DrawLine((long)Math.Round(xr / step) % 5 == 0 ? pm : pn, 0, y, picCanvas.Width, y);
        }
    }

    private void DrawChuck(Graphics g)
    {
        var st = project.Stock;
        if (st.IsRing) return;
        double R = st.OD / 2, jaw = ChuckJaw(st), L = st.Len;

        var body = RectW(-L - 30, -L, -(R + jaw + 10), R + jaw + 10);
        using (var b = new SolidBrush(Color.FromArgb(40, 45, 55)))
        using (var p = new Pen(C_ChuckEdge))
        {
            g.FillRectangle(b, body);
            g.DrawRectangle(p, body.X, body.Y, body.Width, body.Height);
        }

        using var jb = new SolidBrush(C_Chuck);
        using var jp = new Pen(C_ChuckEdge);
        foreach (int s in new[] { 1, -1 })
        {
            var j = RectW(-L, -L + st.ClampLength, s * R, s * (R + jaw));
            g.FillRectangle(jb, j);
            g.DrawRectangle(jp, j.X, j.Y, j.Width, j.Height);
        }
    }

    /// <summary>Ham malzeme (kesik), seçili işlemden sonra kalan malzeme ve kaldırılan bölge (taralı).</summary>
    private void DrawMaterial(Graphics g)
    {
        var st = project.Stock;
        int idx = selectedOperation is null ? -1 : project.Operations.IndexOf(selectedOperation);
        if (simIndex >= 0) idx = simIndex;
        var m = idx < 0 || idx >= process.After.Count ? process.Final : process.After[idx];

        using (var ghost = new Pen(Color.FromArgb(80, C_StockEdge)) { DashStyle = DashStyle.Dash })
            foreach (int s in new[] { 1, -1 })
            {
                var r = RectW(-st.Len, 0, s * st.ID / 2, s * st.OD / 2);
                g.DrawRectangle(ghost, r.X, r.Y, r.Width, r.Height);
            }

        using (var fill = new SolidBrush(C_Stock))
        using (var edge = new Pen(C_StockEdge, 1.5f) { LineJoin = LineJoin.Round })
            foreach (int s in new[] { 1, -1 })
            {
                var poly = MaterialPolygon(m, s);
                if (poly.Length < 3) continue;
                g.FillPolygon(fill, poly);
                g.DrawPolygon(edge, poly);
            }

        if (idx >= 0 && idx < process.After.Count)
            DrawRemoval(g, process.Before(idx), m, C_OpSel);

        if (st.IsRing)
        {
            using var f = new Font("Segoe UI", 8f);
            using var tb = new SolidBrush(C_TextDim);
            var top = W2S(-st.Len, st.OD / 2);
            g.DrawString($"Halka  Ø{F(st.OD)} / Ø{F(st.ID)}  x  {F(st.Len)}", f, tb, top.X, top.Y - 18);
        }
    }

    private PointF[] MaterialPolygon(StockModel m, int s)
    {
        var outer = new double[m.Count];
        for (int i = 0; i < m.Count; i++) outer[i] = Math.Max(m.Outer[i], m.Inner[i]);
        var top = Reduce(m, outer);
        var bot = Reduce(m, m.Inner);
        bot.Reverse();
        return top.Concat(bot).Select(p => W2S(p.Z, s * p.R)).ToArray();
    }

    /// <summary>Sadece değişim noktalarını tutarak profili sadeleştirir.</summary>
    private static List<PathPt> Reduce(StockModel m, double[] a)
    {
        var l = new List<PathPt> { new(m.ZMin, a[0]) };
        for (int i = 1; i < a.Length; i++)
            if (Math.Abs(a[i] - a[i - 1]) > 1e-9)
            {
                l.Add(new(m.ZAt(i - 1), a[i - 1]));
                l.Add(new(m.ZAt(i), a[i]));
            }
        l.Add(new(m.ZMax, a[^1]));
        return l;
    }

    private void DrawRemoval(Graphics g, StockModel a, StockModel b, Color col)
    {
        using var hb = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(170, col), Color.FromArgb(30, col));
        using var pen = new Pen(Color.FromArgb(200, col), 1f);
        foreach (int s in new[] { 1, -1 })
        {
            FillRuns(g, hb, pen, a, i => Math.Max(b.Outer[i], a.Inner[i]), i => a.Outer[i], s);
            FillRuns(g, hb, pen, a, i => a.Inner[i], i => Math.Min(b.Inner[i], a.Outer[i]), s);
        }
    }

    private void FillRuns(Graphics g, Brush br, Pen pen, StockModel m,
                          Func<int, double> lo, Func<int, double> hi, int s)
    {
        var top = new List<PathPt>();
        var bot = new List<PathPt>();
        for (int i = 0; i <= m.Count; i++)
        {
            bool on = i < m.Count && hi(i) - lo(i) > 1e-4;
            if (on)
            {
                double z = m.ZAt(i);
                if (top.Count == 0)
                {
                    top.Add(new(z - m.Step / 2, hi(i)));
                    bot.Add(new(z - m.Step / 2, lo(i)));
                }
                top.Add(new(z, hi(i)));
                bot.Add(new(z, lo(i)));
            }
            else if (top.Count > 0)
            {
                double ze = m.ZAt(i - 1) + m.Step / 2;
                top.Add(new(ze, top[^1].R));
                bot.Add(new(ze, bot[^1].R));
                bot.Reverse();
                var poly = top.Concat(bot).Select(p => W2S(p.Z, s * p.R)).ToArray();
                if (poly.Length >= 3) { g.FillPolygon(br, poly); g.DrawPolygon(pen, poly); }
                top.Clear();
                bot.Clear();
            }
        }
    }

    private void DrawAxis(Graphics g)
    {
        var o = W2S(0, 0);
        using var p = new Pen(C_Axis, 1f) { DashPattern = [10f, 4f, 2f, 4f] };
        g.DrawLine(p, 0, o.Y, picCanvas.Width, o.Y);
        using var pz = new Pen(Color.FromArgb(90, C_TextDim)) { DashStyle = DashStyle.Dot };
        g.DrawLine(pz, o.X, 0, o.X, picCanvas.Height);
        using var f = new Font("Segoe UI", 8f, FontStyle.Bold);
        using var tb = new SolidBrush(C_TextDim);
        g.DrawString("Z0", f, tb, o.X + 3, 4);
    }

    private void DrawOperation(Graphics g, CamOperation op, bool sel)
    {
        var col = sel ? C_OpSel : Color.FromArgb(150, C_Op);
        var paths = PathScreen(op);
        if (paths.Count == 0 || paths[0].Count == 0) return;

        using var cap = new AdjustableArrowCap(4, 4);
        using var pen = new Pen(col, sel ? 2.5f : 1.4f) { CustomEndCap = cap, LineJoin = LineJoin.Round };
        using var dot = new SolidBrush(col);
        foreach (var pts in paths)
        {
            if (pts.Count >= 2 && PolyLength(pts) > 1) g.DrawLines(pen, pts.ToArray());
            if (pts.Count > 0) g.FillEllipse(dot, pts[0].X - 3, pts[0].Y - 3, 6, 6);
        }

        var all = paths.SelectMany(p => p).ToList();
        using var f = new Font("Segoe UI", 8f, sel ? FontStyle.Bold : FontStyle.Regular);
        float ly = op.IsAxial ? W2S(0, op.X / 2).Y - 18
                 : op.Side > 0 ? all.Min(p => p.Y) - 18
                               : all.Max(p => p.Y) + 4;
        g.DrawString(op.Name, f, dot, all.Min(p => p.X), ly);
    }

    /// <summary>Takım: sap Z'ye paralel, sağdan gelir.</summary>
    private void DrawToolGlyph(Graphics g, CamOperation op, PointF P)
    {
        if (op.IsAxial) { DrawAxialGlyph(g, op, P); return; }

        float screenSide = op.FromAbove ? -1f : 1f;
        float outDir = op.IsInner ? -screenSide : screenSide;
        int zf = op.ZSign;
        const float s = 22f;

        PointF[] ins;
        PointF? screw = null;

        if (op.IsGroove || op.IsParting)
        {
            float w = op.IsParting ? Math.Max(3f, (float)op.ToolWidth * viewScale)
                                   : Math.Clamp((float)op.Length * viewScale, 6f, 30f);
            float x0 = op.IsParting ? P.X : P.X - w / 2;
            ins = [new(x0, P.Y), new(x0 + w, P.Y),
                   new(x0 + w, P.Y + outDir * s), new(x0, P.Y + outDir * s)];
        }
        else if (op.IsThread)
        {
            float h = s * 0.8f, hw = h * 0.577f;
            ins = [P, new(P.X + hw, P.Y + outDir * h), new(P.X - hw, P.Y + outDir * h)];
        }
        else
        {
            float hfDeg = op.IsCorner ? 27.5f : 40f;
            var d = Normalize(new PointF(-zf, outDir));
            float L = s * 0.8f, hf = hfDeg * MathF.PI / 180f;
            PointF v1 = Add(P, Mul(Rotate(d, hf), L));
            PointF v3 = Add(P, Mul(Rotate(d, -hf), L));
            PointF v2 = Add(P, Mul(d, 2f * L * MathF.Cos(hf)));
            ins = [P, v1, v2, v3];
            screw = Add(P, Mul(d, L * MathF.Cos(hf)));
        }

        float shH = op.IsInner ? 14f : 16f;
        float shIn = P.Y + outDir * s * 0.5f;
        float shOut = shIn + outDir * shH;
        float left = ins.Min(p => p.X) + 2;
        var shank = new RectangleF(left, Math.Min(shIn, shOut), 170, shH);

        using (var b = new LinearGradientBrush(new RectangleF(shank.X, shank.Y - 1, shank.Width, shank.Height + 2),
                   ControlPaint.Light(C_Shank, 0.4f), ControlPaint.Dark(C_Shank, 0.15f), LinearGradientMode.Vertical))
        using (var p = new Pen(C_ShankEdge))
        {
            g.FillRectangle(b, shank);
            g.DrawRectangle(p, shank.X, shank.Y, shank.Width, shank.Height);
        }

        using (var b = new SolidBrush(C_Insert)) g.FillPolygon(b, ins);
        using (var p = new Pen(C_InsertEdg, 1.2f)) g.DrawPolygon(p, ins);
        if (screw is PointF c)
        {
            using var b = new SolidBrush(Color.FromArgb(50, 40, 20));
            g.FillEllipse(b, c.X - 3, c.Y - 3, 6, 6);
        }
        DrawNoseMark(g, P);
    }


    private void DrawAxialGlyph(Graphics g, CamOperation op, PointF P)
    {
        float r = Math.Max(4f, (float)op.X / 2 * viewScale);
        const float len = 180f;
        PointF[] body = [P, new(P.X + r * 0.6f, P.Y - r), new(P.X + len, P.Y - r),
                         new(P.X + len, P.Y + r), new(P.X + r * 0.6f, P.Y + r)];

        using var path = new GraphicsPath();
        path.AddPolygon(body);

        using (var b = new LinearGradientBrush(new RectangleF(P.X, P.Y - r - 1, len, 2 * r + 2),
                   ControlPaint.Light(C_Shank, 0.5f), ControlPaint.Dark(C_Shank, 0.2f),
                   LinearGradientMode.Vertical))
            g.FillPath(b, path);

        var state = g.Save();
        g.SetClip(path, CombineMode.Intersect);
        bool tap = op.Tip == OpTip.Kilavuz;
        using (var fp = new Pen(Color.FromArgb(70, 76, 88), tap ? 1.2f : 2f))
        {
            if (tap)
                for (float x = P.X + r; x < P.X + len * 0.5f; x += 4)
                    g.DrawLine(fp, x, P.Y - r, x + 2, P.Y + r);
            else
                for (float x = P.X; x < P.X + len * 0.55f; x += r * 1.3f)
                    g.DrawLine(fp, x, P.Y + r, x + r * 1.4f, P.Y - r);
        }
        g.Restore(state);

        using (var p = new Pen(C_ShankEdge)) g.DrawPath(p, path);
        DrawNoseMark(g, P);
    }

    private static void DrawNoseMark(Graphics g, PointF P)
    {
        using var p = new Pen(C_Insert, 1f);
        g.DrawEllipse(p, P.X - 4, P.Y - 4, 8, 8);
        g.DrawLine(p, P.X - 7, P.Y, P.X + 7, P.Y);
        g.DrawLine(p, P.X, P.Y - 7, P.X, P.Y + 7);
    }

    private void DrawOverlay(Graphics g)
    {
        // ---- Eksen göstergesi ----
        var o = new PointF(16, picCanvas.Height - 14);
        using (var cap = new AdjustableArrowCap(3, 3))
        using (var px = new Pen(C_TextDim, 1.2f) { CustomEndCap = cap })
        {
            g.DrawLine(px, o.X, o.Y, o.X + 24, o.Y);
            g.DrawLine(px, o.X, o.Y, o.X, o.Y - 24);
        }
        using var f = new Font("Segoe UI", 8f, FontStyle.Bold);
        using var tb = new SolidBrush(C_TextDim);
        g.DrawString("Z", f, tb, o.X + 26, o.Y - 8);
        g.DrawString("X", f, tb, o.X - 4, o.Y - 38);

        // ---- Seçili operasyon bilgisi ----
        if (selectedOperation is not { } op) return;

        string sideTxt = op.IsAxial ? "●  EKSEN ÜZERİNDE"
                       : op.FromAbove ? "▼  ÜSTTEN KESİM" : "▲  ALTTAN KESİM";
        string dirTxt = op.IsAxial ? "Z−" : op.IsGroove ? "X" : op.ZSign < 0 ? "Z−" : "Z+";
        string extra = ExtraText(op);
        string txt = $"{sideTxt}  •  {op.Spindle} (takım)  •  {dirTxt}  •  Ø{F(op.X)}" +
                     (extra.Length > 0 ? $"  •  {extra}" : "");

        var sz = TextRenderer.MeasureText(txt, f);
        var rect = new Rectangle(picCanvas.Width - sz.Width - 26, 10, sz.Width + 16, sz.Height + 8);
        using (var bb = new SolidBrush(Color.FromArgb(70, 60, 200, 110))) g.FillRectangle(bb, rect);
        TextRenderer.DrawText(g, txt, f, rect, Color.FromArgb(60, 200, 110),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    // ================================================================
    //  SİMÜLASYON
    // ================================================================
    private void ToggleSimulation()
    {
        if (simTimer.Enabled) { StopSimulation(); return; }
        if (project.Operations.Count == 0) return;
        simIndex = 0;
        simT = 0;
        SelectOperation(project.Operations[0]);
        btnSimulation.Text = "■ Durdur";
        simTimer.Start();
    }

    private void StopSimulation()
    {
        simTimer.Stop();
        simIndex = -1;
        btnSimulation.Text = "▶ Simülasyon";
        picCanvas.Invalidate();
    }

    private void SimTimer_Tick(object? sender, EventArgs e)
    {
        simT += 0.015f;
        if (simT >= 1f)
        {
            simT = 0;
            simIndex++;
            if (simIndex >= project.Operations.Count) { StopSimulation(); return; }
            SelectOperation(project.Operations[simIndex]);
        }
        picCanvas.Invalidate();
    }

    // ================================================================
    //  G-KOD  (üretim GCodeGenerator sınıfında)
    // ================================================================
    

    private static Button DarkButton(string text, Color back) => new()
    {
        Text = text,
        Size = new Size(110, 32),
        FlatStyle = FlatStyle.Flat,
        BackColor = back,
        ForeColor = Color.White,
        Margin = new Padding(4),
        Cursor = Cursors.Hand,
        FlatAppearance = { BorderSize = 0 }
    };

    // ================================================================
    //  VEKTÖR YARDIMCILARI
    // ================================================================
    private static PointF Normalize(PointF v)
    {
        float l = MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        return l < 1e-6f ? new PointF(0, 1) : new PointF(v.X / l, v.Y / l);
    }
    private static PointF Rotate(PointF v, float a) =>
        new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));
    private static PointF Add(PointF a, PointF b) => new(a.X + b.X, a.Y + b.Y);
    private static PointF Mul(PointF v, float k) => new(v.X * k, v.Y * k);


    private void ShowGCode()
    {
        if (!hasProject) return;

        string name = string.IsNullOrEmpty(currentFile)
            ? "SmTurn"
            : Path.GetFileNameWithoutExtension(currentFile);

        using var f = new GCodeForm(project, name);
        f.ShowDialog(this);

        Recompute();
        propertyGrid1.Refresh();
        picCanvas.Invalidate();
    }


}
