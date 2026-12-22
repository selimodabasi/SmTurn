using System.Drawing.Drawing2D;
using System.Globalization;

namespace SmTurn;

/// <summary>Bütün operasyonlar için teknik resim ölçüleri ve tıklayarak düzenleme.</summary>
public partial class Form1
{
    // ================================================================
    //  VERİ
    // ================================================================
    private sealed record DimHit(RectangleF Rect, string Title, double Value, Action<double>? Set, string? Note);

    private sealed class DimCtx
    {
        public CamOperation Op = null!;
        public StockModel M = null!;
        public Func<double, float> Y = null!;        // yarıçap → ekran Y
        public Func<double, double> FaceR = null!;   // Z → önceki yüzey yarıçapı
        public double FL, FR, Eps;
        public float Row1, Row2, O;
        public bool Inner;
        public int S;
    }
    private readonly Dictionary<(object Owner, int Slot), PointF> dimOffsets = new();
    private readonly List<(RectangleF Rect, int Slot)> dimLines = new();
    private int dimSlot;
    private int heldSlot = -1;
    private Point dimDown;
    private PointF dimBase;
    private bool movedDim;
    private DimHit? pressedDim;

    private object DimOwner => (object?)selectedOperation ?? project.Stock!;
    private PointF NextDimOffset(out int slot)
    {
        slot = dimSlot++;
        return dimOffsets.TryGetValue((DimOwner, slot), out var d) ? d : PointF.Empty;
    }

