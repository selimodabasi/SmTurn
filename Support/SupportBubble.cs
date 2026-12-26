using System.Drawing.Drawing2D;

namespace SmTurn.Support
{
    /// <summary>Ana formun sağ alt köşesinde yuvarlak destek butonu + okunmamış mesaj rozeti.</summary>
    public sealed class SupportBubble : Control
    {
        const int MarginPx = 18;
        readonly Form _form;
        readonly ToolTip _tip = new();
        bool _hover;

        public static SupportBubble Attach(Form form)
        {
            var b = new SupportBubble(form);
            form.Controls.Add(b);
            b.Reposition();
            form.Resize += (_, _) => b.Reposition();
            form.Shown += (_, _) => b.Reposition();
            return b;
        }

        SupportBubble(Form form)
        {
            _form = form;
            int s = (int)Math.Round(64 * form.DeviceDpi / 96.0);
            Size = new Size(s, s);
            Cursor = Cursors.Hand;
            BackColor = Color.FromArgb(37, 99, 235);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _tip.SetToolTip(this, "Canlı destek");
            SupportClient.Changed += OnChanged;
            UpdateShape();
        }

        void Reposition()
        {
            int bottom = _form.ClientSize.Height;
            foreach (Control c in _form.Controls)
                if (c is StatusStrip st && st.Visible && st.Dock == DockStyle.Bottom)
                    bottom -= st.Height;

            Location = new Point(_form.ClientSize.Width - Width - MarginPx, bottom - Height - MarginPx);
            BringToFront();
        }

        void OnChanged()
        {
            if (IsDisposed) return;
            int n = SupportClient.UnreadCount;
            _tip.SetToolTip(this, n > 0 ? $"{n} yeni destek mesajı" : "Canlı destek");
            UpdateShape();
            Invalidate();
        }

        RectangleF MainRect() { float w = Width; return new RectangleF(w * 0.06f, w * 0.14f, w * 0.80f, w * 0.80f); }
        RectangleF BadgeRect() { float w = Width; return new RectangleF(w * 0.58f, w * 0.02f, w * 0.38f, w * 0.38f); }

        void UpdateShape()
        {
            using var p = new GraphicsPath { FillMode = FillMode.Winding };
            var m = MainRect();
            p.AddEllipse(m.X - 1, m.Y - 1, m.Width + 2, m.Height + 2);
            if (SupportClient.UnreadCount > 0)
            {
                var b = BadgeRect();
                p.AddEllipse(b.X - 1, b.Y - 1, b.Width + 2, b.Height + 2);
            }
            var old = Region;
            Region = new Region(p);
            old?.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var blue = _hover ? Color.FromArgb(29, 78, 216) : Color.FromArgb(37, 99, 235);
            g.Clear(blue);

            var main = MainRect();
            using (var br = new SolidBrush(blue)) g.FillEllipse(br, main);

            // Konuşma balonu ikonu
            float cx = main.X + main.Width / 2f, cy = main.Y + main.Height / 2f;
            float iw = main.Width * 0.50f, ih = main.Height * 0.36f;
            var ib = new RectangleF(cx - iw / 2, cy - ih / 2 - main.Height * 0.04f, iw, ih);
            using (var wb = new SolidBrush(Color.White))
            using (var path = RoundRect(ib, ih * 0.35f))
            {
                g.FillPath(wb, path);
                g.FillPolygon(wb, new[]
                {
                    new PointF(ib.Left + iw * 0.22f, ib.Bottom - 1),
                    new PointF(ib.Left + iw * 0.16f, ib.Bottom + ih * 0.40f),
                    new PointF(ib.Left + iw * 0.46f, ib.Bottom - 1)
                });
            }
            using (var db = new SolidBrush(blue))
            {
                float d = ih * 0.20f;
                for (int i = -1; i <= 1; i++)
                    g.FillEllipse(db, cx + i * iw * 0.26f - d / 2, ib.Top + ih / 2 - d / 2, d, d);
            }

            int n = SupportClient.UnreadCount;
            if (n > 0)
            {
                var b = BadgeRect();
                using var rb = new SolidBrush(Color.FromArgb(220, 38, 38));
                g.FillEllipse(rb, b);
                using var f = new Font("Segoe UI", b.Height * 0.48f, FontStyle.Bold, GraphicsUnit.Pixel);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(n > 9 ? "9+" : n.ToString(), f, Brushes.White, b, sf);
            }
        }

        static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); FrmSupport.ShowFor(_form); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SupportClient.Changed -= OnChanged;
                _tip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
