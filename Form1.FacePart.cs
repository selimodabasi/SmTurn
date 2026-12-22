using System.Drawing.Drawing2D;

namespace SmTurn;

/// <summary>Alın temizleme / kesme ölçüleri, X–Z tutamaçları ve boru sürme çizimi.</summary>
public partial class Form1
{
    private enum FpHandle { None, Z, X }
    private FpHandle fpDrag;
    private CamOperation? fpOp;
    private Point fpStart;
    private double fpStartVal;
    private bool fpMoved;

    private void InitFacePart() => picCanvas.MouseUp += (_, _) => FpMouseUp();

    // ================================================================
    //  ÖLÇÜLER
    // ================================================================
    private void DrawFacePartDims(Graphics g, CamOperation op)
    {
        var st = project.Stock;
        int s = op.Side >= 0 ? 1 : -1;
        float Y(double r) => W2S(0, s * r).Y;
        float yTop = Y(st.OD / 2), o = -s;
        float row1 = yTop + o * 26, row2 = yTop + o * 50;
        float x0 = SX(0), yX = Y(op.X / 2);

        if (op.IsFacing)
        {
            double a = op.FaceAmount;
            AddHit(g, DrawDim(g, SX(-a), x0, row1, yTop, yTop, o, F(a), C_DimAct),
                   "Alın temizleme miktarı", a, v => FacePart.SetFaceAmount(project, op, v));
            AddHit(g, DrawDimV(g, x0 + 26, Y(-op.X / 2), yX, "Ø" + F(op.X), C_DimAct, SX(-a)),
                   "Alın bitiş çapı (Ø)", op.X, v => op.X = Rd4(Math.Max(0, v)));
        }
        else
        {
            double face = FacePart.FaceTotal(project);
            double w = op.PartWidth, tw = op.ToolWidth, z = op.Z;

            if (face > 0.001)
                AddHit(g, DrawDim(g, SX(-face), x0, row1, yTop, yTop, o, F(face), C_Dim),
                       "Alın temizleme", face, null, "Alın temizleme işleminden gelir. Değiştirmek için o işlemi seçin.");
            AddHit(g, DrawDim(g, SX(z + tw), SX(-face), row1, yTop, yTop, o, F(w), C_DimAct),
                   "Parça genişliği", w, v => op.PartWidth = Rd4(Math.Max(0.1, v)));
            AddHit(g, DrawDim(g, SX(z), SX(z + tw), row1, yTop, yTop, o, F(tw), C_Dim),
                   "Takım genişliği", tw, null, "Takım genişliği seçili kesme takımından gelir.");
            AddHit(g, DrawDim(g, SX(z), x0, row2, yTop, yTop, o, F(-z), C_Dim),
                   "Kesme Z", -z, null, "Kesme Z = alın temizleme + parça genişliği + takım genişliği (otomatik).");
            AddHit(g, DrawDimV(g, x0 + 26, Y(-op.X / 2), yX, "Ø" + F(op.X), C_DimAct, SX(z + tw / 2)),
                   "Kesme çapı (Ø)", op.X, v => op.X = Rd4(Math.Max(0, v)));
        }

        DrawFpGrips(g, op);
        Hint(g, "Tutamaç: ↔ Z  •  ↕ X  •  ölçüye tıkla = değiştir  •  çift tık = bütün parametreler");
    }

    // ================================================================
    //  TUTAMAÇLAR
    // ================================================================
    private (RectangleF Z, RectangleF X) FpGrips(CamOperation op)
    {
        int s = op.Side >= 0 ? 1 : -1;
        float Y(double r) => W2S(0, s * r).Y;
        float yr = Y(op.X / 2), ym = (yr + Y(project.Stock.OD / 2)) / 2;

        if (op.IsFacing)
        {
            float x = SX(-op.FaceAmount);
            return (new RectangleF(x - 3, ym - 9, 6, 18), new RectangleF(x - 18, yr - 3, 16, 6));
        }
        float xm = (SX(op.Z) + SX(op.Z + op.ToolWidth)) / 2;
        return (new RectangleF(xm - 8, ym - 5, 16, 10), new RectangleF(xm - 8, yr - 3, 16, 6));
    }

    private void DrawFpGrips(Graphics g, CamOperation op)
    {
        var (gz, gx) = FpGrips(op);
        using var b = new SolidBrush(C_DimAct);
        using var p = new Pen(Color.FromArgb(40, 40, 40));
        foreach (var r in new[] { gz, gx })
        {
            g.FillRectangle(b, r);
            g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
        }
    }

    private static bool Near(RectangleF r, Point p) => RectangleF.Inflate(r, 4, 4).Contains(p);

   

    // ================================================================
    //  FARE
    // ================================================================
    private bool FpMouseDown(Point p)
    {
        if (selectedOperation is not { IsFacePart: true } op || !project.Operations.Contains(op)) return false;
        var (gz, gx) = FpGrips(op);
        fpDrag = Near(gz, p) ? FpHandle.Z : Near(gx, p) ? FpHandle.X : FpHandle.None;
        if (fpDrag == FpHandle.None) return false;

        fpOp = op;
        fpStart = p;
        fpMoved = false;
        fpStartVal = fpDrag == FpHandle.X ? op.X : op.IsFacing ? op.FaceAmount : op.PartWidth;
        picCanvas.Capture = true;
        return true;
    }

