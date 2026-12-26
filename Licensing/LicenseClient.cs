using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
// AppPaths başka bir namespace'teyse buraya using ekleyin.

namespace SmTurn.Licensing;

public sealed record LicensePayload(string Key, string Customer, string MachineId,
                                    DateTime ExpiresAt, DateTime IssuedAt, DateTime OfflineUntil);

public static class LicenseClient
{
    // ▼ Kendi adresiniz ve sunucunun ürettiği keys\public.pem içeriği
    public const string ServerUrl = "http://localhost:5201";
    const string PublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE3wcQ6nasX6k7poCcjHdSbUm6FTs8
        dt73Cffaa/sqmL0YQ8I6Qm3EGLF0Fyq6rx6tC3g5naUESM8Tmbd/tlYEcQ==
        -----END PUBLIC KEY-----
        """;

    // Oturum sinyali aralığı. Panelden "Sonlandır" en geç bu süre içinde etkili olur.
    const int HeartbeatMs = 10_000;

    sealed record Reply(string? Token, string? Error, string? Status, string? Message, Guid? SessionId);

    static readonly HttpClient Http = new() { BaseAddress = new Uri(ServerUrl), Timeout = TimeSpan.FromSeconds(10) };
    static string TokenFile => Path.Combine(Path.GetDirectoryName(AppPaths.SettingsFile)!, "license.dat");

    public static string MachineId { get; } = ComputeMachineId();
    public static LicensePayload? Current { get; private set; }

    // Destek/güncelleme modülü için (EnsureLicensed başarılı olduktan sonra dolu olur)
    public static string LicenseKey => Current?.Key ?? "";
    public static string Customer => Current?.Customer ?? "";

    static Guid? _sessionId;
    static System.Windows.Forms.Timer? _timer;
    static Form? _main;
    static bool _busy, _stopped;

    // ── Açılışta çağrılır: geçerli token yoksa etkinleştirme penceresini gösterir ──
    public static bool EnsureLicensed()
    {
        LicensePayload? p = null;
        if (File.Exists(TokenFile))
        {
            p = Verify(File.ReadAllText(TokenFile));
            if (p is not null && IsUsable(p)) { Current = p; return true; }
        }
        using var f = new FrmLicense(p?.Key);
        return f.ShowDialog() == DialogResult.OK;
    }

    public static async Task<string?> ActivateAsync(string key)
    {
        try
        {
            var res = await Http.PostAsJsonAsync("/api/activate", new
            {
                licenseKey = key.Trim().ToUpperInvariant(),
                machineId = MachineId,
                machineName = Environment.MachineName
            });
            var r = await res.Content.ReadFromJsonAsync<Reply>();
            if (!res.IsSuccessStatusCode) return r?.Error ?? $"Sunucu hatası ({(int)res.StatusCode}).";
            return Accept(r?.Token) ? null : "Sunucudan gelen lisans doğrulanamadı.";
        }
        catch (Exception ex) { return "Sunucuya bağlanılamadı: " + ex.Message; }
    }

    // ── Ana form oluşturulduktan sonra çağrılır ──
    public static void StartSession(Form main)
    {
        _main = main;
        _timer = new System.Windows.Forms.Timer { Interval = HeartbeatMs };
        _timer.Tick += async (_, _) => await BeatAsync();
        _timer.Start();
        main.Shown += async (_, _) => await BeatAsync();
    }

    // ── Application.Run döndükten sonra çağrılır ──
    public static void EndSession()
    {
        _timer?.Stop();
        if (_sessionId is not Guid id) return;
        try { Task.Run(() => Http.PostAsJsonAsync("/api/session/end", new { sessionId = id })).Wait(3000); }
        catch { /* önemsiz */ }
    }

    static async Task BeatAsync()
    {
        if (_busy || _stopped) return;
        _busy = true;
        try
        {
            Reply? r;
            if (_sessionId is null)
            {
                var res = await Http.PostAsJsonAsync("/api/session/start", new
                {
                    token = File.ReadAllText(TokenFile),
                    userName = Environment.UserName,
                    appVersion = Application.ProductVersion
                });
                r = await res.Content.ReadFromJsonAsync<Reply>();
                _sessionId = r?.SessionId;
            }
            else
            {
                var res = await Http.PostAsJsonAsync("/api/session/heartbeat", new { sessionId = _sessionId });
                if (res.StatusCode == HttpStatusCode.NotFound) { _sessionId = null; return; } // sonraki turda yeniden başlar
                r = await res.Content.ReadFromJsonAsync<Reply>();
            }

            if (r?.Token is not null) Accept(r.Token);
            if (r?.Status is "revoked" or "killed")
                Stop(r.Message ?? "Lisans oturumu sonlandırıldı.", deleteToken: r.Status == "revoked");
        }
        catch
        {
            // Çevrimdışı: yerel token'ın süresi dolana kadar çalışmaya devam et
            if (Current is null || !IsUsable(Current))
                Stop("Çevrimdışı kullanım süresi doldu. İnternete bağlanıp programı yeniden açın.", deleteToken: false);
        }
        finally { _busy = false; }
    }

    static void Stop(string message, bool deleteToken)
    {
        _stopped = true;
        _timer?.Stop();
        _sessionId = null;
        if (deleteToken)
        {
            try { File.Delete(TokenFile); } catch { }
            Current = null;
        }
        MessageBox.Show(_main, message, "SmTurn Lisans", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        _main?.Close();
    }

    static bool Accept(string? token)
    {
        if (token is null) return false;
        var p = Verify(token);
        if (p is null || !IsUsable(p)) return false;
        File.WriteAllText(TokenFile, token);
        Current = p;
        return true;
    }

    static bool IsUsable(LicensePayload p)
    {
        var now = DateTime.UtcNow;
        return now < p.ExpiresAt
            && now < p.OfflineUntil
            && now > p.IssuedAt.AddMinutes(-10);   // saat geri alınmışsa reddet
    }

    static LicensePayload? Verify(string token)
    {
        try
        {
            var parts = token.Trim().Split('.');
            if (parts.Length != 2) return null;
            byte[] data = Convert.FromBase64String(parts[0]);
            byte[] sig = Convert.FromBase64String(parts[1]);

            using var ec = ECDsa.Create();
            ec.ImportFromPem(PublicKeyPem);
            if (!ec.VerifyData(data, sig, HashAlgorithmName.SHA256)) return null;

            var p = JsonSerializer.Deserialize<LicensePayload>(data);
            return p is not null && p.MachineId == MachineId ? p : null;
        }
        catch { return null; }
    }

    static string ComputeMachineId()
    {
        string guid = "";
        try
        {
            using var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                                     .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            guid = k?.GetValue("MachineGuid") as string ?? "";
        }
        catch { }
        byte[] h = SHA256.HashData(Encoding.UTF8.GetBytes("SmTurn|" + guid + "|" + Environment.MachineName));
        return Convert.ToHexString(h, 0, 16);
    }
}
