using System.Diagnostics;

namespace SmTurn.Support
{
    public sealed class FrmSupport : Form
    {
        static FrmSupport? _instance;

        readonly RichTextBox _log;
        readonly TextBox _input;
        readonly Button _send;
        readonly Label _status;
        readonly Font _normal = new("Segoe UI", 10f);
        readonly Font _small = new("Segoe UI", 8f);
        int _rendered = -1;

        public static void ShowFor(Form owner)
        {
            if (_instance is { IsDisposed: false })
            {
                if (_instance.WindowState == FormWindowState.Minimized)
                    _instance.WindowState = FormWindowState.Normal;
                _instance.Activate();
                return;
            }
            _instance = new FrmSupport();
            _instance.Show(owner);
        }

        FrmSupport()
        {
            Text = "SmTurn Canlı Destek";
            Font = new Font("Segoe UI", 9.5f);
            StartPosition = FormStartPosition.Manual;
            Size = new Size(420, 560);
            MinimumSize = new Size(340, 400);
            ShowInTaskbar = false;

            _log = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                DetectUrls = true
            };

            var top = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(4),
                WrapContents = false
            };
            var btnRemote = new Button { Text = "Uzak Destek Başlat", AutoSize = true };
            var btnUpdate = new Button { Text = "Güncellemeleri Denetle", AutoSize = true };
            top.Controls.Add(btnRemote);
            top.Controls.Add(btnUpdate);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 84, Padding = new Padding(6) };
            _input = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                MaxLength = 2000,
                PlaceholderText = "Mesajınızı yazın (Enter: gönder, Shift+Enter: yeni satır)"
            };
            _send = new Button { Text = "Gönder", Dock = DockStyle.Right, Width = 84 };
            bottom.Controls.Add(_input);   // önce Fill
            bottom.Controls.Add(_send);    // sonra Right

            _status = new Label { Dock = DockStyle.Bottom, Height = 22, ForeColor = Color.Gray, Padding = new Padding(6, 3, 0, 0) };

            Controls.Add(_log);      // önce Fill
            Controls.Add(top);
            Controls.Add(_status);
            Controls.Add(bottom);

            _send.Click += async (_, _) => await SendAsync();
            _input.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    await SendAsync();
                }
            };
            btnRemote.Click += async (_, _) => await StartRemoteAsync();
            btnUpdate.Click += async (_, _) =>
            {
                if (Owner is Form o) await UpdateClient.CheckAsync(o, silentIfNone: false);
            };

            SupportClient.Changed += OnChanged;
            Activated += (_, _) => SupportClient.MarkAllRead();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var wa = Screen.FromControl(Owner ?? this).WorkingArea;
            int x = Owner != null ? Owner.Right - Width - 40 : wa.Right - Width - 20;
            int y = Owner != null ? Owner.Bottom - Height - 90 : wa.Bottom - Height - 20;
            Location = new Point(Math.Clamp(x, wa.Left, wa.Right - Width), Math.Clamp(y, wa.Top, wa.Bottom - Height));

            SupportClient.SetFast(true);
            Render();
            _ = SupportClient.PollAsync();
            _input.Focus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SupportClient.Changed -= OnChanged;
            SupportClient.SetFast(false);
            _instance = null;
            base.OnFormClosed(e);
        }

        void OnChanged()
        {
            if (IsDisposed) return;
            Render();
            if (Form.ActiveForm == this) SupportClient.MarkAllRead();
        }

        void Render()
        {
            _status.Text = !SupportClient.IsConfigured
                ? "Destek bağlantısı yapılandırılmadı."
                : SupportClient.LastPollOk
                    ? "Mesajınızı yazın, en kısa sürede yanıtlayacağız."
                    : "Sunucuya bağlanılamıyor. Bağlantı gelince mesajlar görünecek.";

            var msgs = SupportClient.Messages;
            if (msgs.Count == _rendered) return;
            _rendered = msgs.Count;

            _log.Clear();
            if (msgs.Count == 0)
                Append("Merhaba! Sorununuzu veya isteğinizi buraya yazabilirsiniz.", Color.Gray, HorizontalAlignment.Center, _normal);

            foreach (var m in msgs)
            {
                var align = m.FromAdmin ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                Append($"{(m.FromAdmin ? "Destek" : "Siz")}  ·  {m.CreatedUtc.ToLocalTime():dd.MM.yyyy HH:mm}",
                       Color.Gray, align, _small);
                Append(m.Text, m.FromAdmin ? Color.FromArgb(17, 24, 39) : Color.FromArgb(29, 78, 216), align, _normal);
                Append("", Color.Black, align, _small);
            }
            _log.SelectionStart = _log.TextLength;
            _log.ScrollToCaret();
        }

        void Append(string text, Color color, HorizontalAlignment align, Font font)
        {
            _log.SelectionStart = _log.TextLength;
            _log.SelectionLength = 0;
            _log.SelectionAlignment = align;
            _log.SelectionColor = color;
            _log.SelectionFont = font;
            _log.SelectedText = text + "\n";
        }

        async Task SendAsync()
        {
            var t = _input.Text.Trim();
            if (t.Length == 0) return;
            _send.Enabled = false;
            try
            {
                if (await SupportClient.SendAsync(t)) _input.Clear();
                else MessageBox.Show(this, "Mesaj gönderilemedi. İnternet bağlantınızı kontrol edin.",
                         "Destek", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _send.Enabled = true;
                _input.Focus();
            }
        }

        static string? FindRustDesk()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "rustdesk.exe"),  // setup ile birlikte gelen
                Path.Combine(pf, "RustDesk", "rustdesk.exe")              // müşterinin kurduğu
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        async Task StartRemoteAsync()
        {
            var exe = FindRustDesk();
            if (exe == null)
            {
                if (MessageBox.Show(this, "Uzak destek programı (RustDesk) bulunamadı.\nİndirme sayfası açılsın mı?",
                        "Uzak Destek", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    Process.Start(new ProcessStartInfo("https://rustdesk.com/") { UseShellExecute = true });
                return;
            }

            if (MessageBox.Show(this,
                    "Uzak destek başlatılacak.\n\nDestek ekibi, sizin verdiğiniz ID ve şifreyle bilgisayarınızı " +
                    "görebilecek ve kontrol edebilecek. Bağlantıyı istediğiniz an RustDesk penceresinden kesebilirsiniz.\n\n" +
                    "Devam edilsin mi?",
                    "Uzak Destek", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Uzak destek programı açılamadı:\n" + ex.Message, "Uzak Destek",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            await SupportClient.SendAsync("[Sistem] Müşteri uzak destek programını başlattı.");
            MessageBox.Show(this,
                "Açılan RustDesk penceresindeki \"ID\" ve \"Şifre\" bilgilerini bu sohbete yazıp gönderin.",
                "Uzak Destek", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _input.Focus();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _normal.Dispose(); _small.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
