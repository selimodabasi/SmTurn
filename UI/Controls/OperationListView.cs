using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace SmTurn.UI.Controls;

/// <summary>Animasyonlu, sürükle-bırak ile sıralanabilen operasyon listesi.</summary>
[System.ComponentModel.DesignerCategory("Code")]
public sealed class OperationListView : Control
{
    private sealed class Row
    {
        public CamOperation Op = null!;
        public float Y;      // animasyonlu üst konum (içerik koordinatı)
        public float Hover;  // 0..1
        public float Alpha;  // 0..1
    }

    private const int CardH = 58, Gap = 6, Pad = 8, Step = CardH + Gap;

    private static readonly Color C_Back = Color.FromArgb(30, 35, 45);
    private static readonly Color C_Card = Color.FromArgb(40, 46, 58);
    private static readonly Color C_CardHi = Color.FromArgb(54, 62, 78);
    private static readonly Color C_Border = Color.FromArgb(55, 62, 76);
    private static readonly Color C_Accent = Color.FromArgb(0, 122, 204);
    private static readonly Color C_Text = Color.FromArgb(235, 238, 244);
    private static readonly Color C_Dim = Color.FromArgb(140, 150, 165);

    private readonly List<Row> rows = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly Font fTitle = new("Segoe UI", 9.5f, FontStyle.Bold);
    private readonly Font fSub = new("Segoe UI", 8f);
    private readonly Font fIdx = new("Segoe UI", 8f, FontStyle.Bold);

    private CamOperation? selected;
    private Row? hover, pressed, drag, settle;
    private Point pressPt;
    private float dragGrab, dragY, lift, scroll, scrollTarget;
    private int dragFrom, lastMouseY;

    public event EventHandler? SelectionChanged;
    public event Action<int, int>? ItemMoved;

    public OperationListView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = C_Back;
        TabStop = true;
        timer.Tick += (_, _) => Animate();
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CamOperation? SelectedItem
    {
        get => selected;
        set { selected = value; EnsureVisible(value); Invalidate(); }
    }

    public void SetItems(IEnumerable<CamOperation> ops)
    {
        var old = rows.ToDictionary(r => r.Op);
        rows.Clear();
        foreach (var op in ops)
        {
            if (old.TryGetValue(op, out var r)) rows.Add(r);
            else rows.Add(new Row { Op = op, Y = SlotY(rows.Count) + 24, Alpha = 0 });
        }
        drag = null;
        pressed = null;
        if (hover != null && !rows.Contains(hover)) hover = null;
        if (settle != null && !rows.Contains(settle)) settle = null;
        Kick();
    }

    // ================================================================
    //  ANİMASYON
    // ================================================================
    private static float SlotY(int i) => Pad + i * Step;
    private float ContentH => Pad * 2 + rows.Count * Step - Gap;
    private float MaxScroll => Math.Max(0, ContentH - Height);

    private void Kick() { if (!timer.Enabled) timer.Start(); }

    private static bool Approach(ref float v, float target, float k, float eps)
    {
        float d = target - v;
        if (Math.Abs(d) <= eps) { v = target; return false; }
        v += d * k;
        return true;
    }

