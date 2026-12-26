using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Plume.Models;
using Plume.Services;

namespace Plume.Views;

/// <summary>Logique de l'onglet « Connexion et IA » : clés, modèles et leur vérification, instructions et créativité de la
/// correction ; listes de modèles partagées avec l'assistant et les styles.</summary>
public partial class SettingsWindow
{
    private void InitConnexion()
    {
        // Clé API : état « configurée » si une clé existe, sinon état « édition ».
        bool aUneCle = !string.IsNullOrWhiteSpace(_config.OpenRouterApiKey);
        SetApiKeyEditing(!aUneCle);
        PanelConnexion.ApiKeyEditButton.Click += (_, _) => { PanelConnexion.ApiKeyBox.Clear(); SetApiKeyEditing(true); PanelConnexion.ApiKeyBox.Focus(); };
        PanelConnexion.ApiKeyCancelButton.Click += (_, _) => { PanelConnexion.ApiKeyBox.Clear(); SetApiKeyEditing(false); };

        // Clé Groq (transcription rapide) : même logique, optionnelle.
        bool aUneCleGroq = !string.IsNullOrWhiteSpace(_config.GroqApiKey);
        SetGroqKeyEditing(!aUneCleGroq);
        PanelConnexion.GroqKeyEditButton.Click += (_, _) => { PanelConnexion.GroqKeyBox.Clear(); SetGroqKeyEditing(true); PanelConnexion.GroqKeyBox.Focus(); };
        PanelConnexion.GroqKeyCancelButton.Click += (_, _) => { PanelConnexion.GroqKeyBox.Clear(); SetGroqKeyEditing(false); };

        PanelConnexion.SttCombo.ItemsSource = ModelCatalog.Stt;
        PanelConnexion.CleanupCombo.ItemsSource = ModelCatalog.Cleanup;
        SetComboModel(PanelConnexion.SttCombo, _config.SttModel, ModelCatalog.Stt);
        SetComboModel(PanelConnexion.CleanupCombo, _config.CleanupModel, ModelCatalog.Cleanup);

        PanelConnexion.DictationPromptBox.Text = _config.DictationPrompt;
        PanelConnexion.DictationTempSlider.Value = _config.DictationTemperature;
        PanelConnexion.DictationTempValue.Text = _config.DictationTemperature.ToString("0.0");
        PanelConnexion.DictationResetButton.Click += (_, _) => { PanelConnexion.DictationPromptBox.Text = StyleCatalog.DictationPrompt; Persist(); };
        PanelConnexion.DictationPromptBox.LostFocus += (_, _) => Persist();
        PanelConnexion.DictationTempSlider.ValueChanged += (_, _) =>
        {
            PanelConnexion.DictationTempValue.Text = PanelConnexion.DictationTempSlider.Value.ToString("0.0");
            // Clavier : enregistré tout de suite. Souris : une seule fois, au relâchement (ci-dessous).
            if (Mouse.LeftButton != MouseButtonState.Pressed) Persist();
        };
        PanelConnexion.DictationTempSlider.PreviewMouseUp += (_, _) => Persist();

        PanelConnexion.CheckUpdatesButton.Click += (_, _) => CheckModelUpdates();

        // Auto-enregistrement : chaque changement persiste immédiatement.
        PanelConnexion.SttCombo.SelectionChanged += (_, _) => Persist();
        PanelConnexion.SttCombo.LostFocus += (_, _) => Persist();           // saisie d'un id custom
        PanelConnexion.CleanupCombo.SelectionChanged += (_, _) => Persist();
        PanelConnexion.CleanupCombo.LostFocus += (_, _) => Persist();
        PanelConnexion.ApiKeyBox.LostFocus += (_, _) => SaveApiKeyIfPresent();
        PanelConnexion.GroqKeyBox.LostFocus += (_, _) => SaveGroqKeyIfPresent();
        Deactivated += (_, _) => SavePendingInput();
    }

    /// <summary>Clé refusée par le fournisseur : montre sa ligne. Le champ n'est ni ouvert ni sélectionné, car la fenêtre
    /// surgit pendant que l'utilisateur tape peut-être ailleurs : ses touches deviendraient la nouvelle clé.</summary>
    public void ShowKey(bool groq)
    {
        NavList.SelectedIndex = Array.IndexOf(_panels, PanelConnexion);
        UpdateLayout(); // onglet à peine affiché : sans mise en page, rien à amener à l'écran
        (groq ? PanelConnexion.GroqKeyRow : PanelConnexion.ApiKeyRow).BringIntoView();
    }

