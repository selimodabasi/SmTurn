using System.Net.Http.Json;
using System.Text.Json;

namespace SmTurn.Support
{
    public sealed record SupportMessage(long Id, bool FromAdmin, string Text, DateTime CreatedUtc);

    /// <summary>Destek mesajlarını sunucudan çeker/gönderir. Tüm olaylar UI thread'inde tetiklenir.</summary>
    public static class SupportClient
    {
        internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        internal static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

        public static string ServerUrl { get; private set; } = "";
        public static string LicenseKey { get; private set; } = "";
        public static string MachineId { get; private set; } = "";
        public static string Customer { get; private set; } = "";

        public static bool IsConfigured => ServerUrl.Length > 0 && LicenseKey.Length > 0 && MachineId.Length > 0;
        public static bool LastPollOk { get; private set; } = true;

        public static event Action? Changed;

        static readonly List<SupportMessage> _messages = new();
        static readonly HashSet<long> _ids = new();
        static long _lastId;
        static long _seenAdminId;
        static bool _busy;
        static System.Windows.Forms.Timer? _timer;

        const int SlowInterval = 15_000; // pencere kapalıyken
        const int FastInterval = 3_000;  // pencere açıkken

        public static IReadOnlyList<SupportMessage> Messages => _messages;
        public static int UnreadCount => _messages.Count(m => m.FromAdmin && m.Id > _seenAdminId);

        static string SeenFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn", "support_seen.txt");

        public static void Configure(string serverUrl, string licenseKey, string machineId, string? customer = null)
        {
            ServerUrl = (serverUrl ?? "").TrimEnd('/');
            LicenseKey = licenseKey ?? "";
            MachineId = machineId ?? "";
            Customer = string.IsNullOrWhiteSpace(customer)
                ? $"{Environment.UserName} @ {Environment.MachineName}"
                : customer!;

            try
            {
                if (File.Exists(SeenFile) && long.TryParse(File.ReadAllText(SeenFile), out var seen))
                    _seenAdminId = seen;
            }
            catch { }
        }

        public static void Start()
        {
            if (!IsConfigured || _timer != null) return;
            _timer = new System.Windows.Forms.Timer { Interval = SlowInterval };
            _timer.Tick += async (_, _) => await PollAsync();
            _timer.Start();
            _ = PollAsync();
        }

        public static void Stop()
        {
            _timer?.Stop();
            _timer?.Dispose();
            _timer = null;
        }

        public static void SetFast(bool fast)
        {
            if (_timer != null) _timer.Interval = fast ? FastInterval : SlowInterval;
        }

        public static void MarkAllRead()
        {
            long max = _messages.Where(m => m.FromAdmin).Select(m => m.Id).DefaultIfEmpty(0).Max();
            if (max <= _seenAdminId) return;
            _seenAdminId = max;
            try { File.WriteAllText(SeenFile, max.ToString()); } catch { }
            Changed?.Invoke();
        }

        public static async Task PollAsync()
        {
            if (!IsConfigured || _busy) return;
            _busy = true;
            try
            {
                string url = $"{ServerUrl}/api/support/messages" +
                             $"?licenseKey={Uri.EscapeDataString(LicenseKey)}" +
                             $"&machineId={Uri.EscapeDataString(MachineId)}" +
                             $"&afterId={_lastId}";

                var list = await Http.GetFromJsonAsync<List<SupportMessage>>(url, Json) ?? new();

                bool wasOk = LastPollOk;
                LastPollOk = true;
                if (list.Count > 0) _lastId = Math.Max(_lastId, list.Max(m => m.Id));
                if (Add(list) || !wasOk) Changed?.Invoke();
            }
            catch
            {
                if (LastPollOk) { LastPollOk = false; Changed?.Invoke(); }
            }
            finally { _busy = false; }
        }

        public static async Task<bool> SendAsync(string text)
        {
            text = (text ?? "").Trim();
            if (!IsConfigured || text.Length == 0) return false;
            if (text.Length > 2000) text = text[..2000];

            try
            {
                using var resp = await Http.PostAsJsonAsync($"{ServerUrl}/api/support/send",
                    new { licenseKey = LicenseKey, machineId = MachineId, customer = Customer, text }, Json);
                if (!resp.IsSuccessStatusCode) return false;

                var m = await resp.Content.ReadFromJsonAsync<SupportMessage>(Json);
                if (m != null && Add(new[] { m })) Changed?.Invoke();
                return true;
            }
            catch { return false; }
        }

        static bool Add(IEnumerable<SupportMessage> list)
        {
            bool any = false;
            foreach (var m in list)
                if (_ids.Add(m.Id)) { _messages.Add(m); any = true; }
            if (any) _messages.Sort((a, b) => a.Id.CompareTo(b.Id));
            return any;
        }
    }
}
