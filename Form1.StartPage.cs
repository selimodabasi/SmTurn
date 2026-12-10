namespace SmTurn;

/// <summary>Başlangıç sayfası: proje açık değilken gösterilir.</summary>
public partial class Form1
{
    private StartPage startPage = null!;
    private bool hasProject;
    private ToolStripMenuItem? mnuCloseProject;

    /// <summary>Menü / araç / durum çubukları dışındaki form kontrolleri.</summary>
    private readonly List<Control> workArea = new();

    // ================================================================
    //  KURULUM  (constructor'ın EN SONUNDA)
    // ================================================================
    private void InitStartPage()
    {
        // MenuStrip ve StatusStrip de ToolStrip'ten türer → hepsi açık kalır
        workArea.AddRange(Controls.Cast<Control>().Where(c => c is not ToolStrip));

        startPage = new StartPage { Dock = DockStyle.Fill, Visible = false };
        startPage.NewProjectRequested += k =>
        {
            if (hasProject && !ConfirmDiscard()) return;
            CreateProject(k, demo: false);
        };
        startPage.DemoRequested += () => NewProject(demo: true);
        startPage.OpenRequested += p => { if (p is null) OpenProject(); else LoadProjectFile(p); };
        Controls.Add(startPage);

        AddCloseMenuItem();
        ShowStartPage();
    }

    /// <summary>Gezginde .smt dosyasına çift tıklanarak açıldıysa o projeyi yükler (Form Load'da).</summary>
    private void OpenFromCommandLine()
    {
        string? arg = Environment.GetCommandLineArgs().Skip(1)
            .FirstOrDefault(a => File.Exists(a) &&
                                 (a.EndsWith(".smt", StringComparison.OrdinalIgnoreCase) ||
                                  a.EndsWith(".json", StringComparison.OrdinalIgnoreCase)));
        if (arg is not null) LoadProjectFile(arg, confirm: false);
    }

    // ================================================================
    //  GÖSTER / GİZLE
    // ================================================================
    private void ShowStartPage()
    {
        ResetEditState();

        hasProject = false;
        project = new CamProject();
        selectedOperation = null;
        opCounter = 0;
        currentFile = null;
        Recompute();
        opList.SetItems(project.Operations);
        SelectOperation(null);
        dirty = false;

        SuspendLayout();
        foreach (var c in workArea) c.Visible = false;
        startPage.Visible = true;
        startPage.BringToFront();
        ResumeLayout(true);

        startPage.RefreshRecent();
        SetProjectUi(false);
        lblStatusEntity.Text = "Proje açık değil";
        UpdateTitle();
    }

    private void HideStartPage()
    {
        hasProject = true;

        SuspendLayout();
        startPage.Visible = false;
        foreach (var c in workArea) c.Visible = true;   // Kolay Mod şeridini UpdateStatus düzeltir
        ResumeLayout(true);                             // FitView doğru tuval boyutunu görsün

        SetProjectUi(true);
    }

    private void CloseProject()
    {
        if (!hasProject) return;
        EndDimEdit(true);
        if (!ConfirmDiscard()) return;
        ShowStartPage();
    }

    // ================================================================
    //  MENÜ / ARAÇ ÇUBUĞU
    // ================================================================
    /// <summary>Projeye bağlı menü ve düğmeler. Yeni, Aç, Takım Kütüphanesi, Çıkış her zaman açık.</summary>
    private void SetProjectUi(bool on)
    {
        ToolStripItem?[] items =
        [
            mnuSave, mnuSaveAs, mnuFit, mnuGCode, mnuCloseProject,
            btnSave, btnFit, btnStock, btnGCode, btnSimulation, btnDeleteOp, btnAddOp
        ];
        foreach (var it in items)
            if (it is not null) it.Enabled = on;
    }

    /// <summary>Dosya menüsüne, Çıkış'ın üstüne "Projeyi Kapat" ekler.</summary>
    private void AddCloseMenuItem()
    {
        if (mnuExit.OwnerItem is not ToolStripMenuItem file) return;

        mnuCloseProject = new ToolStripMenuItem("Projeyi Kapat", null, (_, _) => CloseProject())
        {
            ShortcutKeys = Keys.Control | Keys.F4
        };
        int at = Math.Max(0, file.DropDownItems.IndexOf(mnuExit));
        file.DropDownItems.Insert(at, new ToolStripSeparator());
        file.DropDownItems.Insert(at, mnuCloseProject);
    }
}
