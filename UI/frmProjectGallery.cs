using System.ComponentModel;

namespace SmTurn;

/// <summary>Resimli proje seçme penceresi.</summary>
[DesignerCategory("Code")]
public sealed class frmProjectGallery : Form
{
    private static readonly Color C_Back = Color.FromArgb(24, 28, 36);
    private static readonly Color C_Panel = Color.FromArgb(30, 35, 45);
    private static readonly Color C_Field = Color.FromArgb(42, 48, 60);
    private static readonly Color C_Accent = Color.FromArgb(0, 122, 204);
    private static readonly Color C_Dim = Color.FromArgb(150, 160, 175);

    private readonly FlowLayoutPanel flow;
    private readonly TextBox txtSearch;
    private readonly Label lblFolder;
    private readonly Button btnOpen;
    private readonly List<ProjectCard> cards = new();
    private ProjectCard? selected;
    private CancellationTokenSource? cts;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? SelectedPath { get; private set; }

    public frmProjectGallery()
    {
        Text = "Projeler";
        Size = new Size(1020, 700);
        MinimumSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = C_Back;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        ShowInTaskbar = false;

        // ---- Üst çubuk ----
        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = C_Panel,
            Padding = new Padding(16, 14, 16, 0),
            WrapContents = false
        };
        var title = new Label
        {
            Text = "Kayıtlı Projeler",
            AutoSize = true,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            Margin = new Padding(0, 0, 24, 0)
        };
        txtSearch = new TextBox
        {
            PlaceholderText = "🔍  Proje ara…",
            Width = 280,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = C_Field,
            ForeColor = Color.White,
            Margin = new Padding(0, 4, 16, 0)
        };
        txtSearch.TextChanged += (_, _) => ApplyFilter();

        var btnFolder = MakeButton("📁  Klasör Seç…");
        btnFolder.Click += (_, _) => PickFolder();
        var btnFile = MakeButton("Dosyadan Aç…");
        btnFile.Click += (_, _) => PickFile();

        top.Controls.AddRange([title, txtSearch, btnFolder, btnFile]);

