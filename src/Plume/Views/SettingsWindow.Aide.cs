using System.IO;
using System.Reflection;
using System.Windows;
using Plume.Services;

namespace Plume.Views;

/// <summary>Logique de l'onglet « Aide » : version courante, réouverture de l'onboarding, journal de diagnostic et mise
/// à jour à la demande (bouton « Vérifier les mises à jour » — aucun appel réseau sans clic).</summary>
public partial class SettingsWindow
{
    private UpdateInfo? _pendingUpdate; // version trouvée, en attente du clic « Installer et redémarrer »
    private bool _updateBusy;

    private void InitAide()
    {
        // Rouvre l'assistant de prise en main (V8-B) à la demande.
        PanelAide.ReplayOnboardingButton.Click += (_, _) => ((App)System.Windows.Application.Current).OpenOnboarding();

        // Version.
        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        PanelAide.VersionText.Text = ver is null ? "Version" : $"Version {ver.Major}.{ver.Minor}.{ver.Build}";

        // Historique complet : page du dépôt, ouverte dans le navigateur.
        PanelAide.HistoryButton.Click += (_, _) => SettingsPanels.ConnexionPanel.OpenUrl($"https://github.com/{UpdateService.Repository}/blob/main/docs/nouveautes.md");

        // Mise à jour : bouton en deux temps (dépôt public, aucun jeton).
        PanelAide.UpdateButton.Click += async (_, _) => await OnUpdateClickedAsync();

        // Journal de diagnostic (V8-H2).
        PanelAide.DiagLogBox.IsChecked = _config.DiagnosticsLogEnabled;
        var diagLogPath = new DiagLogService().LogPath;
        PanelAide.OpenDiagLogButton.IsEnabled = System.IO.File.Exists(diagLogPath);
        PanelAide.OpenDiagLogButton.Click += (_, _) => OpenDiagLog(diagLogPath);
        PanelAide.DiagLogBox.Checked += (_, _) =>
        {
            Persist();
            // Première ligne écrite tout de suite : le fichier existe, « Ouvrir le journal » devient utilisable.
            new DiagLogService().WriteNow("Journal activé");
            PanelAide.OpenDiagLogButton.IsEnabled = System.IO.File.Exists(diagLogPath);
        };
        PanelAide.DiagLogBox.Unchecked += (_, _) => Persist();
    }

    /// <summary>Ouvre le journal de diagnostic avec l'application associée (V8-H2, sans crash si absente).</summary>
    private static void OpenDiagLog(string path)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { /* pas d'application associée aux .log : on n'interrompt rien */ }
    }

    private void ShowUpdateStatus(string text)
    {
        PanelAide.UpdateStatus.Text = text;
        PanelAide.UpdateStatus.Visibility = Visibility.Visible;
    }

    /// <summary>1er clic : cherche une version plus récente. 2e clic (si trouvée) : télécharge, vérifie
    /// l'empreinte, installe et redémarre Plume. Ne lève jamais : toute erreur s'affiche sous le bouton.</summary>
    private async Task OnUpdateClickedAsync()
    {
        if (_updateBusy) return;
        _updateBusy = true;
        PanelAide.UpdateButton.IsEnabled = false;
        try
        {
            ShowUpdateStatus(_pendingUpdate is null
                ? "Recherche d'une nouvelle version…"
                : $"Téléchargement de la version {_pendingUpdate.Version}… Plume va redémarrer toute seule.");

            if (_pendingUpdate is null)
            {
                var latest = await UpdateService.GetLatestAsync();
                var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
                var shown = $"{current.Major}.{current.Minor}.{current.Build}";
                if (latest is null || !UpdateService.IsNewer(current, latest.Version))
                {
                    ShowUpdateStatus($"Plume est à jour (version {shown}).");
                    return;
                }
                _pendingUpdate = latest;
                // Bouton mis en évidence et libellé explicite : au premier essai réel (2026-10-10), « Plume se fermera
                // puis se relancera » a été compris comme « redémarre Plume toi-même » — rien n'était installé.
                PanelAide.UpdateButton.Content = $"Installer la version {latest.Version}";
                PanelAide.UpdateButton.Style = (Style)FindResource("PrimaryButton");
                ShowUpdateStatus($"Version {latest.Version} disponible (tu as la {shown}). "
                               + "Clique sur le bouton ci-dessus pour l'installer : Plume la télécharge et redémarre toute seule.");
                return;
            }

            var installDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
            var zip = await UpdateService.DownloadAsync(_pendingUpdate, Path.Combine(Path.GetTempPath(), "Plume-update"));
            ShowUpdateStatus("Installation…");
            await Task.Run(() => UpdateService.ApplyArchive(zip, installDir));
            try { File.Delete(zip); } catch { }
            var app = (App)System.Windows.Application.Current;
            if (app.IsBusy) ShowUpdateStatus("Installée. Plume redémarrera dès que ta dictée sera terminée.");
            while (app.IsBusy) await Task.Delay(300);
            app.RestartAfterUpdate();
        }
        catch (UpdateException ex) { ShowUpdateStatus(ex.Message); }
        catch (Exception) { ShowUpdateStatus("La mise à jour a échoué. Réessaie plus tard."); }
        finally
        {
            _updateBusy = false;
            PanelAide.UpdateButton.IsEnabled = true;
        }
    }
}
