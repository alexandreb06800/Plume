using System;
using Plume.Services;
using Xunit;

namespace Plume.Tests;

/// <summary>Choix de l'écran et recadrage, en pixels physiques (audit du 22/12, n° 18, 19 et 44).</summary>
public class ScreenMetricsTests
{
    // Principal 1920×1080 à 100 % ; second à droite, 2880×1620 à 150 %. En DIP, le second commence à 1280 :
    // sa zone chevauche celle du principal, d'où l'ancienne erreur d'attribution.
    private static readonly ScreenInfo Principal = new("ecran1", 0, 0, 1920, 1040, true);
    private static readonly ScreenInfo Second = new("ecran2", 1920, 0, 2880, 1560, false);
    private static readonly ScreenInfo[] Ecrans = { Principal, Second };

    [Theory]
    [InlineData(1500, 500, "ecran1")]
    [InlineData(2250, 500, "ecran2")]  // 1500 DIP à 150 % : l'ancienne conversion donnait ecran1
    [InlineData(1900, 500, "ecran2")]  // à cheval : la plus grande part gagne
    [InlineData(1860, 500, "ecran1")]
    [InlineData(1000, 1060, "ecran1")] // sur la barre des tâches : le plus proche
    [InlineData(9000, 500, "ecran2")]
    public void BestScreen_SelonLeRectanglePhysique(int left, int top, string attendu)
        => Assert.Equal(attendu, ScreenMetrics.BestScreen(Ecrans, new PhysicalRect(left, top, 72, 72))?.DeviceName);

    [Fact]
    public void BestScreen_AucunEcran_Null()
        => Assert.Null(ScreenMetrics.BestScreen(Array.Empty<ScreenInfo>(), new PhysicalRect(0, 0, 72, 72)));

    [Fact]
    public void FitInto_DejaDansLaZone_Inchange()
    {
        var r = new PhysicalRect(560, 140, 800, 760);
        Assert.Equal(r, ScreenMetrics.FitInto(r, Principal));
    }

    [Fact]
    public void FitInto_Reglages1080pA150Pourcent_BarreDeTitreVisible()
    {
        // 800×760 à 150 % = 1200×1140 pour 1008 px disponibles, centré : le haut sortait de l'écran.
        var portable = new ScreenInfo("p", 0, 0, 1920, 1008, true);
        Assert.Equal(new PhysicalRect(360, 0, 1200, 1008),
            ScreenMetrics.FitInto(new PhysicalRect(360, -66, 1200, 1140), portable));
    }

    [Theory]
    [InlineData(-30, -10, 0, 0)]
    [InlineData(1900, 1030, 1848, 968)]
    public void FitInto_PastilleLacheeAuBord_RameneeEntiere(int left, int top, int x, int y)
        => Assert.Equal(new PhysicalRect(x, y, 72, 72), ScreenMetrics.FitInto(new PhysicalRect(left, top, 72, 72), Principal));
}
