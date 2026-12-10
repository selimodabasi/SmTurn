using System.ComponentModel;
using System.Text.Json.Serialization;

namespace SmTurn;

public sealed partial class CamOperation
{
    [Category("3. Geometri"), DisplayName("Takım Çapı (Ø)"), JsonIgnore,
     Description("Delik çapı seçilen takımın çapıdır. Değiştirmek için farklı bir takım seçin.")]
    public double ToolDiameter => ToolCatalog.Find(ToolCode)?.Diameter ?? 0;
}
