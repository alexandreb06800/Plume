using System.Windows.Controls;
using System.Windows.Input;

namespace Plume.Views.SettingsPanels;

/// <summary>Onglet « Connexion et IA » : clés, modèles, instructions et créativité de la correction. La logique vit dans
/// SettingsWindow.Connexion.cs ; seuls les gestionnaires liés en XAML sont ici, car WPF les résout contre la classe
/// du fichier XAML qui les déclare.</summary>
public partial class ConnexionPanel : UserControl
{
    public ConnexionPanel()
    {
        InitializeComponent();
    }

    /// <summary>Ouvre le menu déroulant si le clic est sur la ligne, hors de la liste elle-même : la liste gère
    /// déjà ses propres clics, et la rouvrir ici empêchait sa flèche de la refermer.</summary>
    private static void OpenComboOnRowClick(ComboBox combo, MouseButtonEventArgs e)
    {
        if (combo.IsMouseOver) return;
        combo.IsDropDownOpen = true;
    }

    private void SttRow_Click(object sender, MouseButtonEventArgs e) => OpenComboOnRowClick(SttCombo, e);
    private void CleanupRow_Click(object sender, MouseButtonEventArgs e) => OpenComboOnRowClick(CleanupCombo, e);

    /// <summary>Ouvre une URL dans le navigateur par défaut. Jamais de crash (navigateur absent).</summary>
    internal static void OpenUrl(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* pas de navigateur configuré : on n'interrompt rien */ }
    }

    private void OpenGroqKeysLink(object sender, System.Windows.RoutedEventArgs e) => OpenUrl("https://console.groq.com/keys");
    private void OpenOpenRouterKeysLink(object sender, System.Windows.RoutedEventArgs e) => OpenUrl("https://openrouter.ai/keys");
}
