namespace SmTurn;

/// <summary>
/// Uygulamanın kullanıcı verisi klasörü: %AppData%\SmTurn
/// Program klasöründeki "Defaults" içeriği ilk açılışta buraya kopyalanır (var olan dosyalara dokunulmaz).
/// </summary>
public static class AppPaths
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn");

    /// <summary>Kurulumla gelen başlangıç dosyaları (exe'nin yanındaki Defaults klasörü).</summary>
    public static string DefaultsDir => Path.Combine(AppContext.BaseDirectory, "Defaults");

    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string ToolsFile => Path.Combine(DataDir, "tools.json");
    public static string PostsDir => Path.Combine(DataDir, "Posts");

    /// <summary>Program başında bir kez çağrılır.</summary>
    public static void EnsureDataDir()
    {
        try { Directory.CreateDirectory(DataDir); }
        catch { return; }

        if (!Directory.Exists(DefaultsDir)) return;

        foreach (var src in Directory.EnumerateFiles(DefaultsDir, "*", SearchOption.AllDirectories))
        {
            try
            {
                string dst = Path.Combine(DataDir, Path.GetRelativePath(DefaultsDir, src));
                if (File.Exists(dst)) continue;              // kullanıcının dosyasını asla ezme
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                File.Copy(src, dst);
            }
            catch
            {
                // Tek dosya kopyalanamazsa diğerlerine devam et
            }
        }
    }
}
