using SmTurn.Core.Models;
using SmTurn.Services;
using SmTurn.UI;
using SmTurn.UI.Controls;

namespace SmTurn;

public partial class frmToolBox : Form
{
    private const string DefaultHint =
        "Ctrl+N Yeni   •   Ctrl+D Çoğalt   •   Del Sil   •   Ctrl+S Kaydet   •   Ctrl+F Ara";

    private sealed record CategoryItem(ToolType? Type, string Text);

    // ───────── Veri ─────────
    private readonly ToolLibraryService service = new();
    private readonly bool selectionMode;
    private readonly int? preselectNumber;
    private List<CuttingTool> tools = new();
    private HashSet<int> duplicateNumbers = new();
    private ToolType? currentCategory;
    private bool dirty;
    private bool suppressSelection;
    private int hoverCategory = -1;

    // ───────── Arayüz ─────────
    private readonly Panel header = new();
    private readonly Label lblTitle = new();
    private readonly Label lblSubtitle = new();
    private readonly Panel searchBox = new();
    private readonly TextBox txtSearch = new();
    private readonly Label btnClearSearch = new();

    private readonly Panel leftPanel = new();
    private readonly ListBox lstCategories = new();
    private readonly Label lblStats = new();

    private readonly Panel centerPanel = new();
    private readonly Label lblListTitle = Theme.CreateSectionLabel("TAKIMLAR");
    private readonly DataGridView grid = new();

    private readonly Panel rightPanel = new();
    private readonly ToolPreview preview = new();
    private readonly PropertyGrid propGrid = new();

    private readonly Panel footer = new();
    private readonly Label lblStatus = new();
    private readonly Button btnNew = Theme.CreateButton("+  Yeni Takım", ButtonKind.Primary, 130);
    private readonly Button btnDuplicate = Theme.CreateButton("Çoğalt", ButtonKind.Secondary, 90);
    private readonly Button btnDelete = Theme.CreateButton("Sil", ButtonKind.Danger, 80);
    private readonly Button btnImport = Theme.CreateButton("İçe Aktar", ButtonKind.Ghost, 100);
    private readonly Button btnExport = Theme.CreateButton("Dışa Aktar", ButtonKind.Ghost, 100);
    private readonly Button btnClose = Theme.CreateButton("Kapat", ButtonKind.Ghost, 90);
    private readonly Button btnSelect = Theme.CreateButton("Seç", ButtonKind.Primary, 100);
    private readonly Button btnSave;

    private readonly ContextMenuStrip menuNew = new();
    private readonly ContextMenuStrip menuGrid = new();
    private readonly ToolTip toolTip = new();
    private readonly System.Windows.Forms.Timer statusTimer = new() { Interval = 4000 };

    /// <summary>Seçim modunda kullanıcının seçtiği takım.</summary>
    public CuttingTool? SelectedTool { get; private set; }

    public IReadOnlyList<CuttingTool> Tools => tools;

    public frmToolBox(bool selectionMode = false, int? preselectToolNumber = null)
    {
        this.selectionMode = selectionMode;
        preselectNumber = preselectToolNumber;
        btnSave = Theme.CreateButton("Kaydet", selectionMode ? ButtonKind.Secondary : ButtonKind.Primary, 100);

        InitializeComponent();

        components?.Add(toolTip);
        components?.Add(statusTimer);
        components?.Add(menuNew);
        components?.Add(menuGrid);

        SuspendLayout();
        BuildForm();
        BuildHeader();
        BuildLeftPanel();
        BuildCenterPanel();
        BuildRightPanel();
        BuildFooter();
        BuildMenus();

        // Dock sırası: Fill önce eklenir, son eklenen kenara ilk yerleşir
        Controls.Add(centerPanel);
        Controls.Add(rightPanel);
        Controls.Add(leftPanel);
        Controls.Add(footer);
        Controls.Add(header);
        ResumeLayout(true);
    }

