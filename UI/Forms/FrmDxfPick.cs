using SmTurn.Core.Models;
using SmTurn.Services;
using SmTurn.UI.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace SmTurn.Dxf;

// ====================================================================
//  VERİ
// ====================================================================
/// <summary>Seçilen çizgilerin parça koordinatındaki özeti. Z0 = bitmiş ön yüz, R = yarıçap.</summary>
public sealed class DxfSel
{
    public int Count { get; set; }
    public bool Inner { get; set; }
    public bool AllVertical { get; set; }
    public bool IsCorner { get; set; }
    public bool HasArc { get; set; }
    public bool ProfileArc { get; set; }
    public bool ArcMidHigh { get; set; }
    public bool CornerIsArc { get; set; }
    public bool CornerFront { get; set; }
    public bool MixedDiameters { get; set; }
    public double ZFront { get; set; }
    public double ZBack { get; set; }
    public double RMin { get; set; }
    public double RMax { get; set; }
    public double FlatR { get; set; }
    public double ArcRadius { get; set; }
    public double ArcSweepDeg { get; set; }
    public double CornerDz { get; set; }
    public double CornerDr { get; set; }
    public OpTip Suggested { get; set; } = OpTip.DisTorna;
    public string Title { get; set; } = "";
    public string Info { get; set; } = "";

    public double Length => ZFront - ZBack;
    public double CornerAngle => CornerDz > 1e-9 ? Math.Atan2(CornerDr, CornerDz) * 180 / Math.PI : 0;
}

public sealed record DxfPickRequest(OpTip Tip, string ToolCode, DxfSel Sel);
public sealed record DxfPickResult(bool Ok, string Text);

internal sealed record DxfItem(object Value, string Text)
{
    public override string ToString() => Text;
}

// ====================================================================
//  RENK / YARDIMCI
// ====================================================================
internal static class DxfUi
{
    public static readonly Color Back = Color.FromArgb(18, 23, 30);
    public static readonly Color Body = Color.FromArgb(30, 34, 41);
    public static readonly Color Field = Color.FromArgb(36, 41, 49);
    public static readonly Color Head = Color.FromArgb(61, 49, 46);
    public static readonly Color Peach = Color.FromArgb(239, 185, 148);
    public static readonly Color Copper = Color.FromArgb(174, 130, 103);
    public static readonly Color Fg = Color.FromArgb(239, 237, 233);
    public static readonly Color Muted = Color.FromArgb(183, 188, 195);
    public static readonly Color Line = Color.FromArgb(200, 205, 212);
    public static readonly Color Done = Color.FromArgb(120, 205, 150);
    public static readonly Color Warn = Color.FromArgb(240, 200, 120);
    public static readonly Color Error = Color.FromArgb(240, 120, 110);

    public static string F(double v) => v.ToString("0.###", CultureInfo.CurrentCulture);

    public static void StyleButton(Button b, bool primary)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.UseVisualStyleBackColor = false;
        b.Cursor = Cursors.Hand;
        b.BackColor = primary ? Peach : Head;
        b.ForeColor = primary ? Color.FromArgb(45, 35, 29) : Peach;
        b.FlatAppearance.BorderColor = Copper;
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.Padding = new Padding(8, 2, 8, 2);
        if (primary) b.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
    }

    public static void StyleField(Control c)
    {
        c.BackColor = Field;
        c.ForeColor = Fg;
        if (c is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
    }

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d < 2) { p.AddRectangle(r); return p; }
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

// ====================================================================
//  TAKIMLAR
// ====================================================================
internal static class DxfTools
{
    /// <summary>ToolCatalog içindeki takım listesini bulur (adı ne olursa olsun).</summary>
    public static List<CuttingTool> All()
    {
        const BindingFlags fl = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var t = typeof(ToolCatalog);

        foreach (var p in t.GetProperties(fl))
        {
            if (p.GetIndexParameters().Length != 0 ||
                !typeof(IEnumerable<CuttingTool>).IsAssignableFrom(p.PropertyType)) continue;
            try
            {
                if (p.GetValue(null) is IEnumerable<CuttingTool> e) return e.Where(x => x is not null).ToList();
            }
            catch (TargetInvocationException) { }
        }

        foreach (var f in t.GetFields(fl))
        {
            if (!typeof(IEnumerable<CuttingTool>).IsAssignableFrom(f.FieldType)) continue;
            if (f.GetValue(null) is IEnumerable<CuttingTool> e) return e.Where(x => x is not null).ToList();
        }

        return new List<CuttingTool>();
    }

