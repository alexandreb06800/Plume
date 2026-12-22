using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using Plume.Services;
using Xunit;

namespace Plume.Tests;

public class DailyUsageServiceTests
{
    [Fact]
    public void Record_CreeEtIncremente()
    {
        var d = new Dictionary<string, DayUsage>();
        DailyUsageService.Record(d, new DateTime(2026, 7, 3), 100);
        DailyUsageService.Record(d, new DateTime(2026, 7, 3), 50);
        Assert.Equal(2, d["2026-07-03"].D);
        Assert.Equal(150, d["2026-07-03"].W);
    }

    [Fact]
    public void Sum_AdditionneLaPlage_BornesIncluses()
    {
        var d = new Dictionary<string, DayUsage>
        {
            ["2026-07-01"] = new() { D = 1, W = 10 },
            ["2026-07-03"] = new() { D = 2, W = 20 },
            ["2026-06-01"] = new() { D = 5, W = 50 },
        };
        var (dict, words) = DailyUsageService.Sum(d, new DateTime(2026, 7, 1), new DateTime(2026, 7, 3));
        Assert.Equal(3, dict);
        Assert.Equal(30, words);
    }

    [Fact]
    public void Prune_SupprimeAuDelaDe400Jours()
    {
        var d = new Dictionary<string, DayUsage>
        {
            ["2025-01-01"] = new() { D = 1, W = 1 },
            ["2026-07-01"] = new() { D = 1, W = 1 },
        };
        DailyUsageService.Prune(d, new DateTime(2026, 7, 3));
        Assert.False(d.ContainsKey("2025-01-01"));
        Assert.True(d.ContainsKey("2026-07-01"));
    }

    [Fact]
    public void Sum_ClesIllisibles_Ignorees()
    {
        var d = new Dictionary<string, DayUsage> { ["n'importe quoi"] = new() { D = 9, W = 9 } };
        var (dict, words) = DailyUsageService.Sum(d, DateTime.MinValue, DateTime.MaxValue);
        Assert.Equal(0, dict);
        Assert.Equal(0, words);
    }

    // --- Audit du 2026-12-22, n° 31 : l'historique ne repart plus de zéro si sa lecture échoue ---

    private static string NewFileInTemp(string content)
    {
        var dir = Path.Combine(Path.GetTempPath(), "PlumeTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "usage-daily.json");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void RecordDictation_AjouteALHistorique()
    {
        var path = NewFileInTemp("{\"2026-07-01\":{\"d\":3,\"w\":30}}");
        DailyUsageService.RecordDictation(new DateTime(2026, 7, 3), 12, path);
        var json = File.ReadAllText(path);
        Assert.Contains("\"2026-07-01\":{\"d\":3,\"w\":30}", json);
        Assert.Contains("\"2026-07-03\":{\"d\":1,\"w\":12}", json);
    }

    [Fact]
    public void RecordDictation_LectureRefusee_NeTouchePasALHistorique()
    {
        const string contenu = "{\"2026-07-01\":{\"d\":3,\"w\":30}}";
        var path = NewFileInTemp(contenu);
        // Lecture interdite mais remplacement possible : sans la correction, l'historique serait écrasé. (Un simple
        // verrou ne suffit pas à le montrer : Windows refuse alors aussi le remplacement.)
        var file = new FileInfo(path);
        var regle = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny);
        var droits = file.GetAccessControl();
        droits.AddAccessRule(regle);
        file.SetAccessControl(droits);
        Assert.Throws<UnauthorizedAccessException>(() => File.ReadAllText(path));

        DailyUsageService.RecordDictation(new DateTime(2026, 7, 3), 12, path);

        droits = file.GetAccessControl();
        droits.RemoveAccessRule(regle);
        file.SetAccessControl(droits);
        Assert.Equal(contenu, File.ReadAllText(path));
    }

    [Fact]
    public void RecordDictation_FichierCasse_GardeUneCopie()
    {
        var path = NewFileInTemp("{ cassé");
        DailyUsageService.RecordDictation(new DateTime(2026, 7, 3), 12, path);
        var copie = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!, "usage-daily.illisible-*.json"));
        Assert.Equal("{ cassé", File.ReadAllText(copie));
        Assert.Contains("2026-07-03", File.ReadAllText(path));
    }
}
