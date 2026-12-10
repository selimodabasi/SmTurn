using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using SmTurn.Core.Models;

namespace SmTurn.UI;

public enum ButtonKind { Primary, Secondary, Danger, Ghost }

public static class Theme
{
    // Renkler (Form1 ile aynı palet)
    public static readonly Color Background = Color.FromArgb(22, 28, 36);
    public static readonly Color Panel = Color.FromArgb(30, 35, 45);
    public static readonly Color PanelLight = Color.FromArgb(40, 47, 60);
    public static readonly Color Canvas = Color.FromArgb(18, 23, 30);
    public static readonly Color GridRow = Color.FromArgb(24, 30, 39);
    public static readonly Color GridRowAlt = Color.FromArgb(27, 34, 44);
    public static readonly Color Border = Color.FromArgb(52, 60, 74);
    public static readonly Color Accent = Color.FromArgb(0, 122, 204);
    public static readonly Color AccentHover = Color.FromArgb(0, 145, 255);
    public static readonly Color AccentDown = Color.FromArgb(0, 100, 190);
    public static readonly Color TextPrimary = Color.White;
    public static readonly Color TextMuted = Color.FromArgb(160, 172, 190);
    public static readonly Color Danger = Color.FromArgb(220, 70, 70);
    public static readonly Color Warning = Color.FromArgb(255, 170, 60);
    public static readonly Color Success = Color.FromArgb(46, 204, 113);

    // Fontlar
    public static readonly Font Normal = new("Segoe UI", 9F);
    public static readonly Font Small = new("Segoe UI", 8F);
    public static readonly Font Bold = new("Segoe UI", 9F, FontStyle.Bold);
    public static readonly Font Section = new("Segoe UI", 8.5F, FontStyle.Bold);
    public static readonly Font Title = new("Segoe UI", 12F, FontStyle.Bold);
    public static readonly Font Mono = new("Consolas", 9.5F, FontStyle.Bold);
    public static readonly Font MonoLarge = new("Consolas", 12F, FontStyle.Bold);

    public static Color TypeColor(ToolType type) => type switch
    {
        ToolType.ODTurning => Color.FromArgb(0, 150, 255),
        ToolType.IDBoring => Color.FromArgb(160, 100, 255),
        ToolType.Grooving => Color.FromArgb(255, 159, 67),
        ToolType.Parting => Color.FromArgb(235, 87, 87),
        ToolType.Threading => Color.FromArgb(46, 204, 113),
        ToolType.Drilling => Color.FromArgb(241, 196, 15),
        ToolType.Tapping => Color.FromArgb(26, 188, 156),
        _ => Accent
    };

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var gp = new GraphicsPath();
        if (radius <= 0) { gp.AddRectangle(r); return gp; }
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        gp.AddArc(r.X, r.Y, d, d, 180, 90);
        gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    public static Button CreateButton(string text, ButtonKind kind = ButtonKind.Secondary, int width = 110)
    {
        var (back, hover, down) = kind switch
        {
            ButtonKind.Primary => (Accent, AccentHover, AccentDown),
            ButtonKind.Danger => (Color.FromArgb(110, 38, 44), Danger, Color.FromArgb(170, 50, 50)),
            ButtonKind.Ghost => (Panel, PanelLight, Border),
            _ => (PanelLight, Color.FromArgb(54, 63, 80), Border)
        };

        var b = new Button
        {
            Text = text,
            Width = width,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = TextPrimary,
            Font = Bold,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 0),
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = kind == ButtonKind.Ghost ? 1 : 0;
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.MouseOverBackColor = hover;
        b.FlatAppearance.MouseDownBackColor = down;
        return b;
    }

    public static Label CreateSectionLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Top,
        Height = 38,
        Font = Section,
        ForeColor = TextMuted,
        BackColor = Panel,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(14, 0, 0, 0)
    };

    public static void StyleGrid(DataGridView g)
    {
        g.BackgroundColor = Canvas;
        g.BorderStyle = BorderStyle.None;
        g.GridColor = Border;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 38;
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Panel,
            ForeColor = TextMuted,
            SelectionBackColor = Panel,
            SelectionForeColor = TextMuted,
            Font = Section,
            Padding = new Padding(8, 0, 8, 0),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };
        g.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = GridRow,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(0, 90, 158),
            SelectionForeColor = Color.White,
            Font = Normal,
            Padding = new Padding(8, 0, 8, 0)
        };
        g.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = GridRowAlt };
        g.RowHeadersVisible = false;
        g.RowTemplate.Height = 36;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.MultiSelect = false;
        g.ReadOnly = true;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.AllowUserToOrderColumns = true;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.StandardTab = true;

        typeof(DataGridView)
            .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(g, true);
    }

    public static void StylePropertyGrid(PropertyGrid pg)
    {
        pg.Font = Normal;
        pg.BackColor = Panel;
        pg.ViewBackColor = Panel;
        pg.ViewForeColor = TextPrimary;
        pg.ViewBorderColor = Panel;
        pg.LineColor = PanelLight;
        pg.CategoryForeColor = AccentHover;
        pg.CategorySplitterColor = PanelLight;
        pg.HelpBackColor = PanelLight;
        pg.HelpForeColor = TextMuted;
        pg.HelpBorderColor = Panel;
        pg.CommandsBackColor = Panel;
        pg.CommandsForeColor = TextPrimary;
        pg.SelectedItemWithFocusBackColor = Accent;
        pg.SelectedItemWithFocusForeColor = Color.White;
        pg.DisabledItemForeColor = Color.FromArgb(125, 135, 150);
        pg.ToolbarVisible = false;
        pg.HelpVisible = true;
        pg.PropertySort = PropertySort.Categorized;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Windows 10/11'de pencere başlık çubuğunu koyu yapar.</summary>
    public static void ApplyDarkTitleBar(Form form)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return;
        int on = 1;
        if (DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)) != 0)
            DwmSetWindowAttribute(form.Handle, 19, ref on, sizeof(int));
    }
}
