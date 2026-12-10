using System.ComponentModel;

namespace SmTurn;

/// <summary>Paso ayarları (kaba + son paso). Projeyle birlikte kaydedilir.</summary>
public sealed partial class CamOperation
{
    [Category("4. Paso"), DisplayName("Paso derinliği (mm)"), DefaultValue(0.5),
     Description("Kaba pasolarda her seferde alınacak talaş (yarıçapta). Dişte ilk paso derinliği olarak kullanılır; dişte 0,1–0,2 girin.")]
    public double PasoDerinligi { get; set; } = 0.5;

    [Category("4. Paso"), DisplayName("Son paso payı X (mm)"), DefaultValue(0.1),
     Description("Son pasoya bırakılan pay (yarıçapta). 0 girilirse son paso boşa geçer.")]
    public double SonPasoX { get; set; } = 0.1;

    [Category("4. Paso"), DisplayName("Son paso payı Z (mm)"), DefaultValue(0.05),
     Description("Omuzda (Z yönünde) son pasoya bırakılan pay. Yalnızca düz tornalamada kullanılır.")]
    public double SonPasoZ { get; set; } = 0.05;

    [Category("4. Paso"), DisplayName("Son paso ilerlemesi"), DefaultValue(0.0),
     Description("0 girilirse kaba ilerleme kullanılır. Birim, G-kod penceresindeki G98/G99 seçimine göredir.")]
    public double SonPasoIlerleme { get; set; } = 0;
}
