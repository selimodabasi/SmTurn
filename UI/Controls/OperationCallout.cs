using System.ComponentModel;

namespace SmTurn.UI.Controls;

/// <summary>Çift tıkla açılan, operasyon parametrelerini düzenleyen panel.</summary>
[DesignerCategory("Code")]
public sealed class OperationCallout : Control
{
    public const int HeaderH = 34;

    private static readonly Color C_Back = Color.FromArgb(28, 33, 43);
    private static readonly Color C_Head = Color.FromArgb(38, 45, 58);
    private static readonly Color C_Accent = Color.FromArgb(0, 122, 204);
    private static readonly Color C_Line = Color.FromArgb(45, 52, 64);

    private readonly Label lblTitle;
    private readonly Label lblClose;
    private Point dragStart;
    private bool dragging;

    public PropertyGrid Grid { get; }
    public event EventHandler? CloseRequested;

    public OperationCallout()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = C_Back;
        Size = new Size(330, 400);
        Padding = new Padding(2, HeaderH, 2, 2);

        Grid = new PropertyGrid
        {
            Dock = DockStyle.Fill,
            ToolbarVisible = false,
            HelpVisible = false,
            PropertySort = PropertySort.Categorized,
            BackColor = C_Back,
            ViewBackColor = C_Back,
            ViewForeColor = Color.White,
            ForeColor = Color.White,
            LineColor = C_Line,
            CategoryForeColor = Color.DeepSkyBlue,
            CategorySplitterColor = C_Line,
            CommandsBackColor = C_Back,
            HelpBackColor = C_Back,
            HelpForeColor = Color.White,
            DisabledItemForeColor = Color.FromArgb(127, 255, 255, 255)
        };

        lblTitle = new Label
        {
            AutoSize = false,
            Location = new Point(10, 2),
            Size = new Size(Width - 50, HeaderH - 4),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = C_Head,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.SizeAll
        };
        lblTitle.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { dragging = true; dragStart = e.Location; } };
        lblTitle.MouseUp += (_, _) => dragging = false;
        lblTitle.MouseMove += (_, e) =>
        {
            if (!dragging || Parent is null) return;
            int x = Math.Clamp(Left + e.X - dragStart.X, 0, Math.Max(0, Parent.ClientSize.Width - Width));
            int y = Math.Clamp(Top + e.Y - dragStart.Y, 0, Math.Max(0, Parent.ClientSize.Height - HeaderH));
            Location = new Point(x, y);
        };

        lblClose = new Label
        {
            Text = "✕",
            AutoSize = false,
            Size = new Size(28, 24),
            Location = new Point(Width - 34, 5),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            BackColor = C_Head,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10f),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand
        };
        lblClose.MouseEnter += (_, _) => lblClose.BackColor = Color.FromArgb(180, 60, 60);
        lblClose.MouseLeave += (_, _) => lblClose.BackColor = C_Head;
        lblClose.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);

        Controls.Add(Grid);
        Controls.Add(lblTitle);
        Controls.Add(lblClose);
        lblTitle.BringToFront();
        lblClose.BringToFront();
    }

    public void ShowFor(CamOperation op)
    {
        lblTitle.Text = $"✎  {op.Name}";
        Grid.SelectedObject = op;
    }

    public void RefreshGrid()
    {
        if (Grid.SelectedObject is CamOperation op) lblTitle.Text = $"✎  {op.Name}";
        Grid.Refresh();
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(C_Back);
        using (var b = new SolidBrush(C_Head)) g.FillRectangle(b, 0, 0, Width, HeaderH);
        using (var b = new SolidBrush(C_Accent)) g.FillRectangle(b, 0, 0, Width, 2);
        using (var p = new Pen(C_Accent)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }
}
