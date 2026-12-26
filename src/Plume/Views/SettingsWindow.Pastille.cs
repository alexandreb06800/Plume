using Plume.Services;

namespace Plume.Views;

/// <summary>Logique de l'onglet « Pastille et Windows » : pastille, écrans, thème, démarrage.</summary>
public partial class SettingsWindow
{
    private void InitPastille()
    {
        PanelPastille.ShowBadgeBox.IsChecked = _config.ShowBadge;
        PanelPastille.ShowBadgeBox.Checked += (_, _) => Persist();
        PanelPastille.ShowBadgeBox.Unchecked += (_, _) => Persist();
        PanelPastille.BadgeScreensBox.SelectedIndex = _config.BadgeOnAllScreens ? 0 : 1;
        PanelPastille.BadgeScreensBox.SelectionChanged += (_, _) => Persist();
        PanelPastille.ThemeBox.SelectedIndex = _config.ThemeMode switch { "light" => 1, "dark" => 2, _ => 0 };
        PanelPastille.ThemeBox.SelectionChanged += (_, _) => Persist(); // applique le thème via onSaved
        PanelPastille.StartupBox.IsChecked = StartupService.IsEnabled();
        PanelPastille.StartupBox.Checked += (_, _) => Persist();
        PanelPastille.StartupBox.Unchecked += (_, _) => Persist();
    }
}
