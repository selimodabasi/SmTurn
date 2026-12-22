using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmTurn.UI.Controls;

[DesignerCategory("Code")]
public sealed class OperationCallout : Control
{
    public const int HeaderH = 46;
    private const int Radius = 18;

    private readonly Label title;
    private readonly Button close;
    private readonly OperatorPropertyGrid editor;
    private readonly Font titleFont;
    private readonly Font closeFont;

    private Form? dialogHost;
    private bool dragging;
    private Point mouseStart;
    private Point locationStart;

    public PropertyGrid Grid => editor;
    public event EventHandler? CloseRequested;

    public OperationCallout()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw, true);

        BackColor = OperatorPropertyGrid.Body;
        ForeColor = OperatorPropertyGrid.TextHi;

        titleFont = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        closeFont = new Font("Segoe UI", 13f, FontStyle.Bold);

        title = new Label
        {
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = OperatorPropertyGrid.Header,
            ForeColor = OperatorPropertyGrid.Peach,
            Font = titleFont,
            Cursor = Cursors.SizeAll
        };

        close = new Button
        {
            Text = "×",
            AccessibleName = "Pencereyi kapat",
            Font = closeFont,
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            BackColor = OperatorPropertyGrid.Header,
            ForeColor = OperatorPropertyGrid.Peach,
            Cursor = Cursors.Hand,
            TabStop = true,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };

        close.FlatAppearance.BorderSize = 0;
        close.FlatAppearance.MouseOverBackColor = Color.FromArgb(91, 66, 55);
        close.FlatAppearance.MouseDownBackColor = Color.FromArgb(108, 75, 61);
        close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);

        editor = new OperatorPropertyGrid(quickMode: true);

        Controls.Add(title);
        Controls.Add(close);
        Controls.Add(editor);

        title.MouseDown += StartDrag;
        title.MouseMove += MoveDrag;
        title.MouseUp += (_, _) => title.Capture = false;
        title.MouseCaptureChanged += (_, _) => dragging = false;

        Size = new Size(345, 225);
        ArrangeCard();
    }

    public void ShowFor(CamOperation op)
    {
        AttachDialogIfNeeded();

        title.Text = op.Name;
        editor.SelectedObject = op;
        editor.OpenGeometry();
    }

    public void RefreshGrid()
    {
        if (editor.SelectedObject is CamOperation op)
            title.Text = op.Name;

        editor.Refresh();
    }

    private void AttachDialogIfNeeded()
    {
        // Tuval popup'ının ebeveyni picCanvas'tır: bu koşula girmez.
        // Yalnız önceki liste çift tık kodunun açtığı tek-kontrollü
        // FixedDialog üzerinde Windows'un kare başlığını kaldır.
        if (dialogHost is not null ||
            Dock != DockStyle.Fill ||
            Parent is not Form host ||
            host.FormBorderStyle != FormBorderStyle.FixedDialog ||
            host.Controls.Count != 1)
            return;

        dialogHost = host;

        Size previousClient = host.ClientSize;
        host.FormBorderStyle = FormBorderStyle.None;
        host.BackColor = OperatorPropertyGrid.Body;
        host.ClientSize = previousClient;

        host.SizeChanged += DialogSizeChanged;
        RoundDialog();
    }

    private void DialogSizeChanged(object? sender, EventArgs e) => RoundDialog();

    private void RoundDialog()
    {
        if (dialogHost is not { IsDisposed: false } host) return;
        ApplyRoundedRegion(host, LogicalToDeviceUnits(Radius));
    }

    private void StartDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (dialogHost is null && Dock != DockStyle.None) return;

        dragging = true;
        mouseStart = MousePosition;
        locationStart = dialogHost?.Location ?? Location;
        title.Capture = true;
    }

    private void MoveDrag(object? sender, MouseEventArgs e)
    {
        if (!dragging) return;

        Point now = MousePosition;
        int x = locationStart.X + now.X - mouseStart.X;
        int y = locationStart.Y + now.Y - mouseStart.Y;

        if (dialogHost is not null)
        {
            dialogHost.Location = new Point(x, y);
            return;
        }

        if (Parent is null) return;

        Location = new Point(
            Math.Clamp(x, 0, Math.Max(0, Parent.ClientSize.Width - Width)),
            Math.Clamp(y, 0, Math.Max(0, Parent.ClientSize.Height - Height)));
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        ArrangeCard();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ArrangeCard();
        RoundDialog();
    }

    private void ArrangeCard()
    {
        if (title is null || close is null || editor is null ||
            Width < 2 || Height < 2)
            return;

        int h = Math.Min(LogicalToDeviceUnits(HeaderH), Height - 1);
        int left = LogicalToDeviceUnits(17);
        int right = LogicalToDeviceUnits(11);
        int closeWidth = LogicalToDeviceUnits(32);
        int top = LogicalToDeviceUnits(5);
        int gap = LogicalToDeviceUnits(7);

        close.SetBounds(
            Math.Max(0, Width - right - closeWidth),
            top,
            closeWidth,
            Math.Max(1, h - 2 * top));

        title.SetBounds(
            left,
            top,
            Math.Max(1, close.Left - left - gap),
            Math.Max(1, h - 2 * top));

        // Editör başlıktan sonra başlar. Alt köşeler için de pay bırakılır.
        editor.SetBounds(
            gap,
            h + 1,
            Math.Max(1, Width - 2 * gap),
            Math.Max(1, Height - h - LogicalToDeviceUnits(12)));

        ApplyRoundedRegion(this, LogicalToDeviceUnits(Radius));
        Invalidate();
    }

    private static void ApplyRoundedRegion(Control target, int radius)
    {
        int w = target.ClientSize.Width;
        int h = target.ClientSize.Height;
        if (w < 2 || h < 2) return;

        using var path = MakePath(new RectangleF(0, 0, w, h), radius);

        // Region kontrolün mülkiyetine geçer. Burada using ile kapatma.
        target.Region = new Region(path);
    }

    private static GraphicsPath MakePath(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));

        if (d < 2)
        {
            path.AddRectangle(r);
            return path;
        }

        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 3 || Height < 3) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int h = Math.Min(LogicalToDeviceUnits(HeaderH), Height - 1);
        int radius = LogicalToDeviceUnits(Radius);

        using var outer = MakePath(
            new RectangleF(.5f, .5f, Width - 1f, Height - 1f), radius);

        var state = g.Save();
        g.SetClip(outer, CombineMode.Intersect);

        using (var body = new SolidBrush(OperatorPropertyGrid.Body))
            g.FillRectangle(body, ClientRectangle);

        using (var head = new SolidBrush(OperatorPropertyGrid.Header))
            g.FillRectangle(head, 0, 0, Width, h);

        using (var divider = new Pen(Color.FromArgb(105, 81, 66)))
            g.DrawLine(divider, 0, h, Width, h);

        g.Restore(state);

        using var outline = new Pen(OperatorPropertyGrid.Copper);
        g.DrawPath(outline, outer);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && dialogHost is not null)
        {
            dialogHost.SizeChanged -= DialogSizeChanged;
            dialogHost = null;
        }

        base.Dispose(disposing);

        if (disposing)
        {
            titleFont?.Dispose();
            closeFont?.Dispose();
        }
    }
}
