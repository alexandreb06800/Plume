using Plume.Services;
using Xunit;

namespace Plume.Tests;

public class InsertionServiceTests
{
    [Fact]
    public void Paste_TexteVide_NAccusePasLePressePapiers()
    {
        // Une règle de remplacement peut tout effacer : ce n'est pas un problème de presse-papiers.
        var result = new InsertionService().Paste("", IntPtr.Zero);
        Assert.Equal(PasteResult.EmptyText, result);
        Assert.DoesNotContain("Presse-papiers", InsertionService.FailureReason(result));
    }

    [Fact]
    public void FocusWindow_FenetreDisparue_Echoue()
        => Assert.False(new InsertionService().FocusWindow(new IntPtr(-2)));

    [Fact]
    public void FocusWindow_SansCible_Accepte()
        => Assert.True(new InsertionService().FocusWindow(IntPtr.Zero));

    [Theory]
    [InlineData(PasteResult.ClipboardBusy, "Presse-papiers")]
    [InlineData(PasteResult.TargetLost, "Fenêtre d'origine")]
    [InlineData(PasteResult.TargetElevated, "administrateur")]
    public void FailureReason_DitLaVraieRaison(PasteResult result, string attendu)
        => Assert.Contains(attendu, InsertionService.FailureReason(result));

    [Theory]
    [InlineData("a\nb", "a\r\nb")]
    [InlineData("a\r\nb\nc", "a\r\nb\r\nc")]
    [InlineData("a\n\nb\n", "a\r\n\r\nb\r\n")]
    [InlineData("une ligne", "une ligne")]
    public void ToWindowsLineEnds_ConvertitSansDoubler(string texte, string attendu)
        => Assert.Equal(attendu, InsertionService.ToWindowsLineEnds(texte));
}