    // ═════════════════════════ YAŞAM DÖNGÜSÜ ═════════════════════════

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyDarkTitleBar(this);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        ApplyDarkScrollBars();

        try
        {
            tools = service.Load();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Takım kütüphanesi okunamadı, örnek kütüphane yüklendi.\n\n{ex.Message}",
                "Takım Kütüphanesi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            tools = CuttingTool.CreateSampleLibrary();
        }

        CuttingTool? pre = preselectNumber is int n ? tools.FirstOrDefault(x => x.ToolNumber == n) : null;
        ApplyFilter(pre);
        ShowStatus($"{tools.Count} takım yüklendi", Theme.Success);
        grid.Focus();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (dirty)
        {
            DialogResult r = MessageBox.Show(this,
                "Kaydedilmemiş değişiklikler var.\nKapatmadan önce kaydetmek ister misiniz?",
                "Takım Kütüphanesi", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

            if (r == DialogResult.Cancel || (r == DialogResult.Yes && !SaveLibrary()))
            {
                e.Cancel = true;
                return;
            }
        }
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.N: ShowNewMenu(); return true;
            case Keys.Control | Keys.D: DuplicateTool(); return true;
            case Keys.Control | Keys.S: SaveLibrary(); return true;
            case Keys.Control | Keys.F: txtSearch.Focus(); txtSearch.SelectAll(); return true;
            case Keys.Delete when grid.Focused: DeleteTool(); return true;
            case Keys.Enter when selectionMode && grid.Focused: ConfirmSelection(); return true;
            case Keys.Escape:
                if (txtSearch.Focused && txtSearch.TextLength > 0) { txtSearch.Clear(); return true; }
                if (propGrid.ContainsFocus) break; // PropertyGrid düzenlemesini iptal etsin
                Close();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ═════════════════════════ ARAYÜZ KURULUMU ═════════════════════════

    private void BuildForm()
    {
        Text = selectionMode ? "Takım Seç" : "Takım Kütüphanesi";
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = Theme.Normal;
        ClientSize = new Size(1320, 800);
        MinimumSize = new Size(1080, 640);
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;
        ShowIcon = false;
        ShowInTaskbar = false;
        DoubleBuffered = true;
    }

    private void BuildHeader()
    {
        header.Dock = DockStyle.Top;
        header.Height = 72;
        header.BackColor = Theme.Panel;
        header.Paint += Header_Paint;
        header.Resize += (_, _) => searchBox.Location = new Point(header.Width - searchBox.Width - 20, 17);

        lblTitle.Text = selectionMode ? "TAKIM SEÇ" : "TAKIM KÜTÜPHANESİ";
        lblTitle.Font = Theme.Title;
        lblTitle.ForeColor = Theme.TextPrimary;
        lblTitle.BackColor = Theme.Panel;
        lblTitle.AutoSize = true;
        lblTitle.Location = new Point(72, 13);

        lblSubtitle.Font = Theme.Small;
        lblSubtitle.ForeColor = Theme.TextMuted;
        lblSubtitle.BackColor = Theme.Panel;
        lblSubtitle.AutoSize = true;
        lblSubtitle.Location = new Point(74, 42);

        // Arama kutusu
        searchBox.Size = new Size(340, 38);
        searchBox.BackColor = Theme.Panel;
        searchBox.Paint += SearchBox_Paint;

        txtSearch.BorderStyle = BorderStyle.None;
        txtSearch.BackColor = Theme.Canvas;
        txtSearch.ForeColor = Theme.TextPrimary;
        txtSearch.Font = Theme.Normal;
        txtSearch.PlaceholderText = "Takım, uç kodu, tutucu ara...  (Ctrl+F)";
        txtSearch.Location = new Point(36, 11);
        txtSearch.Width = 264;
        txtSearch.TextChanged += (_, _) =>
        {
            btnClearSearch.Visible = txtSearch.TextLength > 0;
            ApplyFilter();
        };
        txtSearch.Enter += (_, _) => searchBox.Invalidate();
        txtSearch.Leave += (_, _) => searchBox.Invalidate();
        txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down && grid.Rows.Count > 0) { grid.Focus(); e.Handled = true; }
        };

