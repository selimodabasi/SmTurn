using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace SmTurn;

/// <summary>Program ikonu. Tüm formlar aynı nesneyi kullanır.</summary>
internal static class AppIcon
{
    private static Icon? icon;

    public static Icon Value => icon ??= Load();

    private static Icon Load()
    {
        using var s = typeof(AppIcon).Assembly.GetManifestResourceStream("SmTurn.smturn.ico");
        return s != null ? new Icon(s) : SystemIcons.Application;
    }

    /// <summary>
    /// Tüm formların varsayılan ikonunu SmTurn ikonu yapar.
    /// Program.cs içinde, ilk form oluşturulmadan ÖNCE çağrılmalı.
    /// </summary>
    public static void SetAsDefault()
    {
        try
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var field = typeof(Form).GetField("s_defaultIcon", flags)   // .NET 5+
                     ?? typeof(Form).GetField("defaultIcon", flags);    // eski sürümler
            field?.SetValue(null, Value);
        }
        catch
        {
            // Olmazsa formlar Windows'un varsayılan ikonunu gösterir, program yine çalışır
        }
    }
}
