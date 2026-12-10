namespace SmTurn;

/// <summary>Koyu tema menü / araç çubuğu çizici.</summary>
internal sealed class CamDarkRenderer : ToolStripProfessionalRenderer
{
    private static readonly Color TextOn = Color.White;
    private static readonly Color TextOff = Color.FromArgb(120, 128, 140);
    private static readonly Color SepCol = Color.FromArgb(60, 68, 82);

    public CamDarkRenderer() : base(new CamDarkColors()) { RoundedEdges = false; }

    /// <summary>Şeride ve tüm alt menülerine koyu temayı uygular.</summary>
    public void Apply(ToolStrip strip)
    {
        strip.Renderer = this;
        strip.ForeColor = TextOn;
        if (strip is ToolStripDropDown) strip.BackColor = CamDarkColors.DropBack;
        ApplyItems(strip.Items);
    }

    private void ApplyItems(ToolStripItemCollection items)
    {
        foreach (ToolStripItem it in items)
        {
            it.ForeColor = TextOn;
            if (it is ToolStripDropDownItem dd && dd.HasDropDownItems)
            {
                dd.DropDown.Renderer = this;
                dd.DropDown.BackColor = CamDarkColors.DropBack;
                dd.DropDown.ForeColor = TextOn;
                ApplyItems(dd.DropDownItems);
            }
        }
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        Color c = e.ToolStrip switch
        {
            ToolStripDropDown => CamDarkColors.DropBack,
            MenuStrip => CamDarkColors.MenuBack,
            _ => CamDarkColors.Back
        };
        using var b = new SolidBrush(c);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(CamDarkColors.DropBack);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        bool top = !item.IsOnDropDown;

        Color? c = null;
        if (top && item.Pressed) c = CamDarkColors.DropBack;
        else if (item.Selected && item.Enabled) c = CamDarkColors.Hover;
        if (c is null) return;

        var r = top ? new Rectangle(Point.Empty, item.Size)
                    : new Rectangle(3, 1, item.Width - 6, item.Height - 2);
        using var b = new SolidBrush(c.Value);
        e.Graphics.FillRectangle(b, r);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? TextOn : TextOff;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item?.Enabled == false ? TextOff : TextOn;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = new Rectangle(e.ImageRectangle.X - 2, e.ImageRectangle.Y - 2,
                              e.ImageRectangle.Width + 4, e.ImageRectangle.Height + 4);
        using var b = new SolidBrush(CamDarkColors.Press);
        e.Graphics.FillRectangle(b, r);
        TextRenderer.DrawText(e.Graphics, "✓", e.Item.Font, r, TextOn,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var r = e.Item.ContentRectangle;
        using var p = new Pen(SepCol);
        if (e.Vertical)
        {
            int x = r.Left + r.Width / 2;
            e.Graphics.DrawLine(p, x, r.Top + 3, x, r.Bottom - 3);
        }
        else
        {
            int y = r.Top + r.Height / 2;
            e.Graphics.DrawLine(p, r.Left + 28, y, r.Right - 4, y);
        }
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is not ToolStripDropDown) return;
        using var p = new Pen(CamDarkColors.Border);
        var r = e.AffectedBounds;
        e.Graphics.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
    }
}

internal sealed class CamDarkColors : ProfessionalColorTable
{
    public static readonly Color Back = Color.FromArgb(35, 40, 50);
    public static readonly Color MenuBack = Color.FromArgb(30, 35, 45);
    public static readonly Color DropBack = Color.FromArgb(32, 37, 47);
    public static readonly Color Hover = Color.FromArgb(55, 66, 84);
    public static readonly Color Press = Color.FromArgb(0, 122, 204);
    public static readonly Color Border = Color.FromArgb(55, 62, 76);

    public CamDarkColors() { UseSystemColors = false; }

    public override Color MenuStripGradientBegin => MenuBack;
    public override Color MenuStripGradientEnd => MenuBack;
    public override Color MenuBorder => Border;

    public override Color MenuItemSelected => Hover;
    public override Color MenuItemBorder => Hover;
    public override Color MenuItemSelectedGradientBegin => Hover;
    public override Color MenuItemSelectedGradientEnd => Hover;
    public override Color MenuItemPressedGradientBegin => DropBack;
    public override Color MenuItemPressedGradientMiddle => DropBack;
    public override Color MenuItemPressedGradientEnd => DropBack;

    public override Color ToolStripDropDownBackground => DropBack;
    public override Color ImageMarginGradientBegin => DropBack;
    public override Color ImageMarginGradientMiddle => DropBack;
    public override Color ImageMarginGradientEnd => DropBack;

    public override Color ToolStripGradientBegin => Back;
    public override Color ToolStripGradientMiddle => Back;
    public override Color ToolStripGradientEnd => Back;
    public override Color ToolStripBorder => Back;
    public override Color ToolStripContentPanelGradientBegin => Back;
    public override Color ToolStripContentPanelGradientEnd => Back;

    public override Color ButtonSelectedHighlight => Hover;
    public override Color ButtonSelectedHighlightBorder => Hover;
    public override Color ButtonSelectedBorder => Hover;
    public override Color ButtonSelectedGradientBegin => Hover;
    public override Color ButtonSelectedGradientMiddle => Hover;
    public override Color ButtonSelectedGradientEnd => Hover;
    public override Color ButtonPressedHighlight => Press;
    public override Color ButtonPressedHighlightBorder => Press;
    public override Color ButtonPressedBorder => Press;
    public override Color ButtonPressedGradientBegin => Press;
    public override Color ButtonPressedGradientMiddle => Press;
    public override Color ButtonPressedGradientEnd => Press;
    public override Color ButtonCheckedHighlight => Press;
    public override Color ButtonCheckedHighlightBorder => Press;
    public override Color ButtonCheckedGradientBegin => Press;
    public override Color ButtonCheckedGradientMiddle => Press;
    public override Color ButtonCheckedGradientEnd => Press;
    public override Color CheckBackground => Press;
    public override Color CheckSelectedBackground => Press;
    public override Color CheckPressedBackground => Press;

    public override Color SeparatorDark => Border;
    public override Color SeparatorLight => Border;
    public override Color GripDark => Border;
    public override Color GripLight => Back;

    public override Color StatusStripGradientBegin => Back;
    public override Color StatusStripGradientEnd => Back;

    public override Color OverflowButtonGradientBegin => Back;
    public override Color OverflowButtonGradientMiddle => Back;
    public override Color OverflowButtonGradientEnd => Back;
}
