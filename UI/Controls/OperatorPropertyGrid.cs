using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SmTurn.UI.Controls;

[DesignerCategory("Code")]
public sealed class OperatorPropertyGrid : PropertyGrid
{
    // Sağ panel ve popup aynı paleti kullanır.
    internal static readonly Color Body = Color.FromArgb(30, 34, 41);
    internal static readonly Color Field = Color.FromArgb(36, 41, 49);
    internal static readonly Color Header = Color.FromArgb(61, 49, 46);
    internal static readonly Color Peach = Color.FromArgb(239, 185, 148);
    internal static readonly Color Copper = Color.FromArgb(174, 130, 103);
    internal static readonly Color TextHi = Color.FromArgb(239, 237, 233);
    internal static readonly Color Muted = Color.FromArgb(183, 188, 195);
    internal static readonly Color Line = Color.FromArgb(57, 62, 71);

    private readonly bool quick;
    private readonly Panel surface;
    private readonly PropertyGrid editor;
    private readonly Button[] tabs;
    private readonly Font valueFont;
    private readonly Font tabFont;

    private CamOperation? operation;
    private int page;
    private bool layingOut;

    public OperatorPropertyGrid() : this(false) { }

    internal OperatorPropertyGrid(bool quickMode)
    {
        quick = quickMode;
        valueFont = new Font("Segoe UI", quick ? 11f : 9.5f);
        tabFont = new Font("Segoe UI", quick ? 10f : 9f, FontStyle.Bold);

        // Dış grid stok/proje seçimi için kullanılmaya devam eder.
        ApplyDarkTheme(this);

        // Operasyon seçilince yalnızca ilgili sekmenin alanlarını gösterir.
        editor = new PropertyGrid
        {
            Dock = DockStyle.Fill,
            Font = valueFont,
            AccessibleName = "Operasyon değerleri"
        };
        ApplyDarkTheme(editor);

        // Form1'in mevcut değişiklik olayı korunur:
        // sender = dış grid, SelectedObject = gerçek CamOperation.
        editor.PropertyValueChanged += (_, e) => OnPropertyValueChanged(e);

        string[] names = quick
            ? new[] { "Geometri", "Hız" }
            : new[] { "Geometri", "Hız", "Takım" };

        var strip = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = LogicalToDeviceUnits(quick ? 40 : 34),
            RowCount = 1,
            ColumnCount = names.Length,
            BackColor = Body,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };

        strip.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tabs = new Button[names.Length];

        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            strip.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100f / names.Length));

            var tab = new Button
            {
                Text = names[i],
                AccessibleName = names[i] + " ayarları",
                Dock = DockStyle.Fill,
                Margin = new Padding(1, 1, 2, 4),
                Padding = Padding.Empty,
                Font = tabFont,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand
            };
            tab.FlatAppearance.BorderSize = 0;

            tab.Click += (_, _) =>
            {
                if (page == index) return;
                page = index;
                BindPage();
            };

            tabs[i] = tab;
            strip.Controls.Add(tab, i, 0);
        }

        surface = new Panel
        {
            BackColor = Body,
            Padding = new Padding(quick ? 5 : 3),
            Visible = false
        };

        surface.Controls.Add(editor);
        surface.Controls.Add(strip);
        Controls.Add(surface);

        SelectedObjectsChanged += (_, _) => SyncSelection();
        PaintTabs();
        SyncSelection();
    }

    private static void ApplyDarkTheme(PropertyGrid grid)
    {
        grid.ToolbarVisible = false;
        grid.HelpVisible = false;
        grid.CommandsVisibleIfAvailable = false;
        grid.PropertySort = PropertySort.NoSort;

        grid.BackColor = Body;
        grid.ForeColor = TextHi;
        grid.ViewBackColor = Field;
        grid.ViewForeColor = TextHi;
        grid.ViewBorderColor = Line;
        grid.LineColor = Line;
        grid.CategoryForeColor = Peach;
        grid.CategorySplitterColor = Body;
        grid.DisabledItemForeColor = Muted;

        grid.SelectedItemWithFocusBackColor = Color.FromArgb(88, 65, 53);
        grid.SelectedItemWithFocusForeColor = Color.FromArgb(255, 228, 205);

        grid.HelpBackColor = Body;
        grid.HelpForeColor = TextHi;
        grid.CommandsBackColor = Body;
        grid.CommandsForeColor = TextHi;
    }

    private void PaintTabs()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            bool selected = i == page;
            var b = tabs[i];

            b.BackColor = selected ? Peach : Field;
            b.ForeColor = selected ? Color.FromArgb(45, 35, 29) : Muted;
            b.FlatAppearance.MouseOverBackColor = selected
                ? Color.FromArgb(246, 199, 165)
                : Color.FromArgb(61, 56, 55);
            b.FlatAppearance.MouseDownBackColor = selected
                ? Color.FromArgb(224, 167, 130)
                : Header;
        }
    }

    private void SyncSelection()
    {
        var next = SelectedObject as CamOperation;

        if (!ReferenceEquals(next, operation))
        {
            operation = next;
            page = 0;
            BindPage();
        }

        surface.Visible = operation is not null;

        if (operation is not null)
        {
            surface.Bounds = ClientRectangle;
            surface.BringToFront();
        }
    }

    private void BindPage()
    {
        PaintTabs();
        editor.SelectedObject = operation is null
            ? null
            : new OperationPage(operation, page, quick);
    }

    internal void OpenGeometry()
    {
        page = 0;
        BindPage();
    }

    public override void Refresh()
    {
        base.Refresh();

        // WinForms, taban sınıf kurulurken de Refresh çağırabilir.
        if (surface is null || IsDisposed || Disposing) return;

        SyncSelection();
        if (operation is not null) editor.Refresh();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);

        if (surface is null || operation is null || layingOut) return;

        layingOut = true;
        try
        {
            surface.Bounds = ClientRectangle;
            if (Controls.GetChildIndex(surface) != 0)
                surface.BringToFront();
        }
        finally
        {
            layingOut = false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            valueFont?.Dispose();
            tabFont?.Dispose();
        }
    }

    private sealed class OperationPage : CustomTypeDescriptor
    {
        private readonly CamOperation op;
        private readonly int tab;
        private readonly bool quick;

        public OperationPage(CamOperation op, int tab, bool quick)
        {
            this.op = op;
            this.tab = tab;
            this.quick = quick;
        }

        public override object GetPropertyOwner(PropertyDescriptor? pd) => op;

        public override PropertyDescriptorCollection GetProperties() =>
            GetProperties(null);

        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
        {
            // Önce SmTurn'un operasyona özel görünürlük kuralları.
            var converter = TypeDescriptor.GetConverter(op);
            var source = converter.GetPropertiesSupported()
                ? converter.GetProperties(null, op, attributes)
                : TypeDescriptor.GetProperties(op, attributes);

            var available = source?.Cast<PropertyDescriptor>()
                .Where(p => p.IsBrowsable)
                .ToList() ?? new List<PropertyDescriptor>();

            var result = new List<PropertyDescriptor>();

            void Add(string name, string? label = null)
            {
                var p = available.FirstOrDefault(x => x.Name == name);
                if (p is null || result.Any(x => x.Name == name)) return;

                result.Add(label is null ? p : new CaptionProperty(p, label));
            }

            void Diameter(string label)
            {
                if (available.Any(p => p.Name == "X"))
                    Add("X", label);
                else
                    Add("XAuto", label + " · oto");
            }

            if (tab == 1)
            {
                Add("Speed", "Devir (dev/dk)");

                bool thread = op.Tip is OpTip.DisDisAcma
                    or OpTip.IcDisAcma or OpTip.Kilavuz;

                Add("Feed", thread ? "Hatve (mm)" : "İlerleme F");
                if (!quick) Add("PasoDerinligi", "Paso (mm)");
            }
            else if (tab == 2)
            {
                Add("ToolCode", "Takım");

                // İş mili yönü ve kesme yönü burada tekrar sorulmaz.
            }
            else if (op.IsGroove)
            {
                Add("GrooveCount", "Kanal adedi");

                foreach (var p in available.Where(p =>
                    p.Name.StartsWith("Groove", StringComparison.Ordinal)
                    && p.Name.Contains('_')))
                {
                    Add(p.Name);
                }

                if (!quick) Add("AutoPosition", "Otomatik konum");
            }
            else
            {
                switch (op.Tip)
                {
                    case OpTip.DisTorna:
                    case OpTip.IcTorna:
                        Diameter(op.Tip == OpTip.IcTorna
                            ? "İç çap Ø (mm)" : "Dış çap Ø (mm)");
                        Add("Length", "Genişlik (mm)");
                        Add("ProfileRadius", "Radüs R (mm)");
                        if (!quick)
                        {
                            Add("ProfileType", "Profil");
                            Add("Z", "Başlangıç Z");
                        }
                        break;

                    case OpTip.Kesme:
                        Add("PartWidth", "Parça eni (mm)");
                        Diameter("Kesme çapı Ø");
                        break;

                    case OpTip.AlinTemizleme:
                        Add("FaceAmount", "Alın payı (mm)");
                        Diameter("Bitiş çapı Ø");
                        break;

                    case OpTip.KoseIsleme:
                        Add("CornerType", "İşlem");
                        Add("CornerSize", "Ölçü (mm)");
                        Add("ChamferAngle", "Pah açısı (°)");
                        if (!quick) Add("Corner", "Köşe");
                        break;

                    case OpTip.Delme:
                    case OpTip.Kilavuz:
                        Add("ToolDiameter", "Takım çapı Ø");
                        Add("Length", "Boy (mm)");
                        if (!quick) Add("Z", "Başlangıç Z");
                        break;

                    case OpTip.DisDisAcma:
                    case OpTip.IcDisAcma:
                        Diameter("Çap Ø (mm)");
                        Add("Length", "Diş boyu (mm)");
                        Add("Depth", "Derinlik (mm)");
                        if (!quick) Add("Z", "Başlangıç Z");
                        break;
                }
            }

            return new PropertyDescriptorCollection(result.ToArray(), true);
        }
    }

    // Yalnızca görünen başlığı kısaltır; asıl özellik ve editör korunur.
    private sealed class CaptionProperty : PropertyDescriptor
    {
        private readonly PropertyDescriptor original;
        private readonly string caption;

        public CaptionProperty(PropertyDescriptor original, string caption)
            : base(original)
        {
            this.original = original;
            this.caption = caption;
        }

        public override string DisplayName => caption;
        public override Type ComponentType => original.ComponentType;
        public override Type PropertyType => original.PropertyType;
        public override bool IsReadOnly => original.IsReadOnly;
        public override TypeConverter Converter => original.Converter;

        public override object? GetEditor(Type editorBaseType) =>
            original.GetEditor(editorBaseType);

        public override object? GetValue(object? component) =>
            original.GetValue(component);

        public override void SetValue(object? component, object? value) =>
            original.SetValue(component, value);

        public override bool CanResetValue(object component) =>
            original.CanResetValue(component);

        public override void ResetValue(object component) =>
            original.ResetValue(component);

        public override bool ShouldSerializeValue(object component) =>
            original.ShouldSerializeValue(component);
    }
}