        lblFolder = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            ForeColor = C_Dim,
            BackColor = C_Panel,
            Padding = new Padding(18, 0, 0, 6),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 8.5f),
            AutoEllipsis = true
        };

        // ---- Kartlar ----
        flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = C_Back,
            Padding = new Padding(12)
        };

        // ---- Alt çubuk ----
        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            BackColor = C_Panel,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(16, 12, 16, 0)
        };
        var btnCancel = MakeButton("İptal");
        btnCancel.DialogResult = DialogResult.Cancel;
        btnOpen = MakeButton("Aç");
        btnOpen.BackColor = C_Accent;
        btnOpen.Width = 120;
        btnOpen.Enabled = false;
        btnOpen.Click += (_, _) => Accept();
        bottom.Controls.AddRange([btnCancel, btnOpen]);

        // Dock sırası: önce Fill, sonra kenarlar
        Controls.Add(flow);
        Controls.Add(lblFolder);
        Controls.Add(top);
        Controls.Add(bottom);

        AcceptButton = btnOpen;
        CancelButton = btnCancel;

        Load += (_, _) => LoadFolder(ProjectFiles.Folder);
        FormClosed += (_, _) => cts?.Cancel();
    }

    private Button MakeButton(string text)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = C_Field,
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(0, 0, 8, 0)
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(60, 68, 82);
        return b;
    }

    // ================================================================
    private void LoadFolder(string dir)
    {
        cts?.Cancel();
        cts = new CancellationTokenSource();
        var token = cts.Token;

        flow.SuspendLayout();
        foreach (var c in cards) c.Dispose();
        cards.Clear();
        flow.Controls.Clear();
        selected = null;
        btnOpen.Enabled = false;
        lblFolder.Text = "📂  " + dir;

        var files = Directory.Exists(dir)
            ? new DirectoryInfo(dir).GetFiles("*.smt").OrderByDescending(f => f.LastWriteTime).ToList()
            : new List<FileInfo>();

        if (files.Count == 0)
        {
            flow.Controls.Add(new Label
            {
                Text = "Bu klasörde kayıtlı proje yok.\nProje kaydettiğinizde burada görünür.",
                AutoSize = true,
                ForeColor = C_Dim,
                Font = new Font("Segoe UI", 11f),
                Margin = new Padding(20)
            });
            flow.ResumeLayout();
            return;
        }

        foreach (var f in files)
        {
            var card = new ProjectCard(f.FullName, Path.GetFileNameWithoutExtension(f.Name), f.LastWriteTime);
            card.Click += (_, _) => Select(card);
            card.DoubleClick += (_, _) => { Select(card); Accept(); };
            cards.Add(card);
            flow.Controls.Add(card);
        }
        flow.ResumeLayout();
        ApplyFilter();

        // Küçük resimleri arka planda yükle
        var list = cards.ToList();
        Task.Run(() =>
        {
            foreach (var card in list)
            {
                if (token.IsCancellationRequested) return;
                var img = ProjectFiles.LoadThumb(card.FilePath);
                try
                {
                    BeginInvoke(() =>
                    {
                        if (token.IsCancellationRequested || card.IsDisposed) img?.Dispose();
                        else card.SetImage(img);
                    });
                }
                catch { img?.Dispose(); return; }   // pencere kapandı
            }
        }, token);
    }

    private void ApplyFilter()
    {
        string q = txtSearch.Text.Trim();
        foreach (var c in cards)
            c.Visible = q.Length == 0 || c.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase);
    }

    private void Select(ProjectCard card)
    {
        if (selected is not null) selected.IsSelected = false;
        selected = card;
        card.IsSelected = true;
        btnOpen.Enabled = true;
    }

    private void Accept()
    {
        if (selected is null) return;
        SelectedPath = selected.FilePath;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void PickFolder()
    {
        using var d = new FolderBrowserDialog { SelectedPath = ProjectFiles.Folder, Description = "Proje klasörünü seçin" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        ProjectFiles.Folder = d.SelectedPath;
        LoadFolder(d.SelectedPath);
    }

    private void PickFile()
    {
        using var d = new OpenFileDialog
        {
            Filter = "SmTurn Projesi (*.smt)|*.smt|Tüm dosyalar (*.*)|*.*",
            InitialDirectory = ProjectFiles.Folder
        };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        SelectedPath = d.FileName;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { cts?.Cancel(); cts?.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>Galerideki tek proje kartı.</summary>
[DesignerCategory("Code")]
internal sealed class ProjectCard : Control
{
    private Image? img;
    private bool loaded, hover, sel;
    private readonly DateTime date;

    public string FilePath { get; }
    public string Title { get; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsSelected { get => sel; set { sel = value; Invalidate(); } }

    public ProjectCard(string path, string title, DateTime date)
    {
        FilePath = path;
        Title = title;
        this.date = date;
        Size = new Size(230, 212);
        Margin = new Padding(8);
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        new ToolTip().SetToolTip(this, path);
    }

    public void SetImage(Image? i)
    {
        img?.Dispose();
        img = i;
        loaded = true;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(hover ? Color.FromArgb(42, 49, 63) : Color.FromArgb(34, 40, 52));

        var ir = new Rectangle(8, 8, Width - 16, 142);
        using (var b = new SolidBrush(Color.FromArgb(24, 28, 36))) g.FillRectangle(b, ir);

        if (img is not null)
        {
            float k = Math.Min(ir.Width / (float)img.Width, ir.Height / (float)img.Height);
            float w = img.Width * k, h = img.Height * k;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, ir.X + (ir.Width - w) / 2, ir.Y + (ir.Height - h) / 2, w, h);
        }
        else
        {
            TextRenderer.DrawText(g, loaded ? "Önizleme yok" : "Yükleniyor…", Font, ir,
                Color.FromArgb(110, 120, 135), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            TextRenderer.DrawText(g, Title, f, new Rectangle(8, 156, Width - 16, 24), Color.White,
                TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
        using (var f = new Font("Segoe UI", 8.5f))
            TextRenderer.DrawText(g, date.ToString("dd.MM.yyyy  HH:mm"), f, new Rectangle(8, 182, Width - 16, 20),
                Color.FromArgb(150, 160, 175), TextFormatFlags.VerticalCenter);

        var border = sel ? Color.FromArgb(0, 122, 204) : Color.FromArgb(52, 60, 74);
        using var p = new Pen(border, sel ? 3f : 1f);
        g.DrawRectangle(p, sel ? 1 : 0, sel ? 1 : 0, Width - (sel ? 3 : 1), Height - (sel ? 3 : 1));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { img?.Dispose(); img = null; }
        base.Dispose(disposing);
    }
}
