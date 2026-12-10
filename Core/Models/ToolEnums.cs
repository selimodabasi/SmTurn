using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace SmTurn.Core.Models;

[TypeConverter(typeof(EnumDescriptionConverter))]
public enum ToolType
{
    [Description("Dış Çap Tornalama")] ODTurning,
    [Description("İç Çap Tornalama")] IDBoring,
    [Description("Kanal Açma")] Grooving,
    [Description("Kesme (Parting)")] Parting,
    [Description("Diş Çekme")] Threading,
    [Description("Delme (Matkap)")] Drilling,
    [Description("Kılavuz Çekme")] Tapping
}

[TypeConverter(typeof(EnumDescriptionConverter))]
public enum InsertShape
{
    [Description("C - 80° Eşkenar dörtgen")] C,
    [Description("D - 55° Eşkenar dörtgen")] D,
    [Description("V - 35° Eşkenar dörtgen")] V,
    [Description("W - 80° Trigon")] W,
    [Description("T - 60° Üçgen")] T,
    [Description("S - 90° Kare")] S,
    [Description("R - Yuvarlak")] R
}

[TypeConverter(typeof(EnumDescriptionConverter))]
public enum ToolHand
{
    [Description("Sağ (R)")] Right,
    [Description("Sol (L)")] Left,
    [Description("Nötr (N)")] Neutral
}

[TypeConverter(typeof(EnumDescriptionConverter))]
public enum CoolantMode
{
    [Description("Kapalı (M9)")] Off,
    [Description("Sıvı (M8)")] Flood,
    [Description("Yüksek Basınç")] HighPressure,
    [Description("Hava / Mist (M7)")] Air
}

[TypeConverter(typeof(EnumDescriptionConverter))]
public enum SpindleDirection
{
    [Description("M3 - Saat Yönü")] CW,
    [Description("M4 - Saat Tersi")] CCW
}

public static class EnumExtensions
{
    public static string GetDescription(this Enum value)
    {
        FieldInfo? fi = value.GetType().GetField(value.ToString());
        return fi?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? value.ToString();
    }

    public static double IncludedAngle(this InsertShape shape) => shape switch
    {
        InsertShape.C => 80,
        InsertShape.D => 55,
        InsertShape.V => 35,
        InsertShape.W => 80,
        InsertShape.T => 60,
        InsertShape.S => 90,
        _ => 0
    };
}

/// <summary>PropertyGrid ve DataGridView'de enum'ları Türkçe açıklamayla gösterir.</summary>
public class EnumDescriptionConverter : EnumConverter
{
    public EnumDescriptionConverter(Type type) : base(type) { }

    public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture,
        object? value, Type destinationType)
    {
        if (destinationType == typeof(string) && value is Enum e)
            return e.GetDescription();
        return base.ConvertTo(context, culture, value, destinationType);
    }

    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        if (value is string s)
            foreach (Enum e in Enum.GetValues(EnumType))
                if (e.GetDescription() == s) return e;
        return base.ConvertFrom(context, culture, value);
    }
}