    private void Animate()
    {
        bool busy = false;
        if (drag != null) { busy = true; DragAutoScroll(); }

        scrollTarget = Math.Clamp(scrollTarget, 0, MaxScroll);
        busy |= Approach(ref scroll, scrollTarget, 0.25f, 0.3f);

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r == drag) r.Y = dragY;
            else busy |= Approach(ref r.Y, SlotY(i), 0.2f, 0.3f);
            busy |= Approach(ref r.Hover, r == hover && drag == null ? 1f : 0f, 0.2f, 0.01f);
            busy |= Approach(ref r.Alpha, 1f, 0.12f, 0.01f);
        }

        busy |= Approach(ref lift, drag != null ? 1f : 0f, 0.2f, 0.01f);
        if (drag == null && lift <= 0) settle = null;

        Invalidate();
        if (!busy) timer.Stop();
    }

    private void DragAutoScroll()
    {
        const float edge = 36;
        float speed = lastMouseY < edge ? -(edge - lastMouseY) * 0.35f
                    : lastMouseY > Height - edge ? (lastMouseY - (Height - edge)) * 0.35f : 0;
        if (speed == 0) return;
        scrollTarget = Math.Clamp(scrollTarget + speed, 0, MaxScroll);
        scroll = scrollTarget;
        UpdateDrag();
    }

    private void UpdateDrag()
    {
        if (drag == null) return;
        dragY = Math.Clamp(lastMouseY + scroll - dragGrab, Pad - CardH * 0.5f, ContentH - CardH * 0.5f);
        int cur = rows.IndexOf(drag);
        int to = Math.Clamp((int)MathF.Round((dragY - Pad) / Step), 0, rows.Count - 1);
        if (to != cur) { rows.RemoveAt(cur); rows.Insert(to, drag); }
        Kick();
    }

    private void EnsureVisible(CamOperation? op)
    {
        int i = rows.FindIndex(r => r.Op == op);
        if (i < 0) return;
        float top = SlotY(i) - Pad, bottom = SlotY(i) + CardH + Pad;
        if (top < scrollTarget) scrollTarget = top;
        else if (bottom > scrollTarget + Height) scrollTarget = bottom - Height;
        Kick();
    }

    // ================================================================
    //  FARE
    // ================================================================
    private Row? RowAt(Point p)
    {
        if (p.X < Pad || p.X > Width - Pad) return null;
        float y = p.Y + scroll;
        for (int i = 0; i < rows.Count; i++)
        {
            float top = SlotY(i);
            if (y >= top && y <= top + CardH) return rows[i];
        }
        return null;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;
        pressed = RowAt(e.Location);
        pressPt = e.Location;
        if (pressed != null && pressed.Op != selected)
        {
            selected = pressed.Op;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        lastMouseY = e.Y;

        if (drag != null) { UpdateDrag(); return; }

        if (pressed != null && e.Button == MouseButtons.Left && Math.Abs(e.Y - pressPt.Y) > 4)
        {
            drag = pressed;
            settle = null;
            dragFrom = rows.IndexOf(drag);
            dragGrab = pressPt.Y + scroll - drag.Y;
            Capture = true;
            Cursor = Cursors.SizeNS;
            UpdateDrag();
            return;
        }

        var h = RowAt(e.Location);
        if (h != hover)
        {
            hover = h;
            Cursor = h != null ? Cursors.Hand : Cursors.Default;
            Kick();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (drag != null)
        {
            int to = rows.IndexOf(drag);
            settle = drag;          // yerine otururken üstte çizilsin
            drag = null;
            Capture = false;
            Cursor = Cursors.Hand;
            if (to != dragFrom) ItemMoved?.Invoke(dragFrom, to);
        }
        pressed = null;
        Kick();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (drag == null) { hover = null; Kick(); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        scrollTarget = Math.Clamp(scrollTarget - e.Delta / 120f * Step, 0, MaxScroll);
        Kick();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Kick(); }

    // ================================================================
    //  ÇİZİM
    // ================================================================
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (rows.Count == 0)
        {
            TextRenderer.DrawText(g, "Henüz operasyon yok\n\"+ Operasyon\" ile ekleyin", fSub,
                ClientRectangle, C_Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }

        for (int i = 0; i < rows.Count; i++)
            if (rows[i] != drag && rows[i] != settle) DrawCard(g, rows[i], i, 0);
        if (settle != null) DrawCard(g, settle, rows.IndexOf(settle), lift);
        if (drag != null) DrawCard(g, drag, rows.IndexOf(drag), lift);

        if (MaxScroll > 0)
        {
            float h = Math.Max(20, Height * Height / ContentH);
            float y = (Height - h) * (scroll / MaxScroll);
            using var b = new SolidBrush(Color.FromArgb(90, C_Dim));
            using var p = RoundRect(new RectangleF(Width - 5, y + 2, 3, h - 4), 1.5f);
            g.FillPath(b, p);
        }
    }

    private void DrawCard(Graphics g, Row r, int index, float l)
    {
        float w = Width - Pad * 2 - (MaxScroll > 0 ? 6 : 0);
        var rect = new RectangleF(Pad, r.Y - scroll, w, CardH);
        if (rect.Bottom < -30 || rect.Top > Height + 30) return;

        int a = (int)(255 * Math.Clamp(r.Alpha, 0, 1));

        // ---- Kaldırma efekti: büyüme + yumuşak gölge ----
        if (l > 0.01f)
        {
            rect.Inflate(4 * l, 2 * l);
            for (int k = 3; k >= 1; k--)
            {
                var sr = rect;
                sr.Offset(0, 6 * l);
                sr.Inflate(k * 2.5f, k * 2.5f);
                using var sp = RoundRect(sr, 8 + k * 2);
                using var sb = new SolidBrush(Color.FromArgb((int)(30 * l), 0, 0, 0));
                g.FillPath(sb, sp);
            }
        }

        bool sel = r.Op == selected;
        Color type = TypeColor(r.Op);
        using var path = RoundRect(rect, 7);

        using (var b = new SolidBrush(Color.FromArgb(a, Lerp(C_Card, C_CardHi, Math.Max(r.Hover, l)))))
            g.FillPath(b, path);

        var st = g.Save();
        g.SetClip(path, CombineMode.Intersect);
        using (var b = new SolidBrush(Color.FromArgb(a, type)))
            g.FillRectangle(b, rect.X, rect.Y, 4, rect.Height);
        g.Restore(st);

        bool hi = sel || l > 0.05f;
        using (var p = new Pen(Color.FromArgb(a, hi ? C_Accent : C_Border), hi ? 1.6f : 1f))
            g.DrawPath(p, path);

        var c = new RectangleF(rect.X + 12, rect.Y + (rect.Height - 24) / 2, 24, 24);
        using (var b = new SolidBrush(Color.FromArgb(a * 70 / 255, type))) g.FillEllipse(b, c);

        using (var tb = new SolidBrush(Color.FromArgb(a, C_Text)))
        using (var db = new SolidBrush(Color.FromArgb(a, C_Dim)))
        using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var trim = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
        {
            g.DrawString((index + 1).ToString(), fIdx, tb, c, center);
            float tx = rect.X + 46, tw = rect.Width - 46 - 26;
            g.DrawString(r.Op.Name, fTitle, tb, new RectangleF(tx, rect.Y + 9, tw, 20), trim);
            string code = string.IsNullOrWhiteSpace(r.Op.ToolCode) ? "T----" : r.Op.ToolCode;
            g.DrawString($"{code}  •  {r.Op.SideText}  •  {r.Op.Spindle}", fSub, db,
                new RectangleF(tx, rect.Y + 31, tw, 18), trim);
        }

        // ---- Tutamak ----
        int ga = (int)(a * (0.35f + 0.65f * Math.Max(r.Hover, l)));
        using (var b = new SolidBrush(Color.FromArgb(ga, C_Dim)))
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 2; col++)
                    g.FillEllipse(b, rect.Right - 18 + col * 5, rect.Y + rect.Height / 2 - 7 + row * 6, 2.6f, 2.6f);
    }

    private static Color TypeColor(CamOperation op) => op.Tip switch
    {
        OpTip.DisTorna => Color.FromArgb(0, 150, 230),
        OpTip.IcTorna => Color.FromArgb(150, 110, 230),
        OpTip.KoseIsleme => Color.FromArgb(40, 190, 170),
        OpTip.DisKanal or OpTip.IcKanal => Color.FromArgb(235, 150, 50),
        OpTip.DisDisAcma or OpTip.IcDisAcma => Color.FromArgb(225, 90, 140),
        _ => Color.FromArgb(150, 158, 172)
    };

    private static Color Lerp(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    private static GraphicsPath RoundRect(RectangleF r, float rad)
    {
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            fTitle.Dispose(); fSub.Dispose(); fIdx.Dispose();
        }
        base.Dispose(disposing);
    }
}