    /// <summary>Passage à une autre application : LostFocus ne se déclenche pas (le champ garde le focus dans sa
    /// fenêtre), une clé ou un prompt juste saisi serait donc ignoré par la dictée suivante.</summary>
    private void SavePendingInput()
    {
        SaveApiKeyIfPresent();
        SaveGroqKeyIfPresent();
        if (PanelConnexion.DictationPromptBox.Text != _config.DictationPrompt
            || ResolveComboModel(PanelConnexion.SttCombo, ModelCatalog.Stt, _config.SttModel) != _config.SttModel
            || ResolveComboModel(PanelConnexion.CleanupCombo, ModelCatalog.Cleanup, _config.CleanupModel) != _config.CleanupModel)
            Persist();
    }

    /// <summary>Affiche sous le modèle de nettoyage la clé qui lui manque (ex. modèle OpenRouter choisi
    /// sans clé OpenRouter) ; masqué dès que le modèle est utilisable. Rappelé à chaque sauvegarde.</summary>
    private void RefreshCleanupKeyHint()
    {
        var hint = _configService.CleanupKeyHint(_config, _config.CleanupModel);
        PanelConnexion.CleanupKeyHint.Text = hint ?? "";
        PanelConnexion.CleanupKeyHint.Visibility = hint is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Enregistre la nouvelle clé seulement si saisie ; bascule alors en état « configurée ».</summary>
    private void SaveApiKeyIfPresent()
    {
        if (!_loaded) return;
        if (PanelConnexion.ApiKeyEditPanel.Visibility != Visibility.Visible) return;
        if (string.IsNullOrWhiteSpace(PanelConnexion.ApiKeyBox.Password)) return; // champ vide : on garde la clé existante
        Persist();
        PanelConnexion.ApiKeyBox.Clear();
        SetApiKeyEditing(false); // affiche « Clé configurée ✓ »
    }

    /// <summary>Bascule l'affichage de la clé entre « configurée » et « édition ».</summary>
    private void SetApiKeyEditing(bool editing)
    {
        PanelConnexion.ApiKeyEditPanel.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        PanelConnexion.ApiKeySetPanel.Visibility  = editing ? Visibility.Collapsed : Visibility.Visible;
        // « Annuler » seulement si une clé existe déjà (sinon pas d'état configurée où revenir).
        PanelConnexion.ApiKeyCancelButton.Visibility =
            (editing && !string.IsNullOrWhiteSpace(_config.OpenRouterApiKey)) ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Enregistre la clé Groq seulement si saisie ; bascule alors en état « configurée ».</summary>
    private void SaveGroqKeyIfPresent()
    {
        if (!_loaded) return;
        if (PanelConnexion.GroqKeyEditPanel.Visibility != Visibility.Visible) return;
        if (string.IsNullOrWhiteSpace(PanelConnexion.GroqKeyBox.Password)) return; // champ vide : on garde la clé existante
        Persist();
        PanelConnexion.GroqKeyBox.Clear();
        SetGroqKeyEditing(false);
    }

    /// <summary>Bascule l'affichage de la clé Groq entre « configurée » et « édition ».</summary>
    private void SetGroqKeyEditing(bool editing)
    {
        PanelConnexion.GroqKeyEditPanel.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        PanelConnexion.GroqKeySetPanel.Visibility  = editing ? Visibility.Collapsed : Visibility.Visible;
        PanelConnexion.GroqKeyCancelButton.Visibility =
            (editing && !string.IsNullOrWhiteSpace(_config.GroqApiKey)) ? Visibility.Visible : Visibility.Collapsed;
    }

    // Client réseau partagé pour la vérification des modèles : appel UNIQUEMENT au clic, jamais au démarrage.
    private static readonly System.Net.Http.HttpClient _updateHttp = new();

    /// <summary>Vérifie chez Groq s'il existe une version plus récente des modèles utilisés
    /// (transcription, correction, assistant vocal, styles).</summary>
    private async void CheckModelUpdates()
    {
        var groqKey = _configService.ResolveGroqKey(_config);
        if (string.IsNullOrWhiteSpace(groqKey))
        {
            ShowUpdatesStatus("Renseigne ta clé Groq pour vérifier les modèles.");
            return;
        }

        PanelConnexion.CheckUpdatesButton.IsEnabled = false;
        var label = PanelConnexion.CheckUpdatesButton.Content;
        PanelConnexion.CheckUpdatesButton.Content = "Vérification…";
        PanelConnexion.UpdatesPanel.Children.Clear();
        PanelConnexion.UpdatesStatus.Visibility = Visibility.Collapsed;

        try
        {
            var ids = await GroqModelsClient.FetchModelIdsAsync(
                _updateHttp, groqKey, System.Threading.CancellationToken.None, TimeSpan.FromSeconds(15));

            bool anyRow = false;
            var cleanupFallback = ModelCatalog.Find(ModelCatalog.DefaultGroqCleanupId)!;
            anyRow |= CheckOneModel("Transcription", _config.SttModel, isStt: true, ids, ModelCatalog.Stt[0],
                id => SetComboModel(PanelConnexion.SttCombo, id, ModelCatalog.Stt));
            anyRow |= CheckOneModel("Correction", _config.CleanupModel, isStt: false, ids, cleanupFallback,
                id => SetComboModel(PanelConnexion.CleanupCombo, id, ModelCatalog.Cleanup));
            foreach (var (id, usedBy) in ModelUpdateService.AssistantAndStyleUses(_config))
                anyRow |= CheckOneModel(usedBy, id, isStt: false, ids, cleanupFallback,
                    newId => ReplaceAssistantAndStyleModel(id, newId), catalogOnly: true);
            if (!anyRow) ShowUpdatesStatus("Tu es à jour ✓");
        }
        catch (OpenRouterException ex) { ShowUpdatesStatus(ex.Message); }
        catch { ShowUpdatesStatus("Vérification impossible pour le moment."); }
        finally
        {
            PanelConnexion.CheckUpdatesButton.IsEnabled = true;
            PanelConnexion.CheckUpdatesButton.Content = label;
        }
    }

    /// <summary>Vérifie un modèle chez Groq : disparu → propose le remplaçant du catalogue (s'il existe encore
    /// chez Groq) ; sinon, version plus récente de la même famille. Renvoie vrai si une ligne ou un message
    /// a été affiché. <paramref name="catalogOnly"/> : les listes de l'assistant et des styles ne proposent que les
    /// modèles du catalogue (et celui ajouté à la main), on n'y bascule donc vers rien d'autre.</summary>
    private bool CheckOneModel(string kind, string currentId, bool isStt, IReadOnlyList<string> ids, ModelInfo fallback,
        Action<string> apply, bool catalogOnly = false)
    {
        var bare = ModelUpdateService.GroqBareId(currentId, isStt);
        if (bare is not null && !ModelUpdateService.IsAvailable(bare, ids))
        {
            var fallbackBare = ModelUpdateService.GroqBareId(fallback.Id, isStt);
            if (fallbackBare is not null && ModelUpdateService.IsAvailable(fallbackBare, ids))
                AddUpdateRow($"{kind} : « {currentId} » n'existe plus chez Groq → {fallback.DisplayName}", fallback.Id, apply);
            else
                ShowUpdatesStatus("Ton modèle n'existe plus chez Groq et aucun remplaçant connu n'est disponible : mets Plume à jour (onglet Aide).");
            return true;
        }

        var newer = ModelUpdateService.FindNewer(currentId, ids)
            .FirstOrDefault(id => !catalogOnly || ModelCatalog.Find(id) is not null);
        if (newer is null) return false;
        AddUpdateRow($"{kind} : {newer}", newer, apply);
        return true;
    }

    /// <summary>Ligne de texte + bouton « Mettre à jour » (bascule le modèle en un clic).</summary>
    private void AddUpdateRow(string text, string newId, Action<string> apply)
    {
        var row = new System.Windows.Controls.Grid { Margin = new Thickness(2, 6, 0, 0) };
        row.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });

        var label = new System.Windows.Controls.TextBlock
        {
            Text = text,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (System.Windows.Media.Brush)FindResource("InkBrush")
        };
        System.Windows.Controls.Grid.SetColumn(label, 0);

        var btn = new System.Windows.Controls.Button
        {
            Content = "Mettre à jour",
            Height = 28,
            Margin = new Thickness(10, 0, 0, 0),
            Padding = new Thickness(12, 0, 12, 0),
            Style = (Style)FindResource("SecondaryButton")
        };
        System.Windows.Controls.Grid.SetColumn(btn, 1);
        btn.Click += (_, _) => ApplyModelUpdate(newId, apply, row);

        row.Children.Add(label);
        row.Children.Add(btn);
        PanelConnexion.UpdatesPanel.Children.Add(row);
    }