    private void RememberLine(PointF a, PointF b, int slot)
    {
        // Yatay/dikey ölçü çizgileri; eğik liderde tüm kutuyu seçilebilir yapma.
        int n = Math.Max(1, (int)Math.Ceiling(
            Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) / 7f));
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n;
            float x = a.X + (b.X - a.X) * t, y = a.Y + (b.Y - a.Y) * t;
            dimLines.Add((new RectangleF(x - 4, y - 4, 8, 8), slot));
        }
    }

    private bool DimPress(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return false;
        for (int i = dimLines.Count - 1; i >= 0; i--)
        {
            if (!dimLines[i].Rect.Contains(e.Location)) continue;
            heldSlot = dimLines[i].Slot;
            dimBase = dimOffsets.GetValueOrDefault((DimOwner, heldSlot));
            dimDown = e.Location;
            pressedDim = HitDim(e.Location);
            movedDim = false;
            picCanvas.Capture = true;
            return true;
        }
        return false;
    }

    private bool DimMove(MouseEventArgs e)
    {
        if (heldSlot < 0) return false;
        int dx = e.X - dimDown.X, dy = e.Y - dimDown.Y;
        if (!movedDim && Math.Abs(dx) < 4 && Math.Abs(dy) < 4) return true;
        movedDim = true;
        dimOffsets[(DimOwner, heldSlot)] = new PointF(dimBase.X + dx, dimBase.Y + dy);
        picCanvas.Cursor = Cursors.SizeAll;
        picCanvas.Invalidate();
        return true;
    }

    private bool DimRelease(MouseEventArgs e)
    {
        if (heldSlot < 0 || e.Button != MouseButtons.Left) return false;
        var hit = pressedDim;
        bool click = !movedDim;
        heldSlot = -1;
        pressedDim = null;
        picCanvas.Capture = false;
        picCanvas.Cursor = Cursors.Default;
        if (click && hit != null) BeginDimEdit(hit);
        return true;
    }


    private readonly List<DimHit> dimHits = new();
    private Point dimMouse = new(-10000, -10000);
    private readonly ToolTip dimTip = new() { IsBalloon = false, InitialDelay = 0 };
    private readonly Font dimEditFont = new("Segoe UI", 10f, FontStyle.Bold);

    private Panel? dimEditor;
    private TextBox? dimBox;
    private DimHit? dimEditing;

    private static double Rd4(double v) => Math.Round(v, 4);

    // ================================================================
    //  KURULUM  (constructor'da InitEasyMode'dan SONRA)
    // ================================================================
    private void InitDimensions()
    {
        picCanvas.MouseWheel += (_, _) => EndDimEdit(true);
        picCanvas.SizeChanged += (_, _) => EndDimEdit(true);
        picCanvas.MouseLeave += (_, _) => { dimMouse = new Point(-10000, -10000); picCanvas.Invalidate(); };
        FormClosed += (_, _) => { dimTip.Dispose(); dimEditFont.Dispose(); };
    }

    // ================================================================
    //  ANA ÇİZİM
    // ================================================================
    private void DrawDimensions(Graphics g)
    {
        dimHits.Clear();
        dimLines.Clear();
        dimSlot = 0;

        var op = selectedOperation;

        if (op is null) { DrawStockDimensions(g); return; }
        if (!project.Operations.Contains(op)) return;

        if (op.IsFacePart) { DrawFacePartDims(g, op); return; }
        if (op.IsGroove) { DrawGrooveDimensions(g, op); return; }

        var c = MakeCtx(op);
        if (op.IsTurning) DrawTurningDims(g, c, op);
        else if (op.IsCorner) DrawCornerDims(g, c, op);
        else if (op.IsThread) DrawThreadDims(g, c, op);
        else if (op.IsAxial) DrawAxialDims(g, c, op);

        Hint(g, "Ölçü değerine tıkla = değiştir  •  eksi yüz mesafesi = taşma  •  çift tık = bütün parametreler");
    }


    private DimCtx MakeCtx(CamOperation op, double extraInnerR = double.MaxValue)
    {
        var m = process.Before(project.Operations.IndexOf(op));
        int s = op.Side >= 0 ? 1 : -1;
        bool inner = op.IsInner || op.IsAxial;

        var c = new DimCtx
        {
            Op = op,
            M = m,
            S = s,
            Inner = inner,
            FL = op.FaceLeft,
            FR = op.FaceRight,
            Eps = m.Step
        };
        c.Y = r => W2S(0, s * r).Y;
        c.FaceR = z =>
        {
            double lo = m.ZMin + m.Step / 2, hi = m.ZMax - m.Step / 2;
            double zz = lo < hi ? Math.Clamp(z, lo, hi) : z;
            return inner ? m.InnerAt(zz) : m.OuterAt(zz);
        };

        float yRef, o;
        if (inner)
        {
            double refR = Math.Min(extraInnerR, Math.Min(c.FaceR(c.FL + c.Eps), c.FaceR(c.FR - c.Eps)));
            yRef = c.Y(refR);
            o = s;                                                            // eksene doğru
            if (Math.Abs(c.Y(0) - yRef) < 60) { yRef = c.Y(m.Outer.Max()); o = -s; }   // yer yoksa dışarı
        }
        else
        {
            yRef = c.Y(m.Outer.Max());
            o = -s;
        }
        c.O = o;
        c.Row1 = yRef + o * 26;
        c.Row2 = yRef + o * 50;
        return c;
    }

    private float ColX(DimCtx c, int k) => SX(c.FR) + 26 + k * 80;

    /// <summary>Malzemenin olmadığı taraf (ekranda dikey birim vektör).</summary>
    private static PointF FreeDir(DimCtx c)
    {
        float away = Math.Sign(c.Y(1) - c.Y(0));
        if (away == 0) away = -1;
        return new PointF(0, c.Inner ? -away : away);
    }

    // ================================================================
    //  ZİNCİR ÖLÇÜ: sol yüz → işlem → sağ yüz
    //  Yüz mesafesi işaretli: + = yüzün içinde, − = yüzden taşma.
    //  Bir yüz mesafesi değişince DİĞER UÇ SABİT kalır, boy değişir.
    // ================================================================
    private void DrawChain(Graphics g, DimCtx c, CamOperation op, double zL, double zR,
                           float yL, float yR, string title, Action<double> setLen)
    {
        float yfl = c.Y(c.FaceR(c.FL + c.Eps)), yfr = c.Y(c.FaceR(c.FR - c.Eps));
        double gl = zL - c.FL;          // + içeride, − sol yüzden taşıyor
        double gr = c.FR - zR;          // + içeride, − sağ yüzden taşıyor
        bool always = op.IsTurning;     // tornalamada taşma ayarı için ölçü her zaman görünür

        if (always || gl > 0.01)
            AddHit(g, DrawDim(g, SX(c.FL), SX(zL), c.Row1, yfl, yL, c.O, F(gl), C_Dim),
                   "Sol yüze mesafe (− = taşma)", gl, v => SetSpan(op, c.FL + v, zR));   // sağ uç sabit

        AddHit(g, DrawDim(g, SX(zL), SX(zR), c.Row1, yL, yR, c.O, F(zR - zL), C_DimAct),
               title, zR - zL, setLen);

        if (always || gr > 0.01)
            AddHit(g, DrawDim(g, SX(zR), SX(c.FR), c.Row1, yR, yfr, c.O, F(gr), C_Dim),
                   "Sağ yüze mesafe (− = taşma)", gr, v => SetSpan(op, zL, c.FR - v));   // sol uç sabit
    }

    /// <summary>
    /// İşlemi [zL, zR] aralığına oturtur: Length = zR − zL, sonra Z'yi
    /// sol uç zL'ye gelecek kadar kaydırır. Z−/Z+ yönünden bağımsız çalışır.
    /// </summary>
    private static void SetSpan(CamOperation op, double zL, double zR)
    {
        if (zR - zL < 0.01)
        {
            System.Media.SystemSounds.Beep.Play();   // uçlar çakışıyor/ters: değişiklik yok
            return;
        }
        op.Length = Rd4(zR - zL);
        double curL = Math.Min(op.Z, op.ZEnd);       // yeni boyla mevcut sol uç
        op.Z = Rd4(op.Z + (zL - curL));
    }

    // ================================================================
    //  TORNALAMA
    // ================================================================
    private void DrawTurningDims(Graphics g, DimCtx c, CamOperation op)
    {
        double r = op.X / 2;
        double zL = Math.Min(op.Z, op.ZEnd), zR = Math.Max(op.Z, op.ZEnd);
        var arc = op.TurnArc();
        float yEdge = c.Y(arc is ArcInfo a0 ? a0.R1 : r);

        DrawChain(g, c, op, zL, zR, yEdge, yEdge, "Boy", v => op.Length = Rd4(Math.Max(0.01, v)));

        double zx = arc is ArcInfo a1 ? a1.ZMid : (zL + zR) / 2;
        var rd = DrawDimV(g, ColX(c, 0), c.Y(-r), c.Y(r), "Ø" + F(op.X), C_DimAct, SX(zx));
        AddHit(g, rd, arc is null ? "Çap (Ø)" : "Tepe çapı (Ø)", op.X, v => op.X = Rd4(Math.Max(0, v)));

        if (arc is ArcInfo a)
        {
            var tip = W2S(a.ZMid, c.S * a.RMid);
            var cen = W2S(a.Zc, c.S * a.Rc);
            var dir = DimUnit(new PointF(tip.X - cen.X, tip.Y - cen.Y));
            var free = FreeDir(c);
            if (dir.X * free.X + dir.Y * free.Y < 0) dir = new PointF(-dir.X, -dir.Y);

            var rr = DrawLeader(g, tip, dir, "R" + F(a.Radius), C_DimAct);
            AddHit(g, rr, "Profil Radüsü (R)", a.Radius, v => op.ProfileRadius = Rd4(Math.Max(0, v)));
        }
    }

    // ================================================================
    //  PAH / RADÜS
    // ================================================================
    private void DrawCornerDims(Graphics g, DimCtx c, CamOperation op)
    {
        var specs = op.CornerSpecs();
        bool auto = op.AutoPosition && op.HasAuto;

        for (int i = 0; i < specs.Count; i++)
        {
            var cs = specs[i];
            double zm, rm;
            if (op.CornerArcOf(cs) is ArcInfo a) { zm = a.ZMid; rm = a.RMid; }
            else
            {
                var p = op.CornerPath(cs);
                zm = (p[0].Z + p[^1].Z) / 2;
                rm = (p[0].R + p[^1].R) / 2;
            }

            var tip = W2S(zm, c.S * rm);
            var q = W2S(zm - cs.ZDir, c.S * (rm - cs.RDir));             // malzemeden dışarı
            var dir = DimUnit(new PointF(q.X - tip.X, q.Y - tip.Y));
            var col = i == 0 ? C_DimAct : C_Dim;

            if (op.CornerType == KoseTipi.Radus)
            {
                var r1 = DrawLeader(g, tip, dir, "R" + F(op.CornerSize), col);
                AddHit(g, r1, "Radüs (R)", op.CornerSize, v => op.CornerSize = Rd4(Math.Max(0, v)));
            }
            else
            {
                var r1 = DrawLeader(g, tip, dir, F(op.CornerSize) + " ×", col);
                AddHit(g, r1, "Pah ölçüsü", op.CornerSize, v => op.CornerSize = Rd4(Math.Max(0, v)));
                var r2 = DrawTag(g, new PointF(r1.X, r1.Bottom + 1), F(op.ChamferAngle) + "°", col);
                AddHit(g, r2, "Pah açısı (°)", op.ChamferAngle, v => op.ChamferAngle = Rd4(Math.Clamp(v, 1, 89)));
            }
        }

        // Ayna mesafesi
        bool hasMirror = specs.Count == 2;
        if (hasMirror)
        {
            var (s0, s1) = (specs[0], specs[1]);
            float x0 = SX(s0.Z), x1 = SX(s1.Z);
            var rm = DrawDim(g, Math.Min(x0, x1), Math.Max(x0, x1), c.Row1,
                             c.Y(x0 < x1 ? s0.Rc : s1.Rc), c.Y(x0 < x1 ? s1.Rc : s0.Rc),
                             c.O, F(op.MirrorDistance), C_DimAct);
            AddHit(g, rm, "Ayna mesafesi", op.MirrorDistance, v => op.MirrorDistance = Rd4(Math.Max(0.01, v)));
        }

        // Köşe yüzde değilse sağ yüze mesafe
        double dR = c.FR - op.Z, dL = op.Z - c.FL;
        if (dR > 0.01 && dL > 0.01)
        {
            float yr = c.Y(op.X / 2);
            var rz = DrawDim(g, SX(op.Z), SX(c.FR), hasMirror ? c.Row2 : c.Row1,
                             yr, c.Y(c.FaceR(c.FR - c.Eps)), c.O, F(dR), C_Dim);
            AddHit(g, rz, "Sağ yüze mesafe", dR, v => op.Z = Rd4(c.FR - v));
        }

        var rd = DrawDimV(g, ColX(c, 0), c.Y(0), c.Y(op.X / 2), "Ø" + F(op.X), C_Dim, SX(op.Z));
        AddHit(g, rd, "Köşe çapı (Ø)", op.X, auto ? null : v => op.X = Rd4(Math.Max(0, v)),
               auto ? "Otomatik Konum açık: çap kalan malzemeden hesaplanır." : null);
    }

    // ================================================================
    //  DİŞ
    // ================================================================
    private void DrawThreadDims(Graphics g, DimCtx c, CamOperation op)
    {
        double r = op.X / 2;
        double zL = Math.Min(op.Z, op.ZEnd), zR = Math.Max(op.Z, op.ZEnd);
        float yr = c.Y(r);
        bool auto = op.AutoPosition && op.HasAuto;

        DrawChain(g, c, op, zL, zR, yr, yr, "Diş boyu", v => op.Length = Rd4(Math.Max(0.01, v)));

        var rd = DrawDimV(g, ColX(c, 0), c.Y(-r), yr, "Ø" + F(op.X), C_DimAct, SX(zR));
        AddHit(g, rd, "Diş çapı (Ø)", op.X, auto ? null : v => op.X = Rd4(Math.Max(0, v)),
               auto ? "Otomatik Konum açık: çap kalan malzemeden hesaplanır." : null);

        DrawPitch(g, c, op, (zL + zR) / 2, r);
    }

    private void DrawPitch(Graphics g, DimCtx c, CamOperation op, double z, double r)
    {
        var free = FreeDir(c);
        var tip = W2S(z, c.S * r);
        var rp = DrawLeader(g, tip, DimUnit(new PointF(0.6f, free.Y)), "P" + F(op.Feed), C_DimAct);
        AddHit(g, rp, "Hatve (P)", op.Feed, v => op.Feed = Rd4(Math.Max(0.01, v)));
    }

    // ================================================================
    //  DELME / KILAVUZ
    // ================================================================
    private void DrawAxialDims(Graphics g, DimCtx c, CamOperation op)
    {
        double r = op.X / 2;
        double zL = Math.Min(op.Z, op.ZEnd), zR = Math.Max(op.Z, op.ZEnd);
        float yr = c.Y(r);

        DrawChain(g, c, op, zL, zR, yr, yr, "Delik derinliği", v => op.Length = Rd4(Math.Max(0.01, v)));

        var rd = DrawDimV(g, ColX(c, 0), c.Y(-r), yr, "Ø" + F(op.X), C_Dim, SX(zR));
        AddHit(g, rd, "Delik çapı", op.X, null,
               "Delik çapı seçili takımın çapıdır. Değiştirmek için başka bir takım seçin.");

        if (op.Tip == OpTip.Kilavuz) DrawPitch(g, c, op, (zL + zR) / 2, r);
    }

    // ================================================================
    //  HAM MALZEME (hiçbir işlem seçili değilken)
    // ================================================================
    private void DrawStockDimensions(Graphics g)
    {
        var st = project.Stock;
        if (st is null || st.Len <= 0) return;

        float Y(double r) => W2S(0, r).Y;
        float yTop = Y(st.OD / 2), xR = SX(0);

        var rw = DrawDim(g, SX(-st.Len), xR, yTop - 26, yTop, yTop, -1, F(st.Len), C_Dim);
        AddHit(g, rw, st.IsRing ? "Genişlik" : "Boy", st.Len, v =>
        {
            v = Math.Max(0.1, v);
            if (!st.IsRing) st.Length = Rd4(v);
            else if (project.Ring?.Enabled == true) RingResizer.ApplyWidth(project, v);
            else st.RingWidth = Rd4(v);
        });

        var ro = DrawDimV(g, xR + 26, Y(0), yTop, "Ø" + F(st.OD), C_Dim, xR);
        AddHit(g, ro, "Dış çap (Ø)", st.OD, v =>
        {
            v = Rd4(Math.Max(0.1, v));
            if (st.IsRing) st.RingOuter = v; else st.Diameter = v;
        });

        if (st.ID > 0)
        {
            var ri = DrawDimV(g, xR + 106, Y(0), Y(st.ID / 2), "Ø" + F(st.ID), C_Dim, xR);
            AddHit(g, ri, "İç çap (Ø)", st.ID, v =>
            {
                v = Rd4(Math.Max(0, v));
                if (st.IsRing) st.RingInner = v; else st.Bore = v;
            });
        }

        Hint(g, "Ham malzeme ölçüleri  •  değere tıkla = değiştir");
    }

    // ================================================================
    //  KANAL (önceki sürümün tıklanabilir hâli)
    // ================================================================
    private void DrawGrooveDimensions(Graphics g, CamOperation op)
    {
        var list = op.Grooves;
        if (list.Count == 0) return;
        activeGroove = Math.Clamp(activeGroove, 0, list.Count - 1);
        var act = list[activeGroove];

        var c = MakeCtx(op, list.Min(x => x.SurfaceR));
        double fl = c.FL, fr = c.FR, eps = c.Eps;
        bool inner = op.IsInner;

        // ---- Çerçeveler ve tutamaklar ----
        using (var pen = new Pen(Color.FromArgb(150, C_Dim), 1f) { DashStyle = DashStyle.Dash })
        using (var penA = new Pen(C_DimAct, 1.6f))
        using (var grip = new SolidBrush(C_DimAct))
        {
            for (int i = 0; i < list.Count; i++)
            {
                var r = GrooveRect(op, list[i]);
                if (i != activeGroove) { g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height); continue; }
                g.DrawRectangle(penA, r.X, r.Y, r.Width, r.Height);
                foreach (float x in new[] { r.Left, r.Right })
                    g.FillRectangle(grip, x - 2, r.Y + r.Height / 2 - 7, 4, 14);
                float dy = DipY(op, list[i]), cx = r.Left + r.Width / 2;
                g.FillRectangle(grip, cx - 7, dy - 2, 14, 4);
            }
        }

        // ---- 1. satır: zincir ölçü ----
        bool single = list.Count == 1;
        var sorted = list.Select((x, i) => (x, i)).OrderBy(t => t.x.Z).ToList();
        double prevZ = fl;
        float prevY = c.Y(c.FaceR(fl + eps));

        foreach (var (gr, i) in sorted)
        {
            float ys = c.Y(gr.SurfaceR);
            double p0 = prevZ, gap = gr.Left - prevZ;
            bool first = Math.Abs(p0 - fl) < 1e-9;

            AddHit(g, DrawDim(g, SX(p0), SX(gr.Left), c.Row1, prevY, ys, c.O, F(gap), single ? C_DimAct : C_Dim),
                   first ? "Sol yüze mesafe" : "Kanallar arası boşluk", gap,
                   v => gr.Z = Rd4(p0 + v + gr.Width / 2));

            AddHit(g, DrawDim(g, SX(gr.Left), SX(gr.Right), c.Row1, ys, ys, c.O, F(gr.Width),
                              i == activeGroove ? C_DimAct : C_Dim),
                   $"Kanal {i + 1:00} genişliği", gr.Width, v => gr.Width = Rd4(Math.Max(0.1, v)));

            prevZ = gr.Right;
            prevY = ys;
        }

        var last = sorted[^1].x;
        double lg = fr - prevZ;
        AddHit(g, DrawDim(g, SX(prevZ), SX(fr), c.Row1, prevY, c.Y(c.FaceR(fr - eps)), c.O, F(lg),
                          single ? C_DimAct : C_Dim),
               "Sağ yüze mesafe", lg, v => last.Z = Rd4(fr - v - last.Width / 2));

        // ---- 2. satır: aktif kanalın yüzlere mesafesi ----
        if (!single)
        {
            float ya = c.Y(act.SurfaceR);
            double dl = act.Left - fl, dr = fr - act.Right;
            AddHit(g, DrawDim(g, SX(fl), SX(act.Left), c.Row2, c.Y(c.FaceR(fl + eps)), ya, c.O, F(dl), C_DimAct),
                   "Sol yüze mesafe", dl, v => act.Z = Rd4(fl + v + act.Width / 2));
            AddHit(g, DrawDim(g, SX(act.Right), SX(fr), c.Row2, ya, c.Y(c.FaceR(fr - eps)), c.O, F(dr), C_DimAct),
                   "Sağ yüze mesafe", dr, v => act.Z = Rd4(fr - v - act.Width / 2));
        }

        // ---- Derinlik ve dip çapı ----
        float xr = SX(act.Right);
        var rd = DrawDimV(g, xr + 16, c.Y(act.SurfaceR), c.Y(act.X / 2), "D" + F(act.Depth), C_DimAct, xr);
        AddHit(g, rd, "Kanal derinliği", act.Depth, v => SetGrooveDepth(op, act, v));

        var rx = DrawTag(g, new PointF(rd.X, rd.Bottom + 1), "Ø" + F(act.X), C_DimAct);
        AddHit(g, rx, "Dip çapı (Ø)", act.X,
               v => SetGrooveDepth(op, act, inner ? v / 2 - act.SurfaceR : act.SurfaceR - v / 2));

        Hint(g, "Kanal: içi = taşı  •  kenar = genişlik  •  dip = derinlik  •  ölçüye tıkla = değiştir  •  çift tık = düzenle");
    }

    private static void SetGrooveDepth(CamOperation op, GrooveItem g, double d)
    {
        d = Math.Max(0, d);
        g.Depth = Rd4(d);
        g.X = Rd4(2 * (op.IsInner ? g.SurfaceR + d : Math.Max(0, g.SurfaceR - d)));
    }

    // ================================================================
    //  TIKLANABİLİR BÖLGE
    // ================================================================
    private void AddHit(Graphics g, RectangleF r, string title, double value,
                        Action<double>? set, string? note = null)
    {
        dimHits.Add(new DimHit(r, title, value, set, note));
        if (set is null) return;

        if (RectangleF.Inflate(r, 2, 2).Contains(dimMouse))
        {
            using var b = new SolidBrush(Color.FromArgb(55, C_DimAct));
            using var p = new Pen(C_DimAct);
            g.FillRectangle(b, r);
            g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
        }
        else
        {
            using var p = new Pen(Color.FromArgb(120, C_Dim)) { DashStyle = DashStyle.Dot };
            g.DrawLine(p, r.Left + 2, r.Bottom - 1, r.Right - 2, r.Bottom - 1);
        }
    }

    private DimHit? HitDim(Point p)
    {
        for (int i = dimHits.Count - 1; i >= 0; i--)
        {
            var h = dimHits[i];
            if ((h.Set is not null || h.Note is not null) && RectangleF.Inflate(h.Rect, 2, 2).Contains(p))
                return h;
        }
        return null;
    }

    /// <summary>Fare bir ölçü etiketinin üzerindeyse imleci ayarlar ve true döner.</summary>
    private bool UpdateDimHover(Point p)
    {
        var old = dimMouse;
        dimMouse = p;
        bool was = dimHits.Any(h => h.Set is not null && RectangleF.Inflate(h.Rect, 2, 2).Contains(old));
        var hit = HitDim(p);
        if (was || hit is { Set: not null }) picCanvas.Invalidate();
        if (hit is null) return false;

        var cur = hit.Set is null ? Cursors.Help : Cursors.Hand;
        if (picCanvas.Cursor != cur) picCanvas.Cursor = cur;
        return true;
    }

    // ================================================================
    //  DÜZENLEME KUTUSU
    // ================================================================
    private void BeginDimEdit(DimHit h)
    {
        if (h.Set is null)
        {
            if (h.Note is not null)
                dimTip.Show(h.Note, picCanvas, (int)h.Rect.X, (int)h.Rect.Bottom + 6, 3000);
            return;
        }

        EndDimEdit(true);
        dimEditing = h;

        int w = Math.Max(120, (int)h.Rect.Width + 40);
        var panel = new Panel
        {
            BackColor = Color.FromArgb(30, 36, 46),
            Padding = new Padding(2),
            Size = new Size(w, 50)
        };
        panel.Paint += (_, e) =>
        {
            using var p = new Pen(C_DimAct);
            e.Graphics.DrawRectangle(p, 0, 0, panel.Width - 1, panel.Height - 1);
        };

        var lbl = new Label
        {
            Text = h.Title,
            Dock = DockStyle.Top,
            Height = 18,
            ForeColor = Color.FromArgb(160, 170, 185),
            Font = dimFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(3, 0, 0, 0)
        };
        var tb = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(42, 48, 60),
            ForeColor = C_DimAct,
            Font = dimEditFont,
            TextAlign = HorizontalAlignment.Center,
            Text = h.Value.ToString("0.####", CultureInfo.CurrentCulture)
        };
        tb.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; EndDimEdit(true); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndDimEdit(false); }
        };
        tb.LostFocus += (_, _) => BeginInvoke((Action)(() => DimFocusLost(tb)));


        panel.Controls.Add(tb);    // önce Fill
        panel.Controls.Add(lbl);   // sonra Top (üste yerleşir)

        int x = (int)(h.Rect.X + h.Rect.Width / 2 - w / 2f);
        int y = (int)h.Rect.Y - 16;
        panel.Location = new Point(Math.Clamp(x, 4, Math.Max(4, picCanvas.Width - w - 4)),
                                   Math.Clamp(y, 4, Math.Max(4, picCanvas.Height - panel.Height - 4)));

        dimEditor = panel;
        dimBox = tb;
        picCanvas.Controls.Add(panel);
        panel.BringToFront();
        tb.Focus();
        tb.SelectAll();
    }
    /// <summary>Odak kaybı: tuval odağı çaldıysa geri al; başka kontrole geçildiyse değeri uygula.</summary>
    private void DimFocusLost(TextBox tb)
    {
        if (dimBox != tb || tb.IsDisposed || tb.Focused) return;
        if (!ContainsFocus) return;                          // başka pencereye geçildi: açık kalsın
        if (picCanvas.Focused) { tb.Focus(); return; }       // fare hareketiyle tuval odağı aldı
        EndDimEdit(true);                                    // başka bir kontrole tıklandı
    }

    private void EndDimEdit(bool apply)
    {
        var tb = dimBox;
        var panel = dimEditor;
        var h = dimEditing;
        if (tb is null || panel is null || h is null) return;

        dimBox = null;
        dimEditor = null;
        dimEditing = null;

        if (apply)
        {
            if (TryParseNum(tb.Text, out double v))
            {
                if (Math.Abs(v - h.Value) > 1e-9)
                {
                    h.Set!(Rd4(v));
                    AfterDimEdit();
                }
            }
            else System.Media.SystemSounds.Beep.Play();
        }

        BeginInvoke((Action)(() =>
        {
            picCanvas.Controls.Remove(panel);
            panel.Dispose();
        }));
        if (picCanvas.CanFocus) picCanvas.Focus();
        picCanvas.Invalidate();
    }

    private void AfterDimEdit()
    {
        Recompute();
        RefreshGrids();
        MarkDirty();
        UpdateToolPreview();
        UpdateStatus();
        if (selectedOperation is null && !userView) FitView();
        picCanvas.Invalidate();
    }

    private static bool TryParseNum(string s, out double v)
    {
        s = s.Trim().Replace(" ", "").Replace(',', '.')
             .TrimStart('Ø', 'ø', 'R', 'r', 'D', 'd', 'P', 'p');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    // ================================================================
    //  ÇİZİM YARDIMCILARI
    // ================================================================
    private void Hint(Graphics g, string text) =>
        TextRenderer.DrawText(g, text, dimFont, new Point(56, picCanvas.Height - 22), C_TextDim);

    private static PointF DimUnit(PointF p)
    {
        float l = MathF.Sqrt(p.X * p.X + p.Y * p.Y);
        return l < 1e-3f ? new PointF(0, -1) : new PointF(p.X / l, p.Y / l);
    }

    private RectangleF DrawTag(Graphics g, PointF topLeft, string text, Color c)
    {
        var sz = g.MeasureString(text, dimFont);
        var r = new RectangleF(topLeft.X, topLeft.Y, sz.Width + 4, sz.Height);
        using (var bg = new SolidBrush(Color.FromArgb(200, C_Back))) g.FillRectangle(bg, r);
        using (var br = new SolidBrush(c)) g.DrawString(text, dimFont, br, r.X + 2, r.Y);
        return r;
    }

    /// <summary>Yüzeyden çıkan ok + yatay sehpa + etiket.</summary>
    private RectangleF DrawLeader(Graphics g, PointF tip, PointF dir, string text, Color c)
    {
        var off = NextDimOffset(out int slot);
        var end = new PointF(tip.X + dir.X * 36 + off.X,
                             tip.Y + dir.Y * 36 + off.Y);

        bool right = dir.X >= -0.05f;
        var shelf = new PointF(end.X + (right ? 14 : -14), end.Y);

        using (var pen = new Pen(c, 1f)) g.DrawLines(pen, new[] { tip, end, shelf });
        using (var br = new SolidBrush(c))
            ArrowTo(g, br, tip, DimUnit(new PointF(tip.X - end.X, tip.Y - end.Y)));


        var sz = g.MeasureString(text, dimFont);
        float x = right ? shelf.X + 2 : shelf.X - sz.Width - 6;
        var tag = DrawTag(g, new PointF(x, shelf.Y - sz.Height / 2), text, c);
        RememberLine(tip, end, slot);
        RememberLine(end, shelf, slot);
        dimLines.Add((tag, slot));
        return tag;

    }

    /// <summary>Ucu tip'te olan, d yönüne bakan ok.</summary>
    private static void ArrowTo(Graphics g, Brush b, PointF tip, PointF d)
    {
        var bs = new PointF(tip.X - d.X * 8, tip.Y - d.Y * 8);
        var n = new PointF(-d.Y, d.X);
        g.FillPolygon(b, new[]
        {
            tip,
            new PointF(bs.X + n.X * 2.6f, bs.Y + n.Y * 2.6f),
            new PointF(bs.X - n.X * 2.6f, bs.Y - n.Y * 2.6f)
        });
    }

    private RectangleF DrawDim(Graphics g, float x1, float x2, float y, float yf1, float yf2,
                               float o, string text, Color c)
    {
        var off = NextDimOffset(out int slot);
        y += off.Y;
        RememberLine(new PointF(x1, y), new PointF(x2, y), slot);

        if (x2 < x1) { (x1, x2) = (x2, x1); (yf1, yf2) = (yf2, yf1); }

        using var ext = new Pen(Color.FromArgb(140, c), 1f);
        using var pen = new Pen(c, 1f);
        using var br = new SolidBrush(c);

        g.DrawLine(ext, x1, yf1 + o * 3, x1, y + o * 5);
        g.DrawLine(ext, x2, yf2 + o * 3, x2, y + o * 5);

        const float a = 8f;
        if (x2 - x1 >= 2 * a + 2)
        {
            g.DrawLine(pen, x1, y, x2, y);
            Arrow(g, br, x1, y, -1);
            Arrow(g, br, x2, y, 1);
        }
        else
        {
            g.DrawLine(pen, x1 - a - 8, y, x2 + a + 8, y);
            Arrow(g, br, x1, y, 1);
            Arrow(g, br, x2, y, -1);
        }

        var sz = g.MeasureString(text, dimFont);
        float cx = (x1 + x2) / 2, cy = y + o * (sz.Height / 2 + 2);
        var tr = new RectangleF(cx - sz.Width / 2 - 2, cy - sz.Height / 2, sz.Width + 4, sz.Height);
        using (var bg = new SolidBrush(Color.FromArgb(200, C_Back))) g.FillRectangle(bg, tr);
        g.DrawString(text, dimFont, br, tr.X + 2, tr.Y);
        dimLines.Add((tr, slot));

        return tr;
    }

    private RectangleF DrawDimV(Graphics g, float x, float y1, float y2, string text, Color c, float xFrom)
    {
        var off = NextDimOffset(out int slot);
        x += off.X;
        RememberLine(new PointF(x, y1), new PointF(x, y2), slot);

        if (y2 < y1) (y1, y2) = (y2, y1);

        using var ext = new Pen(Color.FromArgb(140, c), 1f);
        using var pen = new Pen(c, 1f);
        using var br = new SolidBrush(c);

        g.DrawLine(ext, xFrom + 2, y1, x + 5, y1);
        g.DrawLine(ext, xFrom + 2, y2, x + 5, y2);

        const float a = 7f;
        if (y2 - y1 >= 2 * a + 2)
        {
            g.DrawLine(pen, x, y1, x, y2);
            ArrowV(g, br, x, y1, -1);
            ArrowV(g, br, x, y2, 1);
        }
        else
        {
            g.DrawLine(pen, x, y1 - a - 6, x, y2 + a + 6);
            ArrowV(g, br, x, y1, 1);
            ArrowV(g, br, x, y2, -1);
        }

        var sz = g.MeasureString(text, dimFont);
        var tr = new RectangleF(x + 6, (y1 + y2) / 2 - sz.Height / 2, sz.Width + 4, sz.Height);
        using (var bg = new SolidBrush(Color.FromArgb(200, C_Back))) g.FillRectangle(bg, tr);
        g.DrawString(text, dimFont, br, tr.X + 2, tr.Y);
        dimLines.Add((tr, slot));
        return tr;
    }

    private static void Arrow(Graphics g, Brush b, float x, float y, int dir)
    {
        float bx = x - dir * 8f;
        g.FillPolygon(b, new[] { new PointF(x, y), new PointF(bx, y - 2.6f), new PointF(bx, y + 2.6f) });
    }

    private static void ArrowV(Graphics g, Brush b, float x, float y, int dir)
    {
        float by = y - dir * 7f;
        g.FillPolygon(b, new[] { new PointF(x, y), new PointF(x - 2.6f, by), new PointF(x + 2.6f, by) });
    }
}