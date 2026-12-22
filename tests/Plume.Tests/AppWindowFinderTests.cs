using Plume.Services;
using Xunit;

namespace Plume.Tests;

public class AppWindowFinderTests
{
    [Theory]
    [InlineData("Shell_TrayWnd", true)]
    [InlineData("Shell_SecondaryTrayWnd", true)]
    [InlineData("TopLevelWindowForOverflowXamlIsland", true)]
    [InlineData("Progman", true)]
    [InlineData("CabinetWClass", false)] // dossier de l'Explorateur : une vraie fenêtre
    [InlineData("OpusApp", false)]       // Word
    [InlineData("Chrome_WidgetWin_1", false)]
    public void IsShellClass_EcarteBarreDesTachesEtBureau(string classe, bool attendu)
        => Assert.Equal(attendu, AppWindowFinder.IsShellClass(classe));
}
