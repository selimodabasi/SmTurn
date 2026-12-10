using System.ComponentModel;

namespace SmTurn.UI.Controls;

/// <summary>Kolay Mod şeridi: Ölçü sistemi, Boy, Genişlik.</summary>
[DesignerCategory("Code")]
public sealed class RingBar : Panel
{
    private static readonly Color C_Back = Color.FromArgb(30, 35, 45);
    private static readonly Color C_Field = Color.FromArgb(42, 48, 60);
    private static readonly Color C_Accent = Color.FromArgb(0, 122, 204);
    private static readonly Color C_Dim = Color.FromArgb(150, 160, 175);

    private readonly CheckBox chk;
    private readonly ComboBox cmbSys, cmbSize;
    private readonly NumericUpDown numW;
    private readonly Label lblInfo;
    private readonly List<Control> fields = new();
    private RingSystem? filled;
    private bool sync;

    public event EventHandler? ModeChanged;
    public event EventHandler? SystemChanged;
    public event Action<double>? InnerDiaRequested;
    public event Action<double>? WidthRequested;

    public bool EasyMode => chk.Checked;
    public RingSystem SizeSystem => (RingSystem)Math.Max(0, cmbSys.SelectedIndex);

    public RingBar()
    {
        Height = 46;
        BackColor = C_Back;
        Padding = new Padding(10, 7, 10, 5);
        Font = new Font("Segoe UI", 10f);
        DoubleBuffered = true;

        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = C_Back };

        chk = new CheckBox
        {
            Text = "💍  Kolay Mod",
            Appearance = Appearance.Button,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(130, 32),
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.White,
            BackColor = C_Field,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 14, 0)
        };
        chk.FlatAppearance.BorderColor = C_Accent;
        chk.FlatAppearance.CheckedBackColor = C_Accent;
        chk.CheckedChanged += (_, _) =>
        {
            UpdateVisibility();
            if (!sync) ModeChanged?.Invoke(this, EventArgs.Empty);
        };

        cmbSys = Combo(200);
        foreach (var s in Enum.GetValues<RingSystem>()) cmbSys.Items.Add(RingSizes.Name(s));
        cmbSys.SelectedIndexChanged += (_, _) => { if (!sync) SystemChanged?.Invoke(this, EventArgs.Empty); };

        cmbSize = Combo(160);
        cmbSize.SelectedIndexChanged += (_, _) =>
        {
            if (!sync && cmbSize.SelectedItem is RingSize r) InnerDiaRequested?.Invoke(r.InnerDia);
        };

        numW = new NumericUpDown
        {
            DecimalPlaces = 2,
            Increment = 0.1M,
            Minimum = 0.5M,
            Maximum = 50M,
            Width = 80,
            BackColor = C_Field,
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Right,
            Margin = new Padding(0, 3, 4, 0)
        };
        numW.ValueChanged += (_, _) => { if (!sync) WidthRequested?.Invoke((double)numW.Value); };

        lblInfo = new Label { AutoSize = true, ForeColor = C_Dim, Margin = new Padding(18, 7, 0, 0) };

        flow.Controls.Add(chk);
        foreach (var c in new Control[]
                 { Cap("Ölçü sistemi"), cmbSys, Cap("Boy"), cmbSize, Cap("Genişlik"), numW, Cap("mm"), lblInfo })
        {
            flow.Controls.Add(c);
            fields.Add(c);
        }
        Controls.Add(flow);
        UpdateVisibility();
    }

    private static Label Cap(string t) =>
        new() { Text = t, AutoSize = true, ForeColor = C_Dim, Margin = new Padding(10, 7, 4, 0) };

    private static ComboBox Combo(int w) => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        FlatStyle = FlatStyle.Flat,
        Width = w,
        BackColor = C_Field,
        ForeColor = Color.White,
        MaxDropDownItems = 16,
        Margin = new Padding(0, 2, 4, 0)
    };

    private void UpdateVisibility()
    {
        foreach (var f in fields) f.Visible = chk.Checked;
    }

    /// <summary>Form tarafından çağrılır; olay tetiklemez.</summary>
    public void Sync(bool enabled, RingSystem sys, double innerDia, double width)
    {
        sync = true;
        try
        {
            chk.Checked = enabled;
            if (cmbSys.SelectedIndex != (int)sys) cmbSys.SelectedIndex = (int)sys;

            if (filled != sys)
            {
                cmbSize.Items.Clear();
                foreach (var r in RingSizes.List(sys)) cmbSize.Items.Add(r);
                filled = sys;
            }

            if (innerDia > 0)
            {
                var n = RingSizes.Nearest(sys, innerDia);
                int idx = cmbSize.Items.IndexOf(n);
                if (!cmbSize.DroppedDown && cmbSize.SelectedIndex != idx) cmbSize.SelectedIndex = idx;
                cmbSize.Enabled = true;
                bool exact = Math.Abs(n.InnerDia - innerDia) < 0.02;
                lblInfo.Text = $"İç Ø {innerDia:0.00} mm" + (exact ? "" : "  (ara ölçü)");
            }
            else
            {
                cmbSize.SelectedIndex = -1;
                cmbSize.Enabled = false;
                lblInfo.Text = "Parçada iç çap bulunamadı";
            }
            numW.Enabled = width > 0;   // çubuk stokta genişlik kapalı

            if (!numW.Focused && width > 0)
            {
                decimal w = Math.Clamp((decimal)Math.Round(width, 2), numW.Minimum, numW.Maximum);
                if (numW.Value != w) numW.Value = w;
            }
            UpdateVisibility();
        }
        finally { sync = false; }
    }
}
