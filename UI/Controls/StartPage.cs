using System.ComponentModel;
using System.Diagnostics;

namespace SmTurn;

/// <summary>Proje açık değilken gösterilen başlangıç sayfası.</summary>
[DesignerCategory("Code")]
public sealed class StartPage : UserControl
{
    private static readonly Color C_Back = Color.FromArgb(24, 28, 36);
    private static readonly Color C_Panel = Color.FromArgb(30, 35, 45);
    private static readonly Color C_Tile = Color.FromArgb(38, 44, 56);
    private static readonly Color C_TileHover = Color.FromArgb(48, 56, 72);
    private static readonly Color C_Accent = Color.FromArgb(0, 122, 204);
    private static readonly Color C_Dim = Color.FromArgb(150, 160, 175);

    /// <summary>Yeni proje: seçilen stok tipiyle.</summary>
    public event Action<StokTipi>? NewProjectRequested;

    /// <summary>Aç: null = galeri, dolu = doğrudan bu dosya.</summary>
    public event Action<string?>? OpenRequested;

    /// <summary>Örnek (demo) proje.</summary>
    public event Action? DemoRequested;

    private readonly FlowLayoutPanel recent;
    private readonly Label lblEmpty;
    private readonly List<ProjectCard> cards = new();
    private CancellationTokenSource? cts;
    private bool thumbsPending;

    public StartPage()
    {
        BackColor = C_Back;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        DoubleBuffered = true;

        // ---- Sol: yeni / aç ----
        var left = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 320,
            BackColor = C_Panel,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(28, 28, 20, 20),
            AutoScroll = true
        };
        left.Controls.Add(new Label
        {
            Text = "SmTurn",
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 26f, FontStyle.Bold),
            Margin = new Padding(0)
        });
        left.Controls.Add(new Label
        {
            Text = "Torna CAM",
            AutoSize = true,
            ForeColor = C_Dim,
            Margin = new Padding(3, 0, 0, 30)
        });

        left.Controls.Add(Section("YENİ PROJE"));
        left.Controls.Add(Tile("▬", "Çubuk Parça", "Dolu çubuk malzeme",
                               () => NewProjectRequested?.Invoke(StokTipi.Cubuk)));
        left.Controls.Add(Tile("◯", "Halka / Alyans", "Dış çap / iç çap / genişlik",
                               () => NewProjectRequested?.Invoke(StokTipi.Halka)));
        left.Controls.Add(Tile("🧪", "Örnek Proje", "Hazır işlemlerle deneme parçası",
                               () => DemoRequested?.Invoke()));

        left.Controls.Add(Section("AÇ"));
        left.Controls.Add(Tile("📂", "Proje Aç…", "Resimli proje galerisi",
                               () => OpenRequested?.Invoke(null)));

        // ---- Sağ: son projeler ----
        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 24, 20, 12) };
        var header = new Label
        {
            Text = "Son Projeler",
            Dock = DockStyle.Top,
            Height = 44,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold)
        };
        recent = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = C_Back };
        lblEmpty = new Label
        {
            Text = "Henüz proje yok.\nSoldan yeni bir proje başlatın veya kayıtlı bir projeyi açın.",
            AutoSize = true,
            ForeColor = C_Dim,
            Font = new Font("Segoe UI", 11f),
            Margin = new Padding(4, 8, 0, 0)
        };

        right.Controls.Add(recent);   // önce Fill
        right.Controls.Add(header);   // sonra Top
        Controls.Add(right);          // önce Fill
        Controls.Add(left);           // sonra Left
    }

    private static Label Section(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = C_Dim,
        Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
        Margin = new Padding(2, 10, 0, 8)
    };

    private static StartTile Tile(string icon, string title, string sub, Action click)
    {
        var t = new StartTile(icon, title, sub);
        t.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) click(); };
        return t;
    }

    // ================================================================
    //  SON PROJELER
    // ================================================================
    public void RefreshRecent()
    {
        cts?.Cancel();
        cts = new CancellationTokenSource();

        recent.SuspendLayout();
        foreach (var c in cards) c.Dispose();
        cards.Clear();
        recent.Controls.Clear();

        var files = RecentFiles.Load();
        if (files.Count == 0)
        {
            recent.Controls.Add(lblEmpty);
            recent.ResumeLayout();
            return;
        }

        foreach (var f in files)
        {
            var card = new ProjectCard(f, Path.GetFileNameWithoutExtension(f), File.GetLastWriteTime(f));
            card.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenRequested?.Invoke(card.FilePath); };
            var menu = CardMenu(card);
            card.ContextMenuStrip = menu;
            card.Disposed += (_, _) => menu.Dispose();
            cards.Add(card);
            recent.Controls.Add(card);
        }
        recent.ResumeLayout();

        if (IsHandleCreated) LoadThumbs();
        else thumbsPending = true;     // program açılırken pencere henüz oluşmadı
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (thumbsPending) { thumbsPending = false; LoadThumbs(); }
    }

    private void LoadThumbs()
    {
        var token = cts?.Token ?? CancellationToken.None;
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
                catch { img?.Dispose(); return; }
            }
        }, token);
    }

    private ContextMenuStrip CardMenu(ProjectCard card)
    {
        var m = new ContextMenuStrip { BackColor = C_Panel, ForeColor = Color.White, ShowImageMargin = false };
        m.Items.Add("Aç", null, (_, _) => OpenRequested?.Invoke(card.FilePath));
        m.Items.Add("Klasörde göster", null, (_, _) =>
        {
            try { Process.Start("explorer.exe", $"/select,\"{card.FilePath}\""); } catch { }
        });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Listeden kaldır", null, (_, _) =>
        {
            RecentFiles.Remove(card.FilePath);
            BeginInvoke(RefreshRecent);     // menü kapandıktan sonra yenile
        });
        return m;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { cts?.Cancel(); cts?.Dispose(); }
        base.Dispose(disposing);
    }

    // ================================================================
    //  SOL TARAFTAKİ BÜYÜK DÜĞME
    // ================================================================
    private sealed class StartTile : Control
    {
        private static readonly Font FIcon = new("Segoe UI Emoji", 16f);
        private static readonly Font FTitle = new("Segoe UI", 10.5f, FontStyle.Bold);
        private static readonly Font FSub = new("Segoe UI", 8.5f);

        private readonly string icon, title, sub;
        private bool hover;

        public StartTile(string icon, string title, string sub)
        {
            this.icon = icon; this.title = title; this.sub = sub;
            Size = new Size(264, 62);
            Margin = new Padding(0, 0, 0, 8);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(hover ? C_TileHover : C_Tile);
            if (hover) using (var b = new SolidBrush(C_Accent)) g.FillRectangle(b, 0, 0, 3, Height);

            const TextFormatFlags vc = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, icon, FIcon, new Rectangle(8, 0, 42, Height), Color.White,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, title, FTitle, new Rectangle(56, 9, Width - 62, 24), Color.White, vc);
            TextRenderer.DrawText(g, sub, FSub, new Rectangle(56, 32, Width - 62, 20), C_Dim, vc);
        }
    }
}
