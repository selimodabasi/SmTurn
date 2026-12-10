using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SmTurn;

/// <summary>.smt dosyalarını SmTurn'e bağlar: dosya ikonu + çift tıklayınca açma.</summary>
internal static class FileAssociation
{
    private const string Ext = ".smt";
    private const string ProgId = "SmTurn.Project";
    private const string TypeName = "SmTurn Projesi";

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
    private const int SHCNE_ASSOCCHANGED = 0x08000000;

    public static void Register()
    {
        try
        {
            string exe = Environment.ProcessPath ?? Application.ExecutablePath;
            string docIcon = Path.Combine(Path.GetDirectoryName(exe)!, "smturn-doc.ico");
            string iconValue = File.Exists(docIcon) ? docIcon : $"{exe},0";
            string command = $"\"{exe}\" \"%1\"";

            using var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes");

            // Kayıt zaten güncelse hiçbir şey yapma (her açılışta ikon önbelleğini yenilemeyelim)
            if (Read(classes, $@"{ProgId}\shell\open\command") == command &&
                Read(classes, $@"{ProgId}\DefaultIcon") == iconValue &&
                Read(classes, Ext) == ProgId)
                return;

            using (var ext = classes.CreateSubKey(Ext))
            {
                ext.SetValue("", ProgId);
                using var owp = ext.CreateSubKey("OpenWithProgids");
                owp.SetValue(ProgId, "");
            }

            using (var pid = classes.CreateSubKey(ProgId))
            {
                pid.SetValue("", TypeName);
                pid.SetValue("FriendlyTypeName", TypeName);
                using (var ic = pid.CreateSubKey("DefaultIcon")) ic.SetValue("", iconValue);
                using (var cmd = pid.CreateSubKey(@"shell\open\command")) cmd.SetValue("", command);
            }

            // Gezgine "ikonlar değişti" bildir
            SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
        }
        catch
        {
            // Kayıt yapılamazsa program yine de çalışsın
        }
    }

    /// <summary>Kaldırma için (ileride kurulum programı veya ayarlar menüsü).</summary>
    public static void Unregister()
    {
        try
        {
            using var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes", writable: true);
            if (classes == null) return;
            classes.DeleteSubKeyTree(ProgId, throwOnMissingSubKey: false);
            if (Read(classes, Ext) == ProgId) classes.DeleteSubKeyTree(Ext, throwOnMissingSubKey: false);
            SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
        }
        catch { }
    }

    private static string? Read(RegistryKey root, string path)
    {
        using var k = root.OpenSubKey(path);
        return k?.GetValue("") as string;
    }
}
