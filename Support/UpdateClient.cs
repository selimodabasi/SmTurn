using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;

namespace SmTurn.Support
{
    public static class UpdateClient
    {
        sealed record CheckResult(bool Available, string? Version, string? Notes, bool Mandatory, string? Sha256, long Size);

        static bool _running;

        public static Version CurrentVersion
        {
            get
            {
                var v = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(1, 0, 0, 0);
                return new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
            }
        }

        /// <param name="silentIfNone">true: güncelleme yoksa veya sunucuya ulaşılamazsa hiçbir şey gösterme.</param>
        public static async Task CheckAsync(Form owner, bool silentIfNone)
        {
            if (_running || !SupportClient.IsConfigured || owner.IsDisposed) return;
            _running = true;
            try
            {
                CheckResult? r;
                try
                {
                    using var resp = await SupportClient.Http.PostAsJsonAsync(
                        $"{SupportClient.ServerUrl}/api/update/check",
                        new
                        {
                            licenseKey = SupportClient.LicenseKey,
                            machineId = SupportClient.MachineId,
                            customer = SupportClient.Customer,
                            version = CurrentVersion.ToString()
                        },
                        SupportClient.Json);
                    resp.EnsureSuccessStatusCode();
                    r = await resp.Content.ReadFromJsonAsync<CheckResult>(SupportClient.Json);
                }
                catch (Exception ex)
                {
                    if (!silentIfNone)
                        MessageBox.Show(owner, "Güncelleme sunucusuna ulaşılamadı.\n\n" + ex.Message,
                            "Güncelleme", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (r is null || !r.Available || string.IsNullOrEmpty(r.Sha256))
                {
                    if (!silentIfNone)
                        MessageBox.Show(owner, $"SmTurn güncel. (Sürüm {CurrentVersion})",
                            "Güncelleme", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string text = $"Yeni sürüm mevcut: {r.Version}\nKullandığınız sürüm: {CurrentVersion}\n\n";
                if (!string.IsNullOrWhiteSpace(r.Notes)) text += "Yenilikler:\n" + r.Notes + "\n\n";

                if (r.Mandatory)
                {
                    MessageBox.Show(owner, text + "Bu güncelleme zorunludur. Şimdi indirilecek.\n" +
                        "Kaydedilmemiş çalışmanız varsa bu mesajı kapatmadan önce kaydedin.",
                        "Güncelleme", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (MessageBox.Show(owner, text + "Şimdi güncellensin mi?\n(Önce açık çalışmanızı kaydedin.)",
                             "Güncelleme", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                string? file = await DownloadAsync(owner, r);
                if (file == null) return;

                try
                {
                    // UseShellExecute = true → Windows yönetici izni (UAC) penceresini gösterir.
                    Process.Start(new ProcessStartInfo(file)
                    {
                        UseShellExecute = true,
                        Arguments = "/SILENT /SP- /SUPPRESSMSGBOXES /CLOSEAPPLICATIONS /NORESTART"
                    });
                }
                catch (Win32Exception)
                {
                    MessageBox.Show(owner, "Güncelleme iptal edildi.", "Güncelleme",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                owner.Close(); // Setup dosyaları değiştirebilsin diye program kapanır.
            }
            finally { _running = false; }
        }

        static async Task<string?> DownloadAsync(Form owner, CheckResult r)
        {
            string path = Path.Combine(Path.GetTempPath(), $"SmTurnSetup_{r.Version}.exe");
            using var cts = new CancellationTokenSource();

            using var dlg = new Form
            {
                Text = "SmTurn güncelleniyor",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(420, 110),
                MaximizeBox = false,
                MinimizeBox = false,
                ControlBox = false,
                ShowInTaskbar = false
            };
            var lbl = new Label { Left = 12, Top = 12, Width = 396, Text = "İndiriliyor..." };
            var bar = new ProgressBar { Left = 12, Top = 38, Width = 396, Height = 22, Maximum = 1000 };
            var btn = new Button { Text = "İptal", Left = 318, Top = 72, Width = 90 };
            btn.Click += (_, _) => cts.Cancel();
            dlg.Controls.AddRange(new Control[] { lbl, bar, btn });

            dlg.Show(owner);
            owner.Enabled = false;
            try
            {
                using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
                using var resp = await http.GetAsync($"{SupportClient.ServerUrl}/api/update/download",
                    HttpCompletionOption.ResponseHeadersRead, cts.Token);
                resp.EnsureSuccessStatusCode();

                long total = resp.Content.Headers.ContentLength ?? r.Size;

                await using (var src = await resp.Content.ReadAsStreamAsync(cts.Token))
                await using (var dst = File.Create(path))
                {
                    var buf = new byte[81920];
                    long done = 0;
                    int n;
                    while ((n = await src.ReadAsync(buf, cts.Token)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, n), cts.Token);
                        done += n;
                        if (total > 0)
                        {
                            bar.Value = (int)Math.Min(1000, done * 1000 / total);
                            lbl.Text = $"İndiriliyor... {done / 1048576.0:0.0} / {total / 1048576.0:0.0} MB";
                        }
                    }
                }

                lbl.Text = "Dosya doğrulanıyor...";
                btn.Enabled = false;
                string sha;
                await using (var fs = File.OpenRead(path))
                    sha = Convert.ToHexString(await SHA256.HashDataAsync(fs));

                if (!string.Equals(sha, r.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    TryDelete(path);
                    MessageBox.Show(dlg, "İndirilen dosya bozuk. Lütfen daha sonra tekrar deneyin.",
                        "Güncelleme", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return null;
                }
                return path;
            }
            catch (OperationCanceledException)
            {
                TryDelete(path);
                return null;
            }
            catch (Exception ex)
            {
                TryDelete(path);
                MessageBox.Show(dlg, "İndirme başarısız:\n" + ex.Message, "Güncelleme",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
            finally
            {
                owner.Enabled = true;
                dlg.Close();
            }
        }

        static void TryDelete(string p) { try { if (File.Exists(p)) File.Delete(p); } catch { } }
    }
}
