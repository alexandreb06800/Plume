using Xunit;

namespace Plume.Tests;

public class DictationControllerTests
{
    [Theory]
    [InlineData(false, 0x20u, true)]  // bascule, lancée au raccourci
    [InlineData(false, 0u, true)]     // bascule, lancée au double-clic
    [InlineData(true, 0x20u, false)]  // maintien : l'arrêt se fait au relâchement
    [InlineData(true, 0u, true)]      // maintien, lancée au double-clic ou par le menu
    public void SecondPressStops_SelonModeEtOrigine(bool maintien, uint vk, bool attendu)
        => Assert.Equal(attendu, DictationController.SecondPressStops(maintien, vk));

    private const uint VkSpace = 0x20;

    [Fact]
    public void SecondPressStops_ModeBascule_ArreteToujours()
    {
        Assert.True(DictationController.SecondPressStops(holdMode: false, listeningVk: VkSpace));
        Assert.True(DictationController.SecondPressStops(holdMode: false, listeningVk: 0));
    }

    [Fact]
    public void SecondPressStops_MaintienAvecTouche_Ignore()
        // L'arrêt se fait au relâchement de la touche, pas sur un nouvel appui.
        => Assert.False(DictationController.SecondPressStops(holdMode: true, listeningVk: VkSpace));

    [Fact]
    public void SecondPressStops_MaintienSansTouche_Arrete()
        // Écoute lancée depuis un menu (icône, pastille) : aucune touche à relâcher, le 2e appui doit arrêter.
        => Assert.True(DictationController.SecondPressStops(holdMode: true, listeningVk: 0));
}
