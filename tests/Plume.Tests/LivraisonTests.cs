using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Plume.Services;
using Xunit;

namespace Plume.Tests;

/// <summary>Cohérence des fichiers d'une livraison (les étapes de CLAUDE.md) : un oubli fait échouer les tests,
/// donc bloque publish-release.ps1.</summary>
public class LivraisonTests
{
    private static string Lire(string relatif, [CallerFilePath] string ici = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(ici)!, "..", "..", relatif));

    private static string Version => typeof(UpdateService).Assembly.GetName().Version!.ToString(3);

    [Fact]
    public void ScriptDePublication_ViseLeDepotLuParPlume()
        => Assert.Equal(UpdateService.Repository,
            Regex.Match(Lire("publish-release.ps1"), @"\$repo = '([^']+)'").Groups[1].Value);

    [Fact]
    public void Aide_CommenceParLaVersionCourante()
        => Assert.Equal(Version, Regex.Match(Lire("src/Plume/Views/SettingsPanels/AidePanel.xaml"),
            "<Run Text=\"(\\d+\\.\\d+\\.\\d+)\"").Groups[1].Value);

    [Fact]
    public void Nouveautes_CommencentParLaVersionCourante()
        => Assert.Equal(Version, Regex.Match(Lire("docs/nouveautes.md"), @"^## (\d+\.\d+\.\d+)\r?$",
            RegexOptions.Multiline).Groups[1].Value);

    [Fact]
    public void Aide_MontreLesCinqDernieresVersions()
        => Assert.Equal(
            Regex.Matches(Lire("docs/nouveautes.md"), @"^## ([\d.]+)", RegexOptions.Multiline).Take(5).Select(m => m.Groups[1].Value),
            Regex.Matches(Lire("src/Plume/Views/SettingsPanels/AidePanel.xaml"), "<Run Text=\"(\\d[\\d.]*)\"").Select(m => m.Groups[1].Value));

    [Fact]
    public void Roadmap_AnnonceLaVersionCourante()
        => Assert.Contains($"Version courante : {Version} ", Lire("docs/roadmap.md"));

    [Fact]
    public void Archive_CommenceParLaVersionCourante()
        => Assert.Equal(Version, Regex.Match(Lire("docs/roadmap-archive.md"), @"^## (\d+\.\d+\.\d+) ",
            RegexOptions.Multiline).Groups[1].Value);
}