    /// <summary>Bascule le modèle (même écriture que le menu déroulant), persiste, et retire la ligne.</summary>
    private void ApplyModelUpdate(string newId, Action<string> apply, UIElement row)
    {
        apply(newId);
        Persist(); // relit les listes et les styles → config
        PanelConnexion.UpdatesPanel.Children.Remove(row);
        ShowUpdatesStatus("Modèle mis à jour ✓");
    }

    /// <summary>Remplace un modèle partout où l'assistant vocal et les styles l'utilisent. L'éditeur de style ouvert
    /// suit aussi, sinon il réécrirait l'ancien modèle à sa prochaine sauvegarde automatique ; un autre modèle choisi
    /// entre-temps dans l'éditeur est respecté.</summary>
    private void ReplaceAssistantAndStyleModel(string oldId, string newId)
    {
        var agentBox = PanelAssistant.AgentModelBox;
        var styleBox = PanelStyle.StyleModelBox;

        bool editorFollows = _editingStyle?.Model == oldId && ChosenModel(styleBox) == oldId;
        foreach (var row in _styles)
            if (row.Style.Model == oldId) row.Style.Model = newId;
        if (editorFollows) SelectModel(styleBox, newId);
        if (_config.AgentModel == oldId) SelectModel(agentBox, newId); // enregistre aussi (SelectionChanged)
    }