    public static ToolType[] For(OpTip tip, bool inner) => tip switch
    {
        OpTip.DisTorna or OpTip.AlinTemizleme => new[] { ToolType.ODTurning },
        OpTip.IcTorna => new[] { ToolType.IDBoring },
        OpTip.KoseIsleme => new[] { inner ? ToolType.IDBoring : ToolType.ODTurning },
        OpTip.DisKanal or OpTip.IcKanal => new[] { ToolType.Grooving },
        OpTip.DisDisAcma or OpTip.IcDisAcma => new[] { ToolType.Threading },
        OpTip.Delme => new[] { ToolType.Drilling },
        OpTip.Kilavuz => new[] { ToolType.Tapping },
        OpTip.Kesme => new[] { ToolType.Parting, ToolType.Grooving },
        _ => Array.Empty<ToolType>()
    };
}

// ====================================================================
//  PENCERE
// ====================================================================
public sealed class FrmDxfPick : Form
{
    private const string AllLayers = "(Tüm katmanlar)";
    private const string Help =
        "Çizgiye tıklayın → işlem tipini ve takımı seçin.   Ctrl+tık: birden fazla çizgi.   " +
        "Tekerlek: yakınlaştır.   Sağ tuş sürükle: kaydır.";

    private static string? lastFile;
    private static string lastLayer = "";
    private static decimal lastAxis;
    private static bool lastFront = true;

