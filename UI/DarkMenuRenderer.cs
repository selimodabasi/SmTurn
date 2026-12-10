namespace SmTurn.UI;

/// <summary>MenuStrip / ToolStrip / ContextMenuStrip için koyu tema.</summary>
public sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColorTable()) => RoundedEdges = false;

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? Theme.TextMuted
                    : e.Item.Tag as string == "danger" ? Theme.Danger
                    : Theme.TextPrimary;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.TextMuted;
        base.OnRenderArrow(e);
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        private static readonly Color Hover = Color.FromArgb(0, 90, 158);

        public override Color ToolStripDropDownBackground => Theme.Panel;
        public override Color ImageMarginGradientBegin => Theme.Panel;
        public override Color ImageMarginGradientMiddle => Theme.Panel;
        public override Color ImageMarginGradientEnd => Theme.Panel;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Theme.Accent;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Theme.PanelLight;
        public override Color MenuItemPressedGradientMiddle => Theme.PanelLight;
        public override Color MenuItemPressedGradientEnd => Theme.PanelLight;
        public override Color MenuStripGradientBegin => Theme.Panel;
        public override Color MenuStripGradientEnd => Theme.Panel;
        public override Color ToolStripBorder => Theme.Border;
        public override Color ToolStripGradientBegin => Theme.Panel;
        public override Color ToolStripGradientMiddle => Theme.Panel;
        public override Color ToolStripGradientEnd => Theme.Panel;
        public override Color ButtonSelectedHighlight => Hover;
        public override Color ButtonSelectedGradientBegin => Hover;
        public override Color ButtonSelectedGradientMiddle => Hover;
        public override Color ButtonSelectedGradientEnd => Hover;
        public override Color ButtonSelectedBorder => Theme.Accent;
        public override Color ButtonPressedGradientBegin => Theme.AccentDown;
        public override Color ButtonPressedGradientMiddle => Theme.AccentDown;
        public override Color ButtonPressedGradientEnd => Theme.AccentDown;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Panel;
        public override Color StatusStripGradientBegin => Theme.Panel;
        public override Color StatusStripGradientEnd => Theme.Panel;
    }
}
