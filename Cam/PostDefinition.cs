using System.Text.Json;

namespace SmTurn;

public enum CycleFormat { IkiBlok, TekBlok }

/// <summary>Bir kontrol ünitesinin G-kod kuralları. Posts klasöründe .json olarak durur.</summary>
public sealed class PostDefinition
{
    public string Name { get; set; } = "Fanuc 0-T";
    public string Extension { get; set; } = ".nc";

    public List<string> Header { get; set; } = ["%", "O{PROG}"];
    public string SafetyBlock { get; set; } = "G21 G40 G97 G98";
    public List<string> Footer { get; set; } = ["{END}", "%"];

    public bool LineNumbers { get; set; } = false;   // false: N yalnız çevrim etiketlerinde
    public int LineStep { get; set; } = 10;
    public int Decimals { get; set; } = 3;

    public bool CommentsUpper { get; set; } = true;
    public bool CommentsAscii { get; set; } = true;
    public int CommentMaxLen { get; set; } = 60;

    public string FeedPerMin { get; set; } = "G98";
    public string FeedPerRev { get; set; } = "G99";
    public bool ThreadPerRev { get; set; } = false;  // true: diş çevriminden önce G99, sonra G98

    public string ToolFormat { get; set; } = "T{T2}{O2}";
    public CycleFormat Cycles { get; set; } = CycleFormat.IkiBlok;

    public string SpindleCW { get; set; } = "M03";
    public string SpindleCCW { get; set; } = "M04";
    public string SpindleStop { get; set; } = "M05";
    public string MaxRpmFormat { get; set; } = "G50 S{S}";
    public string DwellFormat { get; set; } = "G04 X{SEC}";   // {SEC} saniye, {MS} milisaniye
}

public static class PostLibrary
{
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmTurn", "Posts");

    public static void EnsureDefault()
    {
        Directory.CreateDirectory(Folder);
        string def = Path.Combine(Folder, "Fanuc0T.json");
        if (!File.Exists(def))
            File.WriteAllText(def, JsonSerializer.Serialize(new PostDefinition(), MachineSettings.Json));
    }

    public static List<PostDefinition> LoadAll()
    {
        var list = new List<PostDefinition>();
        try
        {
            EnsureDefault();
            foreach (var f in Directory.GetFiles(Folder, "*.json"))
            {
                try
                {
                    var p = JsonSerializer.Deserialize<PostDefinition>(File.ReadAllText(f), MachineSettings.Json);
                    if (p != null) list.Add(p);
                }
                catch { /* bozuk post dosyası atlanır */ }
            }
        }
        catch { }
        if (list.Count == 0) list.Add(new PostDefinition());
        return list;
    }

    public static string[] Names => LoadAll().Select(p => p.Name).Distinct().ToArray();

    public static PostDefinition Get(string name) =>
        LoadAll().FirstOrDefault(p => p.Name == name) ?? new PostDefinition();
}