    private readonly Func<DxfPickRequest, DxfPickResult> addOperation;
    private readonly DxfCanvas canvas = new() { Dock = DockStyle.Fill };
    private readonly PickCard card = new();
    private readonly Button btnOpen = new() { Text = "DXF Aç…", AutoSize = true };
    private readonly Button btnFit = new() { Text = "Sığdır", AutoSize = true };
    private readonly Label lblFile = new() { AutoSize = true, ForeColor = DxfUi.Peach, Margin = new Padding(10, 8, 0, 0) };
    private readonly ComboBox cmbLayer = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(0, 4, 0, 0) };
    private readonly NumericUpDown numAxis = new()
    {
        Minimum = -100000,
        Maximum = 100000,
        DecimalPlaces = 3,
        Increment = 0.5m,
        Width = 90,
        TextAlign = HorizontalAlignment.Right,
        Margin = new Padding(0, 4, 0, 0)
    };
    private readonly CheckBox chkFront = new() { Text = "Ön yüz sağda", AutoSize = true, Checked = true, Margin = new Padding(14, 7, 0, 0) };
    private readonly Label lblStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 30,
        Padding = new Padding(10, 0, 10, 0),
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true
    };

    private DxfDocument? doc;
    private bool loading;

    public FrmDxfPick(Func<CamProject> project,
                      Func<DxfPickRequest, DxfPickResult> addOperation,
                      Func<OpTip, string?> defaultTool)
    {
        this.addOperation = addOperation;

        Text = "DXF'ten İşlem Ekle";
        Size = new Size(1100, 700);
        MinimumSize = new Size(760, 480);
        BackColor = DxfUi.Body;
        ForeColor = DxfUi.Fg;
        Font = new Font("Segoe UI", 9.5f);
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;

        canvas.Project = project;
        card.DefaultTool = defaultTool;
        canvas.Controls.Add(card);

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            Padding = new Padding(8, 7, 8, 0),
            WrapContents = false,
            BackColor = DxfUi.Body
        };
        Label L(string t) => new() { Text = t, AutoSize = true, ForeColor = DxfUi.Muted, Margin = new Padding(16, 8, 4, 0) };
        btnFit.Margin = new Padding(14, 0, 0, 0);
        bar.Controls.AddRange(new Control[] { btnOpen, lblFile, L("Katman"), cmbLayer, L("Eksen Y"), numAxis, chkFront, btnFit });

        Controls.Add(canvas);
        Controls.Add(bar);
        Controls.Add(lblStatus);

        DxfUi.StyleButton(btnOpen, true);
        DxfUi.StyleButton(btnFit, false);
        DxfUi.StyleField(cmbLayer);
        DxfUi.StyleField(numAxis);
        lblStatus.BackColor = DxfUi.Field;

        loading = true;
        numAxis.Value = Math.Clamp(lastAxis, numAxis.Minimum, numAxis.Maximum);
        chkFront.Checked = lastFront;
        loading = false;

        btnOpen.Click += (_, _) => Browse();
        btnFit.Click += (_, _) => canvas.Fit();
        cmbLayer.SelectedIndexChanged += (_, _) => ApplyView();
        numAxis.ValueChanged += (_, _) => ApplyView();
        chkFront.CheckedChanged += (_, _) => ApplyView();

        canvas.SelectionChanged += OnSelection;
        card.AddClicked += OnAdd;
        card.CancelClicked += () => { card.Visible = false; canvas.ClearSelection(); };

        Activated += (_, _) => canvas.Invalidate();   // stok değişmiş olabilir
        Load += (_, _) => CenterOnOwner();
        Shown += (_, _) =>
        {
            if (lastFile is not null && File.Exists(lastFile)) LoadFile(lastFile);
            else Browse();
        };

        SetStatus(Help, false);
    }

    private void CenterOnOwner()
    {
        if (Owner is null) { CenterToScreen(); return; }
        Location = new Point(Owner.Left + (Owner.Width - Width) / 2, Owner.Top + (Owner.Height - Height) / 2);
    }

    // ------------------------------------------------------------ dosya
    private void Browse()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "DXF çizimi seç",
            Filter = "DXF çizimi (*.dxf)|*.dxf|Tüm dosyalar (*.*)|*.*"
        };
        if (lastFile is not null) dlg.InitialDirectory = Path.GetDirectoryName(lastFile);
        if (dlg.ShowDialog(this) == DialogResult.OK) LoadFile(dlg.FileName);
    }

    private void LoadFile(string path)
    {
        try
        {
            doc = DxfReader.Load(path);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            SetStatus("DXF okunamadı: " + ex.Message, true);
            return;
        }

        lastFile = path;
        lblFile.Text = Path.GetFileName(path);
        card.Visible = false;

        loading = true;
        cmbLayer.Items.Clear();
        cmbLayer.Items.Add(AllLayers);
        foreach (var l in doc.Layers) cmbLayer.Items.Add(l);
        int idx = lastLayer.Length == 0 ? 0 : cmbLayer.Items.IndexOf(lastLayer);
        cmbLayer.SelectedIndex = idx < 0 ? 0 : idx;
        loading = false;

        canvas.SetDocument(doc);
        ApplyView();

        SetStatus(doc.Warnings.Count > 0 ? "⚠ " + string.Join("  ", doc.Warnings) : Help, false);
    }

    private void ApplyView()
    {
        if (loading) return;
        lastLayer = cmbLayer.SelectedItem is string l && l != AllLayers ? l : "";
        lastAxis = numAxis.Value;
        lastFront = chkFront.Checked;
        card.Visible = false;
        canvas.SetView(lastLayer, (double)lastAxis, lastFront);
    }

    // ------------------------------------------------------------ seçim / ekleme
    private void OnSelection(Point at)
    {
        var s = canvas.Describe();
        if (s is null) { card.Visible = false; return; }
        card.ShowFor(s, at);
    }

    private void OnAdd(OpTip tip, string code)
    {
        if (card.Current is not { } sel) return;
        if (code.Length == 0) { card.SetHint("Takım seçin.", true); return; }
        if (ToolCatalog.Find(code) is null) { card.SetHint($"'{code}' Takım Kütüphanesi'nde yok.", true); return; }

        DxfPickResult r;
        try
        {
            r = addOperation(new DxfPickRequest(tip, code, sel));
        }
        catch (Exception ex)
        {
            card.SetHint("Eklenemedi: " + ex.Message, true);
            return;
        }

        if (!r.Ok) { card.SetHint(r.Text, true); return; }

        canvas.MarkAssigned($"{CamUi.EnumText(tip)} · {code}");
        card.Visible = false;
        SetStatus("✔ " + r.Text, false);
    }

    private void SetStatus(string text, bool error)
    {
        lblStatus.Text = text;
        lblStatus.ForeColor = error ? DxfUi.Error : DxfUi.Muted;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (card.Visible && keyData == Keys.Enter && !card.IsDropped) { card.Submit(); return true; }
        if (card.Visible && keyData == Keys.Escape) { card.Visible = false; canvas.ClearSelection(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}

// ====================================================================
//  ÇİZİM ALANI
// ====================================================================
internal sealed class DxfCanvas : Control
{
    private const double Tol = 0.01;

    private enum SegKind { Vertical, Horizontal, Slant, Arc }

    private sealed class Item
    {
        public Item(DxfSeg seg, P2[] raw) { Seg = seg; Raw = raw; }
        public DxfSeg Seg { get; }
        public P2[] Raw { get; }
        public (double Z, double R)[] Part { get; set; } = Array.Empty<(double Z, double R)>();
        public bool Visible { get; set; }
    }

    private readonly List<Item> items = new();
    private readonly HashSet<int> selection = new();
    private readonly Dictionary<int, string> assigned = new();
    private readonly ToolTip tip = new() { InitialDelay = 300 };
    private int hover = -1;
    private double k = 1, cx, cy;
    private bool panning, fitted;
    private Point last;
    private string layer = "";
    private double axisY;
    private bool frontRight = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<CamProject>? Project { get; set; }
    public double XRef { get; private set; }
    public double PartZMin { get; private set; }
    public bool HasGeometry => items.Any(i => i.Visible);
    public event Action<Point>? SelectionChanged;

    public DxfCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        BackColor = DxfUi.Back;
        TabStop = true;
        Cursor = Cursors.Cross;
    }

    // ------------------------------------------------------------ veri
    public void SetDocument(DxfDocument? doc)
    {
        items.Clear();
        selection.Clear();
        assigned.Clear();
        hover = -1;
        if (doc is not null)
            foreach (var s in doc.Segments) items.Add(new Item(s, Sample(s)));
        fitted = false;
        Recompute();
        Fit();
    }

    public void SetView(string layerName, double axis, bool front)
    {
        layer = layerName;
        axisY = axis;
        frontRight = front;
        selection.Clear();
        Recompute();
        Fit();
    }

    public void ClearSelection()
    {
        selection.Clear();
        Invalidate();
    }

    public void MarkAssigned(string text)
    {
        foreach (int i in selection)
            assigned[i] = assigned.TryGetValue(i, out var old) ? old + "\n" + text : text;
        selection.Clear();
        Invalidate();
    }

    private static P2[] Sample(DxfSeg s)
    {
        switch (s)
        {
            case DxfLine l:
                return new[] { l.A, l.B };
            case DxfArc a:
                int n = Math.Max(8, (int)Math.Ceiling(Math.Abs(a.Sweep) / (Math.PI / 36)));
                var p = new P2[n + 1];
                for (int i = 0; i <= n; i++) p[i] = a.At(a.A0 + a.Sweep * i / n);
                return p;
            default:
                return Array.Empty<P2>();
        }
    }

    private void Recompute()
    {
        foreach (var it in items)
            it.Visible = layer.Length == 0 || string.Equals(it.Seg.Layer, layer, StringComparison.OrdinalIgnoreCase);

        var xs = items.Where(i => i.Visible).SelectMany(i => i.Raw)
                      .Where(p => p.Y - axisY > Tol).Select(p => p.X).ToList();
        XRef = xs.Count == 0 ? 0 : (frontRight ? xs.Max() : xs.Min());

        foreach (var it in items)
            it.Part = it.Raw.Select(p => (ToZ(p.X), p.Y - axisY)).ToArray();

        var zs = items.Where(i => i.Visible).SelectMany(i => i.Part)
                      .Where(p => p.R > Tol).Select(p => p.Z).ToList();
        PartZMin = zs.Count == 0 ? 0 : zs.Min();
        Invalidate();
    }

    private double ToZ(double x) => frontRight ? x - XRef : XRef - x;
    private double ToX(double z) => frontRight ? XRef + z : XRef - z;

    private (double Face, double OD, double ID, double Len)? Stock()
    {
        var p = Project?.Invoke();
        if (p?.Stock is not { } st || !HasGeometry) return null;
        return (FacePart.FaceTotal(p), st.OD, st.ID, st.Len);
    }

    // ------------------------------------------------------------ görünüm
    private PointF S(P2 p) =>
        new((float)(Width / 2.0 + (p.X - cx) * k), (float)(Height / 2.0 - (p.Y - cy) * k));

    private P2 W(Point s) =>
        new(cx + (s.X - Width / 2.0) / k, cy - (s.Y - Height / 2.0) / k);

    public void Fit()
    {
        var pts = items.Where(i => i.Visible).SelectMany(i => i.Raw).ToList();
        if (Stock() is { } st)
        {
            pts.Add(new P2(ToX(st.Face), axisY + st.OD / 2));
            pts.Add(new P2(ToX(st.Face - st.Len), axisY));
        }
        if (pts.Count == 0 || Width < 20 || Height < 20) { Invalidate(); return; }

        double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X);
        double y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
        double w = Math.Max(1, x1 - x0), h = Math.Max(1, y1 - y0);

        k = Math.Min((Width - 80) / w, (Height - 80) / h);
        if (k <= 0) k = 1;
        cx = (x0 + x1) / 2;
        cy = (y0 + y1) / 2;
        fitted = true;
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!fitted) Fit();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (!HasGeometry)
        {
            string t = items.Count == 0
                ? "Üstteki \"DXF Aç…\" ile bir çizim seçin."
                : "Bu katmanda çizgi yok. Katman seçimini kontrol edin.";
            TextRenderer.DrawText(g, t, Font, ClientRectangle, DxfUi.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        // Eksen
        using (var ax = new Pen(Color.FromArgb(200, 70, 70)) { DashStyle = DashStyle.DashDot })
        {
            float y = S(new P2(0, axisY)).Y;
            g.DrawLine(ax, 0, y, Width, y);
        }

        // Stok (Stok panelinde girilen değerler)
        if (Stock() is { } st)
        {
            var a = S(new P2(ToX(st.Face), axisY + st.OD / 2));
            var b = S(new P2(ToX(st.Face - st.Len), axisY + st.ID / 2));
            var rc = RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            using var fill = new SolidBrush(Color.FromArgb(40, 0, 122, 204));
            using var edge = new Pen(Color.FromArgb(130, 0, 140, 230));
            g.FillRectangle(fill, rc);
            g.DrawRectangle(edge, rc.X, rc.Y, rc.Width, rc.Height);
        }

        // Z0
        float zx = S(new P2(XRef, axisY)).X;
        using (var z0 = new Pen(Color.FromArgb(110, DxfUi.Peach)) { DashStyle = DashStyle.Dash })
            g.DrawLine(z0, zx, 0, zx, Height);
        TextRenderer.DrawText(g, "Z0", Font, new Point((int)zx + 4, 6), DxfUi.Peach);

        // Çizgiler
        using var normal = new Pen(DxfUi.Line, 1.4f);
        using var done = new Pen(DxfUi.Done, 2.2f);
        using var hov = new Pen(Color.FromArgb(255, 228, 205), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var sel = new Pen(DxfUi.Peach, 3.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        void Draw(int i, Pen pen)
        {
            var it = items[i];
            if (!it.Visible || it.Raw.Length < 2) return;
            g.DrawLines(pen, it.Raw.Select(S).ToArray());
        }

        for (int i = 0; i < items.Count; i++)
            if (!selection.Contains(i) && i != hover) Draw(i, assigned.ContainsKey(i) ? done : normal);
        if (hover >= 0 && !selection.Contains(hover)) Draw(hover, hov);
        foreach (int i in selection) Draw(i, sel);

        TextRenderer.DrawText(g, "Turuncu: seçili   Yeşil: işlem eklendi   Mavi: stok",
            Font, new Point(10, Height - 24), DxfUi.Muted);
    }

    // ------------------------------------------------------------ fare
    private int HitTest(Point m)
    {
        int best = -1;
        double bestD = 7;
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (!it.Visible || it.Raw.Length < 2) continue;
            var pts = it.Raw.Select(S).ToArray();
            for (int j = 0; j + 1 < pts.Length; j++)
            {
                double d = DistSeg(m, pts[j], pts[j + 1]);
                if (d < bestD) { bestD = d; best = i; }
            }
        }
        return best;
    }

    private static double DistSeg(Point p, PointF a, PointF b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
        double t = l2 < 1e-9 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2, 0, 1);
        double x = a.X + t * dx - p.X, y = a.Y + t * dy - p.Y;
        return Math.Sqrt(x * x + y * y);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (!ContainsFocus) Focus();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();

        if (e.Button is MouseButtons.Middle or MouseButtons.Right)
        {
            panning = true;
            last = e.Location;
            Cursor = Cursors.SizeAll;
            return;
        }
        if (e.Button != MouseButtons.Left || !HasGeometry) return;

        int hit = HitTest(e.Location);
        bool ctrl = (ModifierKeys & Keys.Control) != 0;

        if (hit >= 0)
        {
            if (ctrl) { if (!selection.Remove(hit)) selection.Add(hit); }
            else { selection.Clear(); selection.Add(hit); }
        }
        else if (!ctrl) selection.Clear();
        else return;

        Invalidate();
        SelectionChanged?.Invoke(e.Location);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (panning)
        {
            cx -= (e.X - last.X) / k;
            cy += (e.Y - last.Y) / k;
            last = e.Location;
            Invalidate();
            return;
        }

        int h = HitTest(e.Location);
        if (h == hover) return;
        hover = h;
        Cursor = h >= 0 ? Cursors.Hand : Cursors.Cross;
        tip.SetToolTip(this, h >= 0 && assigned.TryGetValue(h, out var n) ? n : "");
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!panning) return;
        panning = false;
        Cursor = Cursors.Cross;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!HasGeometry) return;
        var w = W(e.Location);
        k = Math.Clamp(k * (e.Delta > 0 ? 1.2 : 1 / 1.2), 0.01, 5000);
        cx = w.X - (e.X - Width / 2.0) / k;
        cy = w.Y + (e.Y - Height / 2.0) / k;
        Invalidate();
    }

    // ------------------------------------------------------------ seçim analizi
    private static SegKind KindOf(Item it)
    {
        if (it.Seg is DxfArc) return SegKind.Arc;
        var a = it.Part[0];
        var b = it.Part[^1];
        if (Math.Abs(a.Z - b.Z) < Tol) return SegKind.Vertical;
        if (Math.Abs(a.R - b.R) < Tol) return SegKind.Horizontal;
        return SegKind.Slant;
    }

    private static IEnumerable<double> RAt(Item it, double z)
    {
        var p = it.Part;
        for (int j = 0; j + 1 < p.Length; j++)
        {
            var a = p[j];
            var b = p[j + 1];
            if (Math.Abs(b.Z - a.Z) < 1e-9) continue;
            if (z < Math.Min(a.Z, b.Z) - 1e-9 || z > Math.Max(a.Z, b.Z) + 1e-9) continue;
            yield return a.R + (z - a.Z) / (b.Z - a.Z) * (b.R - a.R);
        }
    }

    /// <summary>Çizginin altında (eksene doğru) başka çizgi yoksa ve üstünde varsa: iç profil.</summary>
    private bool IsInner(Item probe)
    {
        var p = probe.Part;
        double zm = (p.Max(q => q.Z) + p.Min(q => q.Z)) / 2;
        var own = RAt(probe, zm).ToList();
        if (own.Count == 0) return false;

        double r = own[0];
        if (r <= Tol) return false;

        var others = items.Where(i => i.Visible && !ReferenceEquals(i, probe))
                          .SelectMany(i => RAt(i, zm)).Where(x => x > Tol).ToList();
        return others.Any(x => x > r + Tol) && !others.Any(x => x < r - Tol);
    }

    private static bool IsQuarterCorner(DxfSel s) => s.ArcSweepDeg is > 80 and < 100 && s.ArcRadius <= 3.5;

    public DxfSel? Describe()
    {
        var segs = selection.OrderBy(i => i).Select(i => items[i]).Where(i => i.Part.Length >= 2).ToList();
        if (segs.Count == 0) return null;

        var pts = segs.SelectMany(i => i.Part).ToList();
        var s = new DxfSel
        {
            Count = segs.Count,
            ZFront = pts.Max(p => p.Z),
            ZBack = pts.Min(p => p.Z),
            RMin = Math.Max(0, pts.Min(p => p.R)),
            RMax = Math.Max(0, pts.Max(p => p.R))
        };

        var kinds = segs.Select(KindOf).ToList();
        s.AllVertical = kinds.All(x => x == SegKind.Vertical);

        int probe = kinds.FindIndex(x => x != SegKind.Vertical);
        if (probe >= 0) s.Inner = IsInner(segs[probe]);

        // Düz çap: en uzun yatay çizgi
        var flats = segs.Where((it, i) => kinds[i] == SegKind.Horizontal).ToList();
        if (flats.Count > 0)
        {
            var longest = flats.OrderByDescending(it => Math.Abs(it.Part[0].Z - it.Part[^1].Z)).First();
            s.FlatR = Math.Max(0, (longest.Part[0].R + longest.Part[^1].R) / 2);
            s.MixedDiameters = flats.Any(f => Math.Abs(f.Part[0].R - s.FlatR) > Tol);
        }

        // Yay
        int ai = kinds.IndexOf(SegKind.Arc);
        if (ai >= 0 && segs[ai].Seg is DxfArc arc)
        {
            var p = segs[ai].Part;
            double ends = (p[0].R + p[^1].R) / 2;
            s.HasArc = true;
            s.ArcRadius = arc.R;
            s.ArcSweepDeg = Math.Abs(arc.Sweep) * 180 / Math.PI;
            s.ArcMidHigh = p[p.Length / 2].R > ends;
            s.ProfileArc = !IsQuarterCorner(s);
            if (flats.Count == 0) s.FlatR = Math.Max(0, ends);
        }
        if (flats.Count == 0 && !s.HasArc) s.FlatR = s.Inner ? s.RMax : s.RMin;

        // Köşe (pah / radüs)
        int ci = kinds.FindIndex(x => x is SegKind.Slant or SegKind.Arc);
        (double Z, double R) f0, b0;
        if (ci >= 0)
        {
            var c = segs[ci].Part;
            f0 = c[0].Z >= c[^1].Z ? c[0] : c[^1];
            b0 = c[0].Z >= c[^1].Z ? c[^1] : c[0];
            s.CornerIsArc = kinds[ci] == SegKind.Arc;
        }
        else
        {
            f0 = (s.ZFront, s.RMin);
            b0 = (s.ZBack, s.RMax);
        }
        s.CornerDz = f0.Z - b0.Z;
        s.CornerDr = Math.Abs(f0.R - b0.R);
        s.CornerFront = s.Inner ? f0.R > b0.R : f0.R < b0.R;
        s.IsCorner = segs.Count == 1 &&
                     (kinds[0] == SegKind.Slant || (kinds[0] == SegKind.Arc && IsQuarterCorner(s)));

        // Öneri ve yazılar
        string side = s.Inner ? "İç" : "Dış";
        string F(double v) => DxfUi.F(v);

        if (s.AllVertical)
        {
            s.Suggested = s.ZFront > -Tol ? OpTip.AlinTemizleme
                        : Math.Abs(s.ZBack - PartZMin) < Tol ? OpTip.Kesme
                        : OpTip.DisTorna;
            s.Title = segs.Count == 1 ? "Dikey çizgi" : $"{segs.Count} dikey çizgi";
            s.Info = $"Z{F(s.ZFront)} · Ø{F(2 * s.RMin)} … Ø{F(2 * s.RMax)}";
        }
        else if (s.IsCorner)
        {
            s.Suggested = OpTip.KoseIsleme;
            s.Title = (s.CornerIsArc ? $"Radüs R{F(s.ArcRadius)}" : "Pah") +
                      $" · {side} · {(s.CornerFront ? "ön" : "arka")}";
            s.Info = $"{F(s.CornerDz)} × {F(s.CornerDr)} mm" +
                     (s.CornerIsArc ? "" : $" · {F(s.CornerAngle)}°") +
                     $" · Z{F(s.ZFront)} … Z{F(s.ZBack)}";
        }
        else
        {
            s.Suggested = s.Inner ? OpTip.IcTorna : OpTip.DisTorna;
            string what = segs.Count > 1 ? $"{segs.Count} çizgi"
                        : s.HasArc ? $"Yay R{F(s.ArcRadius)}"
                        : kinds[0] == SegKind.Slant ? "Eğik çizgi"
                        : "Yatay çizgi";
            s.Title = $"{what} · {side}";
            s.Info = $"Ø{F(2 * s.FlatR)} · Z{F(s.ZFront)} … Z{F(s.ZBack)} · Boy {F(s.Length)}";
        }

        return s;
    }
}