    private void ShowUpdatesStatus(string message)
    {
        PanelConnexion.UpdatesStatus.Text = message;
        PanelConnexion.UpdatesStatus.Visibility = Visibility.Visible;
    }

    /// <summary>Relit les modèles et le micro depuis la config. Nécessaire parce que l'onboarding (« Revoir la
    /// prise en main », ouvert PAR-DESSUS les Réglages) partage la même instance d'AppConfig et peut basculer
    /// CleanupModel vers un modèle Groq gratuit, ou changer le micro. Sans ce rafraîchissement, le combo resté
    /// périmé réécrasait la bascule au prochain Persist() — n'importe quel changement de réglage rebloquait alors
    /// la dictée.</summary>
    public void RefreshAfterOnboarding()
    {
        bool wasLoaded = _loaded;
        _loaded = false; // SelectedItem déclenche SelectionChanged → Persist() : parasite ici
        try
        {
            SetComboModel(PanelConnexion.SttCombo, _config.SttModel, ModelCatalog.Stt);
            SetComboModel(PanelConnexion.CleanupCombo, _config.CleanupModel, ModelCatalog.Cleanup);
            PopulateMicBox();
        }
        finally { _loaded = wasLoaded; }
        RefreshCleanupKeyHint(); // la clé demandée dépend du modèle de nettoyage, qui a pu changer
    }

    /// <summary>Pré-sélectionne le modèle connu, ou affiche l'id custom dans le champ éditable.</summary>
    private static void SetComboModel(System.Windows.Controls.ComboBox combo,
        string currentId, IReadOnlyList<ModelInfo> catalog)
    {
        var match = catalog.FirstOrDefault(m => m.Id == currentId);
        if (match is not null) combo.SelectedItem = match; // affiche le DisplayName (TextSearch.TextPath)
        else combo.Text = currentId;                       // id personnalisé saisi
    }

    /// <summary>Id à enregistrer pour une liste de modèles, voir <see cref="ModelCatalog.ResolveSelection"/>.</summary>
    private static string ResolveComboModel(System.Windows.Controls.ComboBox combo,
        IReadOnlyList<ModelInfo> catalog, string fallback)
        => ModelCatalog.ResolveSelection(combo.SelectedItem as ModelInfo, combo.Text, catalog, fallback);

    // --- Choix du modèle IA (styles + assistant vocal), voir ModelCatalog.Choices ---
    /// <summary>Remplit la liste pour le modèle enregistré et le sélectionne. À appeler avant d'abonner
    /// SelectionChanged : remplir la liste change la sélection.</summary>
    internal static void ShowModel(System.Windows.Controls.ComboBox combo, string? saved)
    {
        combo.Items.Clear();
        foreach (var c in ModelCatalog.Choices(saved)) combo.Items.Add(c);
        SelectModel(combo, saved);
    }

    /// <summary>Sélectionne un modèle déjà dans la liste ; sinon « Par défaut ».</summary>
    private static void SelectModel(System.Windows.Controls.ComboBox combo, string? id)
        => combo.SelectedItem = combo.Items.Cast<ModelChoice>().FirstOrDefault(c => c.Id == id) ?? combo.Items[0];

    /// <summary>Id du modèle choisi ; null = « Par défaut ».</summary>
    internal static string? ChosenModel(System.Windows.Controls.ComboBox combo) => (combo.SelectedItem as ModelChoice)?.Id;
}
