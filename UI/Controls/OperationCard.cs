using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace SmTurn.UI.Controls;

public class OperationCard : Panel
{
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]

    public string Title { get; set; } = "";
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]

    public bool Selected { get; set; }

    public OperationCard()
    {
        DoubleBuffered = true;
        Width = 220;
        Height = 55;
        Margin = new Padding(5);
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle r =
            new Rectangle(0, 0, Width - 1, Height - 1);

        using GraphicsPath gp = CreateRoundRect(r, 14);

        Color c =
            Selected
            ? Color.FromArgb(220, 0, 122, 204)
            : Color.FromArgb(140, 45, 55, 70);

        using SolidBrush br = new(c);

        e.Graphics.FillPath(br, gp);

        using Pen pen =
            new(Color.FromArgb(80, Color.White));

        e.Graphics.DrawPath(pen, gp);

        using Font f =
            new("Segoe UI", 10, FontStyle.Bold);

        TextRenderer.DrawText(
            e.Graphics,
            Title,
            f,
            new Rectangle(15, 0, Width - 20, Height),
            Color.White,
            TextFormatFlags.VerticalCenter);
    }

    GraphicsPath CreateRoundRect(
        Rectangle r,
        int radius)
    {
        GraphicsPath gp = new();

        gp.AddArc(r.X, r.Y, radius, radius, 180, 90);
        gp.AddArc(r.Right - radius, r.Y, radius, radius, 270, 90);
        gp.AddArc(r.Right - radius, r.Bottom - radius, radius, radius, 0, 90);
        gp.AddArc(r.X, r.Bottom - radius, radius, radius, 90, 90);

        gp.CloseFigure();

        return gp;
    }
}