// ====================================================================
//  İŞLEM KARTI (yuvarlak köşeli, koyu, pastel turuncu)
// ====================================================================
internal sealed class PickCard : Panel
{
    private const int Radius = 14;
    private const double Tol = 0.01;

    private readonly Label lblTitle = new() { AutoSize = true, MaximumSize = new Size(320, 0) };
    private readonly Label lblInfo = new() { AutoSize = true, MaximumSize = new Size(320, 0) };
    private readonly Label lblHint = new() { AutoSize = true, MaximumSize = new Size(320, 0), Visible = false };
    private readonly ComboBox cmbType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 248 };
    private readonly ComboBox cmbTool = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 248 };
    private readonly Button btnAdd = new() { Text = "Ekle", AutoSize = true };
    private readonly Button btnCancel = new() { Text = "Vazgeç", AutoSize = true };
    private readonly TableLayoutPanel table;
    private bool filling;

    public DxfSel? Current { get; private set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<OpTip, string?>? DefaultTool { get; set; }
    public bool IsDropped => cmbType.DroppedDown || cmbTool.DroppedDown;
    public event Action<OpTip, string>? AddClicked;
    public event Action? CancelClicked;

    public PickCard()
    {
        DoubleBuffered = true;
        BackColor = DxfUi.Body;
        ForeColor = DxfUi.Fg;
        Padding = new Padding(14, 10, 14, 12);
        Font = new Font("Segoe UI", 10f);
        Visible = false;

        lblTitle.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        lblTitle.ForeColor = DxfUi.Peach;
        lblInfo.ForeColor = DxfUi.Muted;
        lblHint.Font = new Font("Segoe UI", 9f);
        lblHint.ForeColor = DxfUi.Warn;

        table = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = DxfUi.Body,
            Location = new Point(Padding.Left, Padding.Top)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));

        void Span(Control c, Padding m) { c.Margin = m; table.Controls.Add(c); table.SetColumnSpan(c, 2); }
        void Row(string t, Control c)
        {
            table.Controls.Add(new Label
            {
                Text = t,
                AutoSize = true,
                ForeColor = DxfUi.Muted,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 8, 6, 0)
            });
            c.Margin = new Padding(0, 4, 0, 4);
            table.Controls.Add(c);
        }

        var bar = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Size = new Size(320, 36),
            BackColor = DxfUi.Body
        };
        bar.Controls.Add(btnAdd);
        bar.Controls.Add(btnCancel);

        Span(lblTitle, new Padding(0, 0, 0, 2));
        Span(lblInfo, new Padding(0, 0, 0, 8));
        Row("İşlem", cmbType);
        Row("Takım", cmbTool);
        Span(lblHint, new Padding(0, 6, 0, 0));
        Span(bar, new Padding(0, 8, 0, 0));
        Controls.Add(table);

        DxfUi.StyleField(cmbType);
        DxfUi.StyleField(cmbTool);
        DxfUi.StyleButton(btnAdd, true);
        DxfUi.StyleButton(btnCancel, false);

        foreach (OpTip t in Enum.GetValues<OpTip>())
            cmbType.Items.Add(new DxfItem(t, CamUi.EnumText(t)));

        cmbType.SelectedIndexChanged += (_, _) => { if (!filling) FillTools(); };
        btnAdd.Click += (_, _) => Submit();
        btnCancel.Click += (_, _) => CancelClicked?.Invoke();
        table.SizeChanged += (_, _) => FitToContent();
    }

    public void ShowFor(DxfSel s, Point at)
    {
        Current = s;
        lblTitle.Text = s.Title;
        lblInfo.Text = s.Info;

        filling = true;
        for (int i = 0; i < cmbType.Items.Count; i++)
            if (cmbType.Items[i] is DxfItem { Value: OpTip t } && t == s.Suggested)
                cmbType.SelectedIndex = i;
        filling = false;

        FillTools();
        FitToContent();

        if (Parent is { } host)
        {
            int x = at.X + 18, y = at.Y + 14;
            if (x + Width > host.ClientSize.Width - 8) x = at.X - Width - 18;
            if (y + Height > host.ClientSize.Height - 8) y = host.ClientSize.Height - Height - 8;
            Location = new Point(Math.Max(8, x), Math.Max(8, y));
        }

        Visible = true;
        BringToFront();
    }

    public void Submit()
    {
        if (cmbType.SelectedItem is not DxfItem { Value: OpTip tip }) return;
        string code = cmbTool.SelectedItem is DxfItem { Value: string c } ? c : cmbTool.Text.Trim();
        int sp = code.IndexOf(' ');
        if (sp > 0) code = code[..sp];
        AddClicked?.Invoke(tip, code);
    }

    public void SetHint(string text, bool error)
    {
        lblHint.Text = text;
        lblHint.ForeColor = error ? DxfUi.Error : DxfUi.Warn;
        lblHint.Visible = text.Length > 0;
        FitToContent();
    }

    private void FillTools()
    {
        if (Current is null || cmbType.SelectedItem is not DxfItem { Value: OpTip tip }) return;

        var all = DxfTools.All();
        var types = DxfTools.For(tip, Current.Inner);
        var list = all.Where(t => types.Contains(t.Type)).ToList();
        bool fallback = list.Count == 0 && all.Count > 0;
        if (fallback) list = all;

        string? keep = DefaultTool?.Invoke(tip);

        cmbTool.BeginUpdate();
        cmbTool.Items.Clear();
        cmbTool.DropDownStyle = all.Count == 0 ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList;
        foreach (var t in list.OrderBy(t => t.ToolNumber))
            cmbTool.Items.Add(new DxfItem(t.TCode, $"{t.TCode}   {t.Name}"));
        cmbTool.EndUpdate();

        int idx = -1;
        for (int i = 0; i < cmbTool.Items.Count; i++)
            if (cmbTool.Items[i] is DxfItem { Value: string c } &&
                string.Equals(c, keep, StringComparison.OrdinalIgnoreCase))
                idx = i;
        if (idx < 0 && cmbTool.Items.Count > 0) idx = 0;

        if (idx >= 0) cmbTool.SelectedIndex = idx;
        else cmbTool.Text = keep ?? "";

        string hint = all.Count == 0 ? "Takım listesi okunamadı; T kodunu yazın (örn. T0101)."
                    : fallback ? "Bu işlem tipine uygun takım yok; tüm takımlar listelendi."
                    : HintFor(tip, Current);
        SetHint(hint, false);
    }

    private static string HintFor(OpTip tip, DxfSel s)
    {
        string F(double v) => DxfUi.F(v);
        bool turn = tip is OpTip.DisTorna or OpTip.IcTorna;

        if (turn && s.AllVertical) return "Dikey çizgi tornalanmaz; yatay çizgiyi seçin.";
        if (tip == OpTip.DisTorna && s.Inner) return "Bu çizgi iç profilde görünüyor; İç Tornalama olabilir.";
        if (tip == OpTip.IcTorna && !s.Inner) return "Bu çizgi dış profilde görünüyor; Dış Tornalama olabilir.";
        if (turn && s.MixedDiameters) return $"Farklı çaplar seçili; Ø{F(2 * s.FlatR)} kullanılacak.";
        if (tip == OpTip.KoseIsleme && !s.IsCorner) return "Seçim pah/radüs gibi görünmüyor; ölçüleri panelden kontrol edin.";
        if (tip == OpTip.KoseIsleme && !s.CornerIsArc && Math.Abs(s.CornerAngle - 45) > 1)
            return $"Pah açısı {F(s.CornerAngle)}° olarak eklenecek.";

        if (tip is OpTip.DisKanal or OpTip.IcKanal)
            return "Kanal genişliği/derinliği otomatik girilmez; ekledikten sonra sağ panelden girin.";
        if (tip == OpTip.AlinTemizleme && s.ZFront < -Tol) return "Alın temizleme için Z0'daki ön dikey çizgiyi seçin.";
        if (tip == OpTip.Kesme && !s.AllVertical) return "Kesme için parçanın arka (sol) dikey çizgisini seçin.";
        if (tip is OpTip.DisDisAcma or OpTip.IcDisAcma) return "Hatve ve diş derinliğini panelden kontrol edin.";
        return "";
    }

    private void FitToContent()
    {
        var ps = table.GetPreferredSize(Size.Empty);
        Size = new Size(ps.Width + Padding.Horizontal, ps.Height + Padding.Vertical);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 4 || Height < 4) return;
        using var path = DxfUi.Rounded(new RectangleF(0, 0, Width, Height), Radius);
        Region?.Dispose();
        Region = new Region(path);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Üstte ince pastel turuncu şerit
        using (var accent = new SolidBrush(Color.FromArgb(70, DxfUi.Peach)))
            g.FillRectangle(accent, Radius, 0, Width - 2 * Radius, 3);

        // Bakır kenar çizgisi
        using var border = DxfUi.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius);
        using var pen = new Pen(DxfUi.Copper, 1.2f);
        g.DrawPath(pen, border);
    }
}