    private bool FpMouseMove(Point p)
    {
        if (fpDrag == FpHandle.None || fpOp is null)
        {
            if (selectedOperation is not { IsFacePart: true } sel) return false;
            var (gz, gx) = FpGrips(sel);
            var cur = Near(gz, p) ? Cursors.SizeWE : Near(gx, p) ? Cursors.SizeNS : null;
            if (cur is null) return false;
            if (picCanvas.Cursor != cur) picCanvas.Cursor = cur;
            return true;
        }

        var op = fpOp;
        int d = fpDrag == FpHandle.Z ? p.X - fpStart.X : p.Y - fpStart.Y;
        if (!fpMoved && Math.Abs(d) < 3) return true;     // ölü bölge
        fpMoved = true;
        double step = SnapStep();

        if (fpDrag == FpHandle.Z)
        {
            double dz = Math.Round(d / viewScale / step) * step;           // hareket miktarına snap
            if (op.IsFacing) FacePart.SetFaceAmount(project, op, fpStartVal - dz);
            else op.PartWidth = Rd4(Math.Max(0.1, fpStartVal - dz));
        }
        else
        {
            int s = op.Side >= 0 ? 1 : -1;
            double dd = Math.Round(2.0 * -d * s / viewScale / step) * step;  // çap değişimi
            op.X = Rd4(Math.Max(0, fpStartVal + dd));
        }

        Recompute();
        propertyGrid1.Refresh();
        UpdateStatus();
        picCanvas.Invalidate();
        return true;
    }

    private void FpMouseUp()
    {
        if (fpDrag == FpHandle.None) return;
        picCanvas.Capture = false;
        if (fpMoved) MarkDirty();
        fpDrag = FpHandle.None;
        fpOp = null;
    }

    // ================================================================
    //  BORU SÜRME: dayama takımı + sensör + sürme ölçüsü
    // ================================================================
    /// <summary>Çizer ve Z0'ın sağında kapladığı genişliği (px) döner.</summary>
    private float DrawBarFeed(Graphics g)
    {
        var st = project.Stock;
        double r = st.OD / 2;
        float x0 = SX(0);
        float yT = W2S(0, r * 0.75).Y, yB = W2S(0, -r * 0.75).Y, yc = (yT + yB) / 2;
        float bw = Math.Clamp((float)(r * 0.5 * viewScale), 14f, 60f);

        // Dayama gövdesi
        var body = RectangleF.FromLTRB(x0 + 1, yT, x0 + 1 + bw, yB);
        using (var b = new LinearGradientBrush(RectangleF.Inflate(body, 0, 1),
                   ControlPaint.Light(C_Shank, 0.4f), ControlPaint.Dark(C_Shank, 0.2f), LinearGradientMode.Vertical))
            g.FillRectangle(b, body);
        using (var p = new Pen(C_ShankEdge)) g.DrawRectangle(p, body.X, body.Y, body.Width, body.Height);

        // Sensör + LED + kablo
        var sen = new RectangleF(body.Right, yc - 10, 20, 20);
        using (var b = new SolidBrush(Color.FromArgb(45, 50, 60))) g.FillRectangle(b, sen);
        using (var p = new Pen(C_ShankEdge)) g.DrawRectangle(p, sen.X, sen.Y, sen.Width, sen.Height);
        using (var b = new SolidBrush(Color.LimeGreen)) g.FillEllipse(b, sen.X + 3, sen.Y + 3, 5, 5);
        TextRenderer.DrawText(g, "S", dimFont, Rectangle.Round(sen), Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        using (var p = new Pen(Color.FromArgb(200, 70, 70), 2f))
            g.DrawBezier(p, sen.Right, yc, sen.Right + 14, yc - 14, sen.Right + 22, yc + 14, sen.Right + 36, yc);

        var t = ToolCatalog.Find(st.StopToolCode);
        string name = t is not null ? $"{t.TCode} {t.Name}"
                    : string.IsNullOrEmpty(st.StopToolCode) ? "takım seçilmedi" : $"{st.StopToolCode} kütüphanede yok";
        TextRenderer.DrawText(g, "Dayama  •  " + name, dimFont, new Point((int)body.X, (int)yT - 18), C_TextDim);

        // Sürme ölçüsü (alt tarafta)
        float yBot = W2S(0, -r).Y;
        if (FacePart.Parting(project) is null)
            TextRenderer.DrawText(g, "⚠ Boru sürme için Kesme işlemi ekleyin", dimFont,
                new Point((int)SX(-Math.Min(st.Len, 30)), (int)yBot + 12), Color.Orange);
        else
        {
            var rr = DrawDim(g, SX(-st.FeedLength), x0, yBot + 30, yBot, yBot, 1, "Sürme " + F(st.FeedLength), C_DimAct);
            AddHit(g, rr, "Sürme miktarı", st.FeedLength, null,
                   "Sürme = alın temizleme + parça genişliği + takım genişliği. Parça genişliğini Kesme işleminden değiştirin.");
        }
        return bw + 20 + 40;
    }
}
