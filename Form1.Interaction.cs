using System.Diagnostics;
using System.Drawing.Drawing2D;
using SmTurn.UI.Controls;

namespace SmTurn;

/// <summary>Kanal sürükleme, ölçülendirme ve çift tık popup'ı.</summary>
public partial class Form1
{
    private void ShowQuickOperation(CamOperation op)
    {
        var props = System.ComponentModel.TypeDescriptor.GetProperties(op)
            .Cast<System.ComponentModel.PropertyDescriptor>()
            .Where(p => p.IsBrowsable && !p.IsReadOnly)
            .ToArray();

        bool Wanted(System.ComponentModel.PropertyDescriptor p)
        {
            string n = p.Name;
            string d = p.DisplayName.ToLower(
                System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));

            if (n == "X") return !op.IsAxial;
            if (n == "Length") return !op.IsFacePart && !op.IsGroove && !op.IsCorner;
            if (n == "FaceAmount") return op.IsFacing;
            if (n == "PartWidth") return op.IsParting;
            if (n == "CornerSize") return op.IsCorner;
            if (n == "PasoDerinligi" || n == "Feed") return true;
            if (n.Equals("Rpm", StringComparison.OrdinalIgnoreCase) ||
                d.Contains("dev/dk") || d.Contains("devir")) return true;

            // Kanal nesnesinin dinamik özellik adları: Groove0_Width vb.
            if (op.IsGroove && n.StartsWith($"Groove{activeGroove}_",
                                             StringComparison.OrdinalIgnoreCase))
                return d.Contains("geniş") || d.Contains("derin") ||
                       n.EndsWith("_Width") || n.EndsWith("_Depth");

            return false;
        }

        var fields = props.Where(Wanted)
            .Where(p => p.Converter.CanConvertFrom(typeof(string)))
            .ToArray();

        using var dlg = new Form
        {
            Text = "Operasyon • Hızlı düzenleme",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(480, Math.Clamp(150 + 52 * fields.Length, 300, 650)),
            MinimumSize = new Size(430, 320),
            BackColor = Color.FromArgb(23, 30, 39),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11f),
            ShowInTaskbar = false,
            MinimizeBox = false,
            MaximizeBox = false
        };

        var header = new Label
        {
            Dock = DockStyle.Top,
            Height = 58,
            Text = "   " + CamUi.EnumText(op.Tip) + "  /  Kesme ayarları",
            BackColor = Color.FromArgb(31, 70, 93),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var list = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(12),
            GrowStyle = TableLayoutPanelGrowStyle.AddRows
        };
        list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(list);

        var editors = new List<(System.ComponentModel.PropertyDescriptor P, TextBox Box, string Original)>();
        foreach (var p in fields)
        {
            int row = editors.Count;
            list.RowCount = row + 1;
            list.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            list.Controls.Add(new Label
            {
                Text = p.DisplayName,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(199, 214, 226)
            }, 0, row);

            string original = p.Converter.ConvertToString(p.GetValue(op)) ?? "";
            var box = new TextBox
            {
                Text = original,
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 8, 3, 3),
                BackColor = Color.FromArgb(40, 52, 65),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Right
            };
            list.Controls.Add(box, 1, row);
            editors.Add((p, box, original));
        }

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(5)
        };
        var apply = new Button
        {
            Text = "Uygula",
            AutoSize = true,
            BackColor = Color.FromArgb(18, 107, 147),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        var cancel = new Button { Text = "Vazgeç", AutoSize = true, DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(apply);
        buttons.Controls.Add(cancel);
        dlg.Controls.Add(scroll);
        dlg.Controls.Add(buttons);
        dlg.Controls.Add(header);
        dlg.AcceptButton = apply;
        dlg.CancelButton = cancel;

        apply.Click += (_, _) =>
        {
            var edits = new List<(System.ComponentModel.PropertyDescriptor P, object? Old, object? New)>();
            foreach (var (p, box, original) in editors)
            {
                if (box.Text == original) continue;
                try
                {
                    string input = box.Text.Trim();
                    object? value;
                    if (p.PropertyType == typeof(double))
                    {
                        if (!TryParseNum(input, out double v) || !double.IsFinite(v) || v < 0)
                            throw new FormatException("Sıfır veya pozitif bir sayı girin.");
                        value = v;
                    }
                    else value = p.Converter.ConvertFromString(input);
                    edits.Add((p, p.GetValue(op), value));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(dlg, $"{p.DisplayName}: {ex.Message}", "Geçersiz değer");
                    box.Focus(); box.SelectAll();
                    return;
                }
            }

            int written = 0;
            try
            {
                foreach (var edit in edits) { edit.P.SetValue(op, edit.New); written++; }
            }
            catch (Exception ex)
            {
                for (int i = written - 1; i >= 0; i--) edits[i].P.SetValue(op, edits[i].Old);
                MessageBox.Show(dlg, ex.GetBaseException().Message, "Değişiklik uygulanamadı");
                return;
            }
            if (written > 0) AfterDimEdit();
            dlg.DialogResult = DialogResult.OK;
        };

        dlg.ShowDialog(this);
    }

    private enum GrooveDragMode { Move, Left, Right, Depth }

    private readonly record struct GrooveHit(CamOperation Op, int Index, GrooveDragMode Mode);

    private static readonly Color C_Dim = Color.FromArgb(120, 200, 255);
    private static readonly Color C_DimAct = Color.FromArgb(255, 205, 80);
    private static readonly Color C_Lead = Color.FromArgb(0, 150, 255);

    private readonly Font dimFont = new("Segoe UI", 8f);
    private readonly Stopwatch gridSw = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer calloutTimer = new() { Interval = 15 };

    private GrooveHit? grooveDrag;
    private double dragMouseZ0, dragZ0, dragW0, dragMouseR0, dragD0;

    private int activeGroove;

    private OperationCallout? callout;
    private CamOperation? calloutOp;
    private PointF calloutAnchor;   // dünya: (Z, işaretli yarıçap)
    private float calloutProgress;
    private bool calloutClosing;

    // ================================================================
    //  KURULUM  (constructor'da WireEvents'ten SONRA çağrılır)
    // ================================================================
    private void InitInteraction()
    {
        // Eski olayları sarmalayıcılarla değiştir
        picCanvas.MouseDown -= PicCanvas_MouseDown;
        picCanvas.MouseMove -= PicCanvas_MouseMove;
        picCanvas.Paint -= PicCanvas_Paint;
        propertyGrid1.PropertyValueChanged -= PropertyGrid1_PropertyValueChanged;

        picCanvas.MouseDown += Canvas_MouseDown;
        picCanvas.MouseMove += Canvas_MouseMove;
        picCanvas.MouseUp += Canvas_MouseUp;
        picCanvas.Paint += Canvas_Paint;
        picCanvas.MouseDoubleClick += Canvas_MouseDoubleClick;
        picCanvas.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) CloseCallout(); };

        propertyGrid1.Font = new Font("Segoe UI", 13f);
        propertyGrid1.ToolbarVisible = false;
        propertyGrid1.HelpVisible = false;
        propertyGrid1.PropertySort = PropertySort.NoSort;

        propertyGrid1.PropertyValueChanged += Grid_PropertyValueChanged;

        callout = new OperationCallout { Visible = false };
        callout.CloseRequested += (_, _) => CloseCallout();
        callout.Move += (_, _) => picCanvas.Invalidate();
        callout.Grid.PropertyValueChanged += Grid_PropertyValueChanged;
        picCanvas.Controls.Add(callout);

        calloutTimer.Tick += CalloutTimer_Tick;
        FormClosed += (_, _) => { calloutTimer.Dispose(); dimFont.Dispose(); };
    }

    // ================================================================
    //  ÖZELLİK DEĞİŞİMİ (ana grid + popup grid)
    // ================================================================
    private void Grid_PropertyValueChanged(object? s, PropertyValueChangedEventArgs e)
    {
        var obj = (s as PropertyGrid)?.SelectedObject;
        string? prop = e.ChangedItem?.PropertyDescriptor?.Name;

        if (obj is CamOperation op)
        {
            if (prop == nameof(CamOperation.ToolCode) && ToolCatalog.Find(op.ToolCode) is { } t)
                ToolCatalog.ApplyTo(op, t, keepTip: false);

            // "Groove{i}_{alan}" → aktif kanal
            if (prop is not null && prop.StartsWith("Groove") && prop.IndexOf('_') is int us and > 6 &&
                int.TryParse(prop.AsSpan(6, us - 6), out int gi))
                activeGroove = gi;
        }

        Recompute();
        RefreshGrids();

        if (obj is CamStock && (prop == nameof(CamStock.Kind) || !userView))
            FitView();

        MarkDirty();
        UpdateToolPreview();
        UpdateStatus();
        picCanvas.Invalidate();
    }

    private void RefreshGrids()
    {
        propertyGrid1.Refresh();
        if (callout is { Visible: true }) callout.RefreshGrid();
    }

    // ================================================================
    //  FARE
    // ================================================================
    private void Canvas_MouseDown(object? s, MouseEventArgs e)
    {
        if (DimPress(e)) return;
        if (e.Button != MouseButtons.Left) { EndDimEdit(true); PicCanvas_MouseDown(s, e); return; }
        // kaydırma
        picCanvas.Focus();
        if (e.Clicks >= 2) return;   // çift tıkı MouseDoubleClick işler
        if (HitDim(e.Location) is DimHit dh) { BeginDimEdit(dh); return; }
        EndDimEdit(true);
        if (FpMouseDown(e.Location)) return;          // ← YENİ: alın/kesme tutamacı



        if (HitGroove(e.Location) is GrooveHit h)
        {
            if (selectedOperation != h.Op) SelectOperation(h.Op);
            activeGroove = h.Index;
            var g = h.Op.Grooves[h.Index];
            grooveDrag = h;
            dragMouseZ0 = S2W(e.Location).z;
            dragZ0 = g.Z;
            dragW0 = g.Width;

            dragD0 = g.Depth;
            dragMouseR0 = S2W(e.Location).xr;

            picCanvas.Capture = true;
            picCanvas.Invalidate();
            return;
        }

        var op = HitTest(e.Location);
        if (op is null) CloseCallout();
        SelectOperation(op);
    }

    private void Canvas_MouseMove(object? s, MouseEventArgs e)
    {
        if (DimMove(e)) return;
        if (dimBox is null) PicCanvas_MouseMove(s, e);   // düzenleme sırasında odağı çalmasın


        if (grooveDrag is GrooveHit d) { DragGroove(d, e.Location); return; }
        if (panning) return;
        if (FpMouseMove(e.Location)) return;          // ← YENİ

        if (UpdateDimHover(e.Location)) return;


        var c = HitGroove(e.Location)?.Mode switch
        {
            GrooveDragMode.Left or GrooveDragMode.Right => Cursors.SizeWE,
            GrooveDragMode.Depth => Cursors.SizeNS,
            GrooveDragMode.Move => Cursors.SizeAll,
            _ => Cursors.Default
        };

        if (picCanvas.Cursor != c) picCanvas.Cursor = c;
    }

    private void Canvas_MouseUp(object? s, MouseEventArgs e)
    {
        if (DimRelease(e)) return;
        if (grooveDrag is null) return;
        grooveDrag = null;
        picCanvas.Capture = false;
        RefreshGrids();
        picCanvas.Invalidate();
    }

    private void Canvas_MouseDoubleClick(object? s, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (HitDim(e.Location) is not null) return;   // ölçüye çift tık = popup açma


        var hit = HitGroove(e.Location);
        var op = hit?.Op ?? HitTest(e.Location);
        if (op is null) { CloseCallout(); FitView(); return; }

        PointF anchor;
        if (hit is GrooveHit h)
        {
            activeGroove = h.Index;
            var g = h.Op.Grooves[h.Index];
            anchor = new PointF((float)g.Z, (float)(h.Op.Side * (g.X / 2 + g.SurfaceR) / 2));
        }
        else
        {
            var (z, xr) = S2W(e.Location);
            anchor = new PointF((float)z, (float)xr);
        }

        SelectOperation(op);
        ShowCallout(op, anchor);
    }

    // ================================================================
    //  KANAL SÜRÜKLEME
    // ================================================================
    private RectangleF GrooveRect(CamOperation op, GrooveItem g)
    {
        double s = op.Side;
        var r = RectW(g.Left, g.Right, s * g.X / 2, s * g.SurfaceR);
        if (r.Height < 10)
        {
            float c = r.Y + r.Height / 2;
            r = new RectangleF(r.X, c - 5, r.Width, 10);
        }
        return r;
    }

    /// <summary>Kanal dibinin ekran Y konumu.</summary>
    private float DipY(CamOperation op, GrooveItem g) => W2S(0, op.Side * g.X / 2).Y;

    private GrooveHit? HitGroove(Point p)
    {
        var ops = project.Operations.Where(o => o.IsGroove).Reverse().ToList();
        if (selectedOperation is { IsGroove: true } sel) { ops.Remove(sel); ops.Insert(0, sel); }

        const float edge = 5f;
        foreach (var op in ops)
        {
            for (int i = 0; i < op.Grooves.Count; i++)
            {
                var g = op.Grooves[i];
                var r = GrooveRect(op, g);

                float dipY = DipY(op, g);
                float surfY = W2S(0, op.Side * g.SurfaceR).Y;
                float realH = Math.Abs(dipY - surfY);

                // Dipten dışarı bakan yön (ekranda +1 aşağı / -1 yukarı)
                float dirOut = realH > 0.5f ? Math.Sign(dipY - surfY)
                             : (op.IsInner ? -1f : 1f) * Math.Sign(W2S(0, 0).Y - surfY + 1e-3f);
                if (dirOut == 0) dirOut = 1;

                // Sığ kanalda derinlik tutamağı dibin DIŞINA kayar; taşıma alanı korunur
                bool shallow = realH < 12;
                float innerTol = shallow ? 0f : edge;
                float outerTol = shallow ? edge + 4f : edge;

                float outward = (p.Y - dipY) * dirOut;
                bool inX = p.X >= r.Left - 1 && p.X <= r.Right + 1;
                bool onDip = inX && outward >= -innerTol && outward <= outerTol;

                float top = Math.Min(r.Top, dipY - outerTol), bottom = Math.Max(r.Bottom, dipY + outerTol);
                if (p.Y < top - 3 || p.Y > bottom + 3) continue;
                if (p.X < r.Left - edge || p.X > r.Right + edge) continue;

                bool narrow = r.Width < 14;
                float dl = Math.Abs(p.X - r.Left), dr = Math.Abs(p.X - r.Right);
                bool onLeft = dl <= edge && !(narrow && p.X > r.Left);
                bool onRight = dr <= edge && !(narrow && p.X < r.Right);

                // Köşede (kenara 3 px'ten yakınsa) kenar öncelikli
                if (onDip && !(onLeft && dl < 3) && !(onRight && dr < 3))
                    return new GrooveHit(op, i, GrooveDragMode.Depth);
                if (onLeft) return new GrooveHit(op, i, GrooveDragMode.Left);
                if (onRight) return new GrooveHit(op, i, GrooveDragMode.Right);
                if (p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top - 3 && p.Y <= r.Bottom + 3)
                    return new GrooveHit(op, i, GrooveDragMode.Move);
            }
        }
        return null;
    }

    private double SnapStep()
    {
        foreach (var st in new[] { 0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1.0 })
            if (st * viewScale >= 6) return st;
        return 1.0;
    }

    private static double ClampSafe(double v, double lo, double hi) => lo > hi ? v : Math.Clamp(v, lo, hi);

    private void DragGroove(GrooveHit d, Point mouse)
    {
        if (d.Index >= d.Op.Grooves.Count) return;
        var g = d.Op.Grooves[d.Index];

        double snap = (ModifierKeys & Keys.Control) != 0 ? 0 : SnapStep();
        double S(double v) => snap > 0 ? Math.Round(v / snap) * snap : v;

        var (mz, mr) = S2W(mouse);
        double dz = mz - dragMouseZ0;
        double l0 = dragZ0 - dragW0 / 2, r0 = dragZ0 + dragW0 / 2;
        double fl = d.Op.FaceLeft, fr = d.Op.FaceRight;
        const double minW = 0.05;

        double newZ = g.Z, newW = g.Width, newD = g.Depth;
        switch (d.Mode)
        {
            case GrooveDragMode.Move:
                double nl = ClampSafe(S(l0 + dz), fl, fr - dragW0);
                newZ = nl + dragW0 / 2;
                newW = dragW0;
                break;

            case GrooveDragMode.Left:
                double l = ClampSafe(S(l0 + dz), fl, r0 - minW);
                newW = r0 - l;
                newZ = r0 - newW / 2;
                break;

            case GrooveDragMode.Right:
                double r = ClampSafe(S(r0 + dz), l0 + minW, fr);
                newW = r - l0;
                newZ = l0 + newW / 2;
                break;

            case GrooveDragMode.Depth:
                int side = d.Op.Side >= 0 ? 1 : -1;
                double dRad = side * (mr - dragMouseR0);            // + = eksenden uzaklaşma
                var before = process.Before(project.Operations.IndexOf(d.Op));
                double maxD = d.Op.IsInner
                    ? Math.Max(0, before.OuterAt(g.Z) - g.SurfaceR - 0.05)   // dış yüzeyi delmesin
                    : Math.Max(0, g.SurfaceR - 0.05);                        // eksene inmesin
                newD = Math.Clamp(S(d.Op.IsInner ? dragD0 + dRad : dragD0 - dRad), 0, maxD);
                break;
        }

        newZ = Math.Round(newZ, 4);
        newW = Math.Round(newW, 4);
        newD = Math.Round(newD, 4);
        if (newZ == g.Z && newW == g.Width && newD == g.Depth) return;   // değişiklik yok

        g.Z = newZ;
        g.Width = newW;
        if (newD != g.Depth)
        {
            g.Depth = newD;
            // Otomatik Konum kapalıyken de dip çapı izlesin
            g.X = Math.Round(2 * (d.Op.IsInner ? g.SurfaceR + newD : Math.Max(0, g.SurfaceR - newD)), 4);
        }

        Recompute();
        MarkDirty();
        UpdateStatus();
        if (gridSw.ElapsedMilliseconds > 90) { RefreshGrids(); gridSw.Restart(); }
        picCanvas.Invalidate();
    }


    // ================================================================
    //  ÇİZİM
    // ================================================================
    private void Canvas_Paint(object? s, PaintEventArgs e)
    {
        PicCanvas_Paint(s, e);

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        dimHits.Clear();
        if (simIndex < 0) DrawDimensions(g);


        if (calloutOp is not null && !calloutClosing && !project.Operations.Contains(calloutOp))
            BeginInvoke((Action)CloseCallout);

        DrawDragBadge(g);

        DrawCalloutLeader(g);
    }

    private float SX(double z) => W2S(z, 0).X;

    

    

    

    // ================================================================
    //  POPUP (ok + panel)
    // ================================================================
    private void ShowCallout(CamOperation op, PointF anchorWorld)
    {
        if (callout is null) return;

        calloutOp = op;
        calloutAnchor = anchorWorld;
        calloutClosing = false;
        callout.ShowFor(op);

        var a = W2S(anchorWorld.X, anchorWorld.Y);
        int w = callout.Width;
        int h = Math.Clamp(picCanvas.Height - 20, 200, 420);
        callout.Height = h;

        int left = a.X + 80 + w < picCanvas.Width - 10 ? (int)a.X + 80 : (int)a.X - 80 - w;
        left = Math.Clamp(left, 10, Math.Max(10, picCanvas.Width - w - 10));
        int top = Math.Clamp((int)a.Y - h / 2 - 40, 10, Math.Max(10, picCanvas.Height - h - 10));
        callout.Location = new Point(left, top);

        calloutProgress = 0;
        SetCalloutReveal(0);
        callout.Visible = true;
        callout.BringToFront();
        calloutTimer.Start();
        picCanvas.Invalidate();
    }

    private void CloseCallout()
    {
        if (callout is not { Visible: true } || calloutClosing) return;
        calloutClosing = true;
        calloutTimer.Start();
    }

    private void CalloutTimer_Tick(object? s, EventArgs e)
    {
        if (callout is null) return;

        calloutProgress = Math.Clamp(calloutProgress + (calloutClosing ? -0.09f : 0.055f), 0f, 1f);

        if (calloutClosing && calloutProgress <= 0f)
        {
            calloutTimer.Stop();
            callout.Visible = false;
            SetCalloutReveal(1f);
            callout.Grid.SelectedObject = null;
            calloutOp = null;
            calloutClosing = false;
        }
        else
        {
            // Önce ok uzar (0-0.4), sonra panel yukarıdan aşağı açılır (0.35-1)
            SetCalloutReveal(Ease(Math.Clamp((calloutProgress - 0.35f) / 0.65f, 0f, 1f)));
            if (!calloutClosing && calloutProgress >= 1f) calloutTimer.Stop();
        }
        picCanvas.Invalidate();
    }

    private void SetCalloutReveal(float t)
    {
        if (callout is null) return;
        var old = callout.Region;
        callout.Region = t >= 1f ? null
            : new Region(new Rectangle(0, 0, callout.Width, (int)(callout.Height * t)));
        old?.Dispose();
    }
    /// <summary>Sürüklerken imlecin yanında anlık değer.</summary>
    private void DrawDragBadge(Graphics g)
    {
        if (grooveDrag is not GrooveHit d || d.Index >= d.Op.Grooves.Count) return;
        var gr = d.Op.Grooves[d.Index];

        string txt = d.Mode switch
        {
            GrooveDragMode.Depth => $"Derinlik {F(gr.Depth)}  •  Ø{F(gr.X)}",
            GrooveDragMode.Move => $"Z {F(gr.Z)}  •  sağ {F(d.Op.FaceRight - gr.Right)}",
            _ => $"Genişlik {F(gr.Width)}"
        };

        var p = picCanvas.PointToClient(Cursor.Position);
        var sz = TextRenderer.MeasureText(txt, dimFont);
        var r = new Rectangle(p.X + 16, p.Y + 14, sz.Width + 12, sz.Height + 6);
        if (r.Right > picCanvas.Width - 4) r.X = p.X - r.Width - 10;

        using (var b = new SolidBrush(Color.FromArgb(230, 30, 36, 46))) g.FillRectangle(b, r);
        using (var pen = new Pen(C_DimAct)) g.DrawRectangle(pen, r);
        TextRenderer.DrawText(g, txt, dimFont, r, C_DimAct,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static float Ease(float t) => 1 - MathF.Pow(1 - t, 3);

    private void DrawCalloutLeader(Graphics g)
    {
        if (callout is not { Visible: true } || calloutOp is null) return;

        var a = W2S(calloutAnchor.X, calloutAnchor.Y);
        var r = callout.Bounds;
        bool right = r.Left + r.Width / 2f >= a.X;
        var b = new PointF(right ? r.Left : r.Right, r.Top + OperationCallout.HeaderH / 2f);
        var elbow = new PointF(b.X + (right ? -30 : 30), b.Y);
        PointF[] path = [a, elbow, b];

        // Kısmi çizgi (animasyon)
        float t = Ease(Math.Clamp(calloutProgress / 0.4f, 0f, 1f));
        float remain = PolyLength(path) * t;
        var pts = new List<PointF> { a };
        for (int i = 1; i < path.Length && remain > 0; i++)
        {
            float d = Dist(path[i - 1], path[i]);
            if (d >= remain)
            {
                float k = d < 1e-3f ? 1f : remain / d;
                pts.Add(new PointF(path[i - 1].X + (path[i].X - path[i - 1].X) * k,
                                   path[i - 1].Y + (path[i].Y - path[i - 1].Y) * k));
                remain = 0;
            }
            else
            {
                pts.Add(path[i]);
                remain -= d;
            }
        }

        using var pen = new Pen(C_Lead, 1.8f) { LineJoin = LineJoin.Round };
        using var br = new SolidBrush(C_Lead);
        if (pts.Count >= 2) g.DrawLines(pen, pts.ToArray());

        // Operasyon üzerindeki işaret
        float ring = 4 + 5 * t;
        g.FillEllipse(br, a.X - 3.5f, a.Y - 3.5f, 7, 7);
        using (var rp = new Pen(Color.FromArgb((int)(200 * t), C_Lead), 1.5f))
            g.DrawEllipse(rp, a.X - ring, a.Y - ring, 2 * ring, 2 * ring);

        // Ok ucu
        if (pts.Count >= 2)
        {
            var tip = pts[^1];
            var dir = Normalize(new PointF(tip.X - pts[^2].X, tip.Y - pts[^2].Y));
            var n = new PointF(-dir.Y, dir.X);
            var bs = new PointF(tip.X - dir.X * 9, tip.Y - dir.Y * 9);
            g.FillPolygon(br, new[]
            {
                tip,
                new PointF(bs.X + n.X * 4, bs.Y + n.Y * 4),
                new PointF(bs.X - n.X * 4, bs.Y - n.Y * 4)
            });
        }
    }
}
