using System.Text.Json;
using System.Text.Json.Serialization;
using SmTurn.Core.Models;

namespace SmTurn.Services;

public class ToolLibraryService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn", "tools.json");

    public List<CuttingTool> Load(string? path = null)
    {
        path ??= DefaultPath;
        if (!File.Exists(path))
            return CuttingTool.CreateSampleLibrary();

        string json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<List<CuttingTool>>(json, Options) ?? new();
    }

    public void Save(IEnumerable<CuttingTool> tools, string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        string json = JsonSerializer.Serialize(tools, Options);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, json);       // önce geçici dosyaya yaz
        File.Move(tmp, path, overwrite: true); // sonra yer değiştir (bozulmaya karşı)
    }
}
