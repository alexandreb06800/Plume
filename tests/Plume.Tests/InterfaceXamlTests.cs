using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Xunit;

namespace Plume.Tests;

/// <summary>Contrôles sur les fichiers XAML eux-mêmes : contrastes et noms pour les lecteurs d'écran
/// (audit du 22/12, n° 41 et 48).</summary>
public class InterfaceXamlTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string SourceDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src", "Plume"));

    private static Dictionary<string, string> Colors(string theme)
        => XDocument.Load(Path.Combine(SourceDir(), "Resources", $"Colors.{theme}.xaml")).Root!.Elements()
            .Where(e => e.Name.LocalName == "Color")
            .ToDictionary(e => e.Attribute(X + "Key")!.Value, e => e.Value.Trim());

    private static double Luminance(string argb)
    {
        double Channel(int i)
        {
            var c = Convert.ToInt32(argb.Substring(i, 2), 16) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(3) + 0.7152 * Channel(5) + 0.0722 * Channel(7);
    }

    private static double Contrast(string a, string b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Couleurs_TextesLisibles(string theme)
    {
        var c = Colors(theme);
        foreach (var fond in new[] { "BgColor", "SidebarColor", "SurfaceColor", "SurfaceAltColor", "ProfileSelectedBgColor" })
        {
            foreach (var texte in new[] { "InkColor", "SecondaryColor", "TertiaryColor", "VioletTextColor", "GreenTextColor", "ErrorColor" })
                Assert.True(Contrast(c[texte], c[fond]) >= 4.5, $"{theme} : {texte} sur {fond} = {Contrast(c[texte], c[fond]):0.00}");
            Assert.True(Contrast(c["StarColor"], c[fond]) >= 3, $"{theme} : étoiles sur {fond}");
        }
        foreach (var violet in new[] { "VioletColor", "VioletHoverColor" })
            Assert.True(Contrast(c["OnVioletColor"], c[violet]) >= 4.5, $"{theme} : texte sur {violet}");
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Couleurs_InterrupteursEtSuppressionLisibles(string theme)
    {
        var c = Colors(theme);
        foreach (var fond in new[] { "SurfaceColor", "ProfileSelectedBgColor" })
            Assert.True(Contrast(c["SwitchOnColor"], c[fond]) >= 3, $"{theme} : interrupteur sur {fond} = {Contrast(c["SwitchOnColor"], c[fond]):0.00}");
        Assert.True(Contrast(c["OnVioletColor"], c["SwitchOnColor"]) >= 3, $"{theme} : bouton rond sur l'interrupteur");
        foreach (var rouge in new[] { "DangerColor", "DangerHoverColor" })
            Assert.True(Contrast(c["OnVioletColor"], c[rouge]) >= 4.5, $"{theme} : texte sur {rouge}");
    }

    [Fact]
    public void Couleurs_MemesClesDansLesDeuxThemes()
        => Assert.Equal(Colors("Light").Keys.Order(), Colors("Dark").Keys.Order());

    [Fact]
    public void Vues_ChaqueControleSansTexteAUnNomPourLesLecteursDEcran()
    {
        var types = new[] { "CheckBox", "ComboBox", "TextBox", "PasswordBox", "Slider", "ToggleButton", "ListBox" };
        var oublis = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(SourceDir(), "Views"), "*.xaml", SearchOption.AllDirectories))
            foreach (var e in XDocument.Load(file).Descendants().Where(e => EstMuet(e, types)))
                if (e.Attribute("AutomationProperties.Name") is null)
                    oublis.Add($"{Path.GetFileName(file)} : {e.Name.LocalName} {e.Attribute(X + "Name")?.Value}");
        Assert.Empty(oublis);
    }

    [Fact]
    public void Textes_AucunAncienNom()
    {
        // Noms abandonnés le 25/12 (un seul nom par chose) ; les notes de version (Run) gardent les noms de leur époque.
        var anciens = new System.Text.RegularExpressions.Regex(
            "Général|À propos|[Pp]aramètres|dernier message|Activer/Désactiver|Styles du menu|Déclenchement|Microphone|[Nn]ettoyage|prompt envoyé|saut de ligne|Raccourci dicté|Texte inséré|Clé API");
        var trouves = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(SourceDir(), "Views"), "*.xaml", SearchOption.AllDirectories))
            foreach (var e in XDocument.Load(file).Descendants().Where(e => e.Name.LocalName != "Run"))
                trouves.AddRange(e.Attributes().Where(a => anciens.IsMatch(a.Value)).Select(a => $"{Path.GetFileName(file)} : {a.Value}"));
        foreach (var file in Directory.EnumerateFiles(SourceDir(), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\") && !Path.GetFileName(f).StartsWith("Style", StringComparison.Ordinal))) // consignes envoyées à l'IA
            foreach (var line in File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)))
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line.Split(" // ")[0], "\"[^\"]*\""))
                    if (anciens.IsMatch(m.Value)) trouves.Add($"{Path.GetFileName(file)} : {m.Value}");
        Assert.Empty(trouves);
    }

    // Un bouton dont le contenu est un glyphe d'icône (zone privée Unicode) est aussi muet qu'un champ.
    private static bool EstMuet(XElement e, string[] types)
        => types.Contains(e.Name.LocalName)
           || (e.Name.LocalName == "Button" && e.Attribute("Content")?.Value is { Length: 1 } g && g[0] >= '\uE000' && g[0] <= '\uF8FF');
}