        btnClearSearch.Text = "×";
        btnClearSearch.Font = new Font("Segoe UI", 12F);
        btnClearSearch.ForeColor = Theme.TextMuted;
        btnClearSearch.BackColor = Theme.Canvas;
        btnClearSearch.Size = new Size(24, 24);
        btnClearSearch.Location = new Point(306, 7);
        btnClearSearch.TextAlign = ContentAlignment.MiddleCenter;
        btnClearSearch.Cursor = Cursors.Hand;
        btnClearSearch.Visible = false;
        btnClearSearch.Click += (_, _) => { txtSearch.Clear(); txtSearch.Focus(); };
        btnClearSearch.MouseEnter += (_, _) => btnClearSearch.ForeColor = Theme.TextPrimary;
        btnClearSearch.MouseLeave += (_, _) => btnClearSearch.ForeColor = Theme.TextMuted;

        searchBox.Controls.Add(txtSearch);
        searchBox.Controls.Add(btnClearSearch);
        header.Controls.AddRange(new Control[] { lblTitle, lblSubtitle, searchBox });
    }

    private void BuildLeftPanel()
    {
        leftPanel.Dock = DockStyle.Left;
        leftPanel.Width = 230;
        leftPanel.BackColor = Theme.Panel;
        leftPanel.Padding = new Padding(0, 0, 1, 0);
        leftPanel.Paint += (_, e) =>
        {
            using var p = new Pen(Theme.Border);
            e.Graphics.DrawLine(p, leftPanel.Width - 1, 0, leftPanel.Width - 1, leftPanel.Height);
        };

        lstCategories.Dock = DockStyle.Fill;
        lstCategories.BorderStyle = BorderStyle.None;
        lstCategories.BackColor = Theme.Panel;
        lstCategories.ForeColor = Theme.TextPrimary;
        lstCategories.DrawMode = DrawMode.OwnerDrawFixed;
        lstCategories.ItemHeight = 40;
        lstCategories.IntegralHeight = false;
        lstCategories.Cursor = Cursors.Hand;

        lstCategories.Items.Add(new CategoryItem(null, "Tüm Takımlar"));
        foreach (ToolType t in Enum.GetValues<ToolType>())
            lstCategories.Items.Add(new CategoryItem(t, t.GetDescription()));
        lstCategories.SelectedIndex = 0;

        lstCategories.DrawItem += LstCategories_DrawItem;
        lstCategories.SelectedIndexChanged += (_, _) =>
        {
            currentCategory = (lstCategories.SelectedItem as CategoryItem)?.Type;
            ApplyFilter();
        };
        lstCategories.MouseMove += (_, e) =>
        {
            int i = lstCategories.IndexFromPoint(e.Location);
            if (i == hoverCategory) return;
            InvalidateCategory(hoverCategory);
            hoverCategory = i;
            InvalidateCategory(hoverCategory);
        };
        lstCategories.MouseLeave += (_, _) =>
        {
            InvalidateCategory(hoverCategory);
            hoverCategory = -1;
        };

        var catHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 8), BackColor = Theme.Panel };
        catHost.Controls.Add(lstCategories);

        lblStats.Dock = DockStyle.Bottom;
        lblStats.Height = 78;
        lblStats.Font = Theme.Small;
        lblStats.ForeColor = Theme.TextMuted;
        lblStats.BackColor = Theme.Panel;
        lblStats.Padding = new Padding(16, 10, 8, 10);
        toolTip.SetToolTip(lblStats, ToolLibraryService.DefaultPath);

        leftPanel.Controls.Add(catHost);
        leftPanel.Controls.Add(lblStats);
        leftPanel.Controls.Add(Theme.CreateSectionLabel("KATEGORİLER"));
    }

    private void BuildCenterPanel()
    {
        centerPanel.Dock = DockStyle.Fill;
        centerPanel.BackColor = Theme.Canvas;

        Theme.StyleGrid(grid);
        grid.Dock = DockStyle.Fill;
        grid.Columns.AddRange(
            FixedCol("colStrip", "", 8),
            FillCol("colT", "T KODU", 70, 95),
            FillCol("colName", "TAKIM ADI", 180, 140),
            FillCol("colType", "TİP", 140, 140),
            FillCol("colInsert", "UÇ KODU", 130, 100),
            FillCol("colSpec", "ÖZELLİK", 100, 90),
            FillCol("colHolder", "TUTUCU", 120, 100),
            FixedCol("colVc", "Vc", 70, right: true),
            FixedCol("colF", "f", 70, right: true));
        grid.Columns["colStrip"]!.Resizable = DataGridViewTriState.False;

        grid.SelectionChanged += (_, _) => OnToolSelected();
        grid.CellPainting += Grid_CellPainting;
        grid.Paint += Grid_Paint;
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0) return;
            if (selectionMode) ConfirmSelection();
            else propGrid.Focus();
        };
        grid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            grid.ClearSelection();
            grid.CurrentCell = grid.Rows[e.RowIndex].Cells["colName"];
        };

        centerPanel.Controls.Add(grid);
        centerPanel.Controls.Add(lblListTitle);
    }

    private void BuildRightPanel()
    {
        rightPanel.Dock = DockStyle.Right;
        rightPanel.Width = 380;
        rightPanel.BackColor = Theme.Panel;
        rightPanel.Padding = new Padding(1, 0, 0, 0);
        rightPanel.Paint += (_, e) =>
        {
            using var p = new Pen(Theme.Border);
            e.Graphics.DrawLine(p, 0, 0, 0, rightPanel.Height);
        };

        var previewHost = new Panel
        {
            Dock = DockStyle.Top,
            Height = 250,
            Padding = new Padding(12, 0, 12, 12),
            BackColor = Theme.Panel
        };
        preview.Dock = DockStyle.Fill;
        previewHost.Controls.Add(preview);

        Theme.StylePropertyGrid(propGrid);
        propGrid.Dock = DockStyle.Fill;
        propGrid.PropertyValueChanged += PropGrid_PropertyValueChanged;

        rightPanel.Controls.Add(propGrid);
        rightPanel.Controls.Add(Theme.CreateSectionLabel("ÖZELLİKLER"));
        rightPanel.Controls.Add(previewHost);
        rightPanel.Controls.Add(Theme.CreateSectionLabel("ÖNİZLEME"));
    }

    private void BuildFooter()
    {
        footer.Dock = DockStyle.Bottom;
        footer.Height = 66;
        footer.BackColor = Theme.Panel;
        footer.Padding = new Padding(16);
        footer.Paint += (_, e) =>
        {
            using var p = new Pen(Theme.Border);
            e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
        };

        var left = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Theme.Panel,
            Margin = Padding.Empty
        };
        var sep = new Panel { Width = 1, Height = 34, BackColor = Theme.Border, Margin = new Padding(4, 0, 12, 0) };
        left.Controls.AddRange(new Control[] { btnNew, btnDuplicate, btnDelete, sep, btnImport, btnExport });

        var right = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = Theme.Panel,
            Margin = Padding.Empty
        };
        foreach (Button b in new[] { btnClose, btnSave, btnSelect })
            b.Margin = new Padding(8, 0, 0, 0);

        right.Controls.Add(btnClose);
        right.Controls.Add(btnSave);
        if (selectionMode) right.Controls.Add(btnSelect);

        lblStatus.Dock = DockStyle.Fill;
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        lblStatus.Padding = new Padding(16, 0, 8, 0);
        lblStatus.ForeColor = Theme.TextMuted;
        lblStatus.BackColor = Theme.Panel;
        lblStatus.AutoEllipsis = true;
        lblStatus.Text = DefaultHint;

        footer.Controls.Add(lblStatus);
        footer.Controls.Add(right);
        footer.Controls.Add(left);

        btnNew.Click += (_, _) => ShowNewMenu();
        btnDuplicate.Click += (_, _) => DuplicateTool();
        btnDelete.Click += (_, _) => DeleteTool();
        btnImport.Click += (_, _) => ImportLibrary();
        btnExport.Click += (_, _) => ExportLibrary();
        btnSave.Click += (_, _) => SaveLibrary();
        btnClose.Click += (_, _) => Close();
        btnSelect.Click += (_, _) => ConfirmSelection();

        toolTip.SetToolTip(btnNew, "Yeni takım ekle (Ctrl+N)");
        toolTip.SetToolTip(btnDuplicate, "Seçili takımı çoğalt (Ctrl+D)");
        toolTip.SetToolTip(btnDelete, "Seçili takımı sil (Del)");
        toolTip.SetToolTip(btnImport, "JSON dosyasından takım içe aktar");
        toolTip.SetToolTip(btnExport, "Kütüphaneyi JSON dosyasına aktar");
        toolTip.SetToolTip(btnSave, "Kütüphaneyi kaydet (Ctrl+S)");
        toolTip.SetToolTip(btnSelect, "Takımı operasyona ata (Enter)");
    }

    private void BuildMenus()
    {
        var renderer = new DarkMenuRenderer();
        menuNew.Renderer = renderer;
        menuGrid.Renderer = renderer;
        menuNew.Font = Theme.Normal;
        menuGrid.Font = Theme.Normal;

        // "+ Yeni Takım" açılır menüsü: her takım tipi renkli noktayla
        foreach (ToolType type in Enum.GetValues<ToolType>())
        {
            ToolType tt = type;
            var item = new ToolStripMenuItem(type.GetDescription(), CreateDot(Theme.TypeColor(type)));
            item.Click += (_, _) => AddTool(tt);
            menuNew.Items.Add(item);
        }

        // Liste sağ tık menüsü
        var miSelect = new ToolStripMenuItem("Seç", null, (_, _) => ConfirmSelection())
        {
            Font = Theme.Bold,
            ShortcutKeyDisplayString = "Enter",
            Available = selectionMode
        };
        var miEdit = new ToolStripMenuItem("Düzenle", null, (_, _) => propGrid.Focus());
        var miDup = new ToolStripMenuItem("Çoğalt", null, (_, _) => DuplicateTool())
        {
            ShortcutKeyDisplayString = "Ctrl+D"
        };
        var miCopy = new ToolStripMenuItem("T Kodunu Kopyala", null, (_, _) =>
        {
            if (CurrentTool is not { } t) return;
            Clipboard.SetText(t.TCode);
            ShowStatus($"{t.TCode} panoya kopyalandı", Theme.Success);
        });
        var miDel = new ToolStripMenuItem("Sil", null, (_, _) => DeleteTool())
        {
            ShortcutKeyDisplayString = "Del",
            Tag = "danger"
        };

        menuGrid.Items.AddRange(new ToolStripItem[]
        {
            miSelect, miEdit, miDup, miCopy, new ToolStripSeparator(), miDel
        });
        menuGrid.Opening += (_, e) => e.Cancel = CurrentTool is null;
        grid.ContextMenuStrip = menuGrid;

        // Durum mesajı birkaç saniye sonra kısayol ipucuna döner
        statusTimer.Tick += (_, _) =>
        {
            statusTimer.Stop();
            lblStatus.ForeColor = Theme.TextMuted;
            lblStatus.Text = DefaultHint;
        };
    }
}
