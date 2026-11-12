using Xunit;

namespace Plume.Tests;

public class DictationControllerTests
{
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
