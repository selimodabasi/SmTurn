using System.Drawing.Drawing2D;
using SmTurn.Core.Models;
using SmTurn.UI;

namespace SmTurn;

public partial class frmToolBox
{
    // ───────── Üst bar: ikon + alt çizgi ─────────
    private void Header_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var r = new Rectangle(20, 16, 40, 40);
        using (GraphicsPath gp = Theme.RoundRect(r, 10))
        using (var br = new LinearGradientBrush(r, Theme.AccentHover, Theme.AccentDown, 45f))
            g.FillPath(br, gp);

        // Kesici uç sembolü (eşkenar dörtgen + vida deliği)
        PointF[] insert = { new(40, 24), new(51, 36), new(40, 48), new(29, 36) };
        using (var br = new SolidBrush(Color.FromArgb(235, Color.White)))
            g.FillPolygon(br, insert);
        using (var br = new SolidBrush(Theme.Accent))
            g.FillEllipse(br, 36, 32, 8, 8);

        using var pen = new Pen(Theme.Border);
        g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
    }

    // ───────── Arama kutusu: yuvarlak çerçeve + büyüteç ─────────
    private void SearchBox_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var r = new RectangleF(0.5f, 0.5f, searchBox.Width - 1.5f, searchBox.Height - 1.5f);
        using (GraphicsPath gp = Theme.RoundRect(r, 8))
        using (var br = new SolidBrush(Theme.Canvas))
        using (var pen = new Pen(txtSearch.Focused ? Theme.Accent : Theme.Border, 1.2f))
        {
            g.FillPath(br, gp);
            g.DrawPath(pen, gp);
        }

        using var icon = new Pen(txtSearch.Focused ? Theme.AccentHover : Theme.TextMuted, 1.8f);
        g.DrawEllipse(icon, 12, 11, 12, 12);
        g.DrawLine(icon, 22, 21, 27, 26);
    }

    // ───────── Kategori listesi ─────────
    private void LstCategories_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= lstCategories.Items.Count) return;

        var item = (CategoryItem)lstCategories.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        bool hover = e.Index == hoverCategory;

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bg = new SolidBrush(Theme.Panel))
            g.FillRectangle(bg, e.Bounds);

        var r = new Rectangle(e.Bounds.X, e.Bounds.Y + 2, e.Bounds.Width - 1, e.Bounds.Height - 4);

        if (selected || hover)
        {
            using GraphicsPath gp = Theme.RoundRect(r, 8);
            using var br = new SolidBrush(selected ? Color.FromArgb(0, 90, 158) : Theme.PanelLight);
            g.FillPath(br, gp);
        }

        // Renk noktası
        Color c = item.Type is ToolType t ? Theme.TypeColor(t) : Theme.Accent;
        int cy = r.Y + r.Height / 2;
        using (var br = new SolidBrush(c))
            g.FillEllipse(br, r.X + 12, cy - 5, 10, 10);

        // Takım sayısı rozeti
        int count = item.Type is null ? tools.Count : tools.Count(x => x.Type == item.Type);
        string cnt = count.ToString();
        Size cs = TextRenderer.MeasureText(cnt, Theme.Small);
        var badge = new Rectangle(r.Right - cs.Width - 22, cy - 10, cs.Width + 12, 20);

        using (GraphicsPath gp = Theme.RoundRect(badge, 10))
        using (var br = new SolidBrush(selected ? Color.FromArgb(60, Color.White) : Theme.Background))
            g.FillPath(br, gp);

        TextRenderer.DrawText(g, cnt, Theme.Small, badge,
            count == 0 ? Theme.TextMuted : Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        // Metin
        var textRect = new Rectangle(r.X + 32, r.Y, badge.X - r.X - 36, r.Height);
        TextRenderer.DrawText(g, item.Text, selected ? Theme.Bold : Theme.Normal, textRect,
            selected || hover ? Color.White : Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private void InvalidateCategory(int index)
    {
        if (index >= 0 && index < lstCategories.Items.Count)
            lstCategories.Invalidate(lstCategories.GetItemRectangle(index));
    }

    // ───────── Takım listesi: renk şeridi + tip rozeti ─────────
    private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics is null) return;
        if (grid.Rows[e.RowIndex].Tag is not CuttingTool t) return;

        string col = grid.Columns[e.ColumnIndex].Name;
        Color c = Theme.TypeColor(t.Type);

        if (col == "colStrip")
        {
            e.PaintBackground(e.CellBounds, true);
            using var br = new SolidBrush(c);
            e.Graphics.FillRectangle(br, e.CellBounds.X + 2, e.CellBounds.Y + 7, 4, e.CellBounds.Height - 14);
            e.Handled = true;
        }
        else if (col == "colType")
        {
            e.PaintBackground(e.CellBounds, true);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            string text = t.Type.GetDescription();
            Size sz = TextRenderer.MeasureText(text, Theme.Small);
            var badge = new Rectangle(
                e.CellBounds.X + 8,
                e.CellBounds.Y + (e.CellBounds.Height - 22) / 2,
                Math.Min(sz.Width + 16, e.CellBounds.Width - 16),
                22);

            using (GraphicsPath gp = Theme.RoundRect(badge, 11))
            using (var br = new SolidBrush(Color.FromArgb(45, c)))
                e.Graphics.FillPath(br, gp);

            TextRenderer.DrawText(e.Graphics, text, Theme.Small, badge, c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.Handled = true;
        }
    }

    // ───────── Boş liste durumu ─────────
    private void Grid_Paint(object? sender, PaintEventArgs e)
    {
        if (grid.Rows.Count > 0) return;

        var area = new Rectangle(0, grid.ColumnHeadersHeight, grid.Width, grid.Height - grid.ColumnHeadersHeight);
        bool searching = txtSearch.TextLength > 0;

        var titleRect = new Rectangle(area.X, area.Y + area.Height / 2 - 30, area.Width, 26);
        var hintRect = new Rectangle(area.X, titleRect.Bottom + 4, area.Width, 22);

        TextRenderer.DrawText(e.Graphics,
            searching ? "Aramayla eşleşen takım bulunamadı" : "Bu kategoride takım yok",
            Theme.Title, titleRect, Theme.TextMuted, TextFormatFlags.HorizontalCenter);

        TextRenderer.DrawText(e.Graphics,
            searching ? "Farklı bir arama deneyin veya Esc ile temizleyin" : "+ Yeni Takım (Ctrl+N) ile ekleyebilirsiniz",
            Theme.Normal, hintRect, Color.FromArgb(110, 122, 140), TextFormatFlags.HorizontalCenter);
    }

    // ───────── Menü ikonları için renkli nokta ─────────
    private static Bitmap CreateDot(Color c)
    {
        var bmp = new Bitmap(16, 16);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var br = new SolidBrush(c);
        g.FillEllipse(br, 3, 3, 10, 10);
        return bmp;
    }
}
