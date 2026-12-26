using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Plume.Models;
using Plume.Services;

namespace Plume.Views;

/// <summary>Fenêtre des Réglages : chrome commun (barre latérale, pied « Enregistré automatiquement »,
/// agrégation de la config) et délégation à un onglet par <see cref="Views.SettingsPanels"/> UserControl
/// (sept onglets). La logique propre à chaque onglet vit dans le fichier partiel correspondant (Dictee,
/// Dictionnaire, Styles, Assistant, Pastille, Connexion, Aide), qui référence
/// les éléments nommés du panneau via le champ généré (ex. <c>PanelConnexion.SttCombo</c>, modificateur par
/// défaut <c>internal</c>, même assembly).</summary>
public partial class SettingsWindow : Window
{
    private readonly ConfigService _configService;
    private readonly AppConfig _config;
    private readonly Action<AppConfig> _onSaved;
    private readonly UIElement[] _panels; // même ordre que NavList

    private bool _loaded; // vrai une fois l'UI initialisée : empêche les sauvegardes pendant le chargement
    private Dictionary<string, DayUsage>? _days; // lu paresseusement à l'ouverture (jamais au boot)

    public SettingsWindow(ConfigService configService, AppConfig config, Action<AppConfig> onSaved)
    {
        InitializeComponent();
        AppLogo.Apply(this); // icône de fenêtre (barre des tâches / titre)

        SourceInitialized += (_, _) =>
        {
            var theme = ((App)Application.Current).Theme;
            Services.DarkTitleBar.Apply(this, theme?.CurrentDark ?? false);
            if (theme is not null)
            {
                Action<bool> onChanged = dark => Dispatcher.Invoke(() => Services.DarkTitleBar.Apply(this, dark));
                theme.Changed += onChanged;
                Closed += (_, _) => theme.Changed -= onChanged;
            }
        };

        // Petit écran ou forte échelle : la fenêtre (760 de haut) ne doit jamais dépasser la zone de travail.
        Loaded += (_, _) => ScreenMetrics.KeepInWorkArea(new System.Windows.Interop.WindowInteropHelper(this).Handle);

        _configService = configService;
        _config = config;
        _onSaved = onSaved;

        InitDictee();
        InitDictionnaire();
        InitStyles();
        InitAssistant();
        InitPastille();
        InitConnexion();
        InitAide();
        if (_configService.SavesSuspended) ShowSaveStatus(saved: false);

        // Navigation sidebar → bascule des panneaux ; chaque onglet s'ouvre en haut de page.
        _panels = new UIElement[] { PanelDictee, PanelDico, PanelStyle, PanelAssistant, PanelPastille, PanelConnexion, PanelAide };
        NavList.SelectionChanged += (_, _) =>
        {
            CancelHotkeyCapture(); // sinon les touches tapées dans l'autre onglet seraient avalées
            for (int i = 0; i < _panels.Length; i++)
                _panels[i].Visibility = i == NavList.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
            PageScroll.ScrollToTop();
        };

        // Statistiques (pied de sidebar : temps gagné + détail, selon la période choisie).
        RefreshSideStats();
        PeriodWeek.Checked += (_, _) => RefreshSideStats();
        PeriodMonth.Checked += (_, _) => RefreshSideStats();
        PeriodTotal.Checked += (_, _) => RefreshSideStats();

        _loaded = true;
    }

    /// <summary>Écrit l'état courant de l'UI dans `_config` (sans effet de bord ni fermeture).
    /// N'intègre PAS un brouillon non validé dans les profils.</summary>
    private void BuildConfigFromUi()
    {
        // En édition avec une saisie → nouvelle clé ; sinon on conserve la clé existante.
        if (PanelConnexion.ApiKeyEditPanel.Visibility == Visibility.Visible && !string.IsNullOrWhiteSpace(PanelConnexion.ApiKeyBox.Password))
            _config.OpenRouterApiKey = PanelConnexion.ApiKeyBox.Password;
        if (PanelConnexion.GroqKeyEditPanel.Visibility == Visibility.Visible && !string.IsNullOrWhiteSpace(PanelConnexion.GroqKeyBox.Password))
            _config.GroqApiKey = PanelConnexion.GroqKeyBox.Password;
        _config.SttModel = ResolveComboModel(PanelConnexion.SttCombo, ModelCatalog.Stt, _config.SttModel);
        _config.CleanupModel = ResolveComboModel(PanelConnexion.CleanupCombo, ModelCatalog.Cleanup, _config.CleanupModel);
        _config.StartWithWindows = PanelPastille.StartupBox.IsChecked == true;
        _config.DictationMode = PanelDictee.ModeBox.SelectedIndex == 1 ? "hold" : "toggle";
        _config.MaxListeningSeconds = IndexToMaxSeconds(PanelDictee.MaxDurationBox.SelectedIndex);
        _config.AgentEnabled = PanelAssistant.AgentEnabledBox.IsChecked == true;
        _config.AgentModel = ChosenModel(PanelAssistant.AgentModelBox); // modèle de l'assistant vocal (null = global)
        // _config.AgentHotkey est déjà posé par la capture / Effacer.
        _config.ThemeMode = PanelPastille.ThemeBox.SelectedIndex switch { 1 => "light", 2 => "dark", _ => "auto" };
        if (PanelDictee.MicBox.SelectedIndex >= 0) _config.InputDevice = _micChoices[PanelDictee.MicBox.SelectedIndex].Name;
        _config.Vocabulary = PanelDico.Vocabulary.ToList();
        _config.Replacements = PanelDico.GetReplacementRules();
        _config.LineBreakCommandsEnabled = PanelDico.LineBreakCommandsEnabled;

        _config.DictationPrompt = PanelConnexion.DictationPromptBox.Text;
        _config.DictationTemperature = PanelConnexion.DictationTempSlider.Value;
        _config.ShowBadge = PanelPastille.ShowBadgeBox.IsChecked == true;
        _config.BadgeOnAllScreens = PanelPastille.BadgeScreensBox.SelectedIndex != 1;
        _config.TickSoundsEnabled = PanelDictee.TickSoundsBox.IsChecked == true;
        _config.StartTickSound = SoundComboId(PanelDictee.StartTickBox.SelectedIndex);
        _config.EndTickSound = SoundComboId(PanelDictee.EndTickBox.SelectedIndex);
        _config.DiagnosticsLogEnabled = PanelAide.DiagLogBox.IsChecked == true;
        // Les styles vivent dans _styles ; ne pas y reporter le brouillon non enregistré.
        _config.SelectionStyles = _styles
            .Where(r => _draftStyle is null || r.Style.Id != _draftStyle.Id)
            .Select(r => r.Style).ToList();
    }

    /// <summary>Sauvegarde immédiate : état UI → config → disque → notification. Ne ferme jamais.</summary>
    private void Persist()
    {
        if (!_loaded) return; // ignore les événements déclenchés pendant l'initialisation
        BuildConfigFromUi();
        try { StartupService.SetEnabled(_config.StartWithWindows, Environment.ProcessPath ?? ""); }
        catch { /* registre indisponible : on ne bloque jamais */ }
        ShowSaveStatus(_configService.TrySave(_config));
        _onSaved(_config);
        RefreshCleanupKeyHint();
    }

    /// <summary>Pied de fenêtre : dit si le dernier changement est sur le disque ou seulement en mémoire.</summary>
    private void ShowSaveStatus(bool saved)
    {
        SaveStatus.Text = saved ? "Enregistré automatiquement"
            : _configService.SavesSuspended ? "Non enregistré : fichier de réglages occupé au démarrage. Relance Plume."
            : "Échec de l'enregistrement : ce changement sera perdu à la fermeture de Plume.";
        SaveStatus.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty,
            saved ? "TertiaryBrush" : "ErrorBrush");
    }

    /// <summary>Rafraîchit le pied de sidebar (temps gagné + détail) selon la période choisie (Sem/Mois/Tot).
    /// « Tot » utilise les cumuls historiques (`_config.Stats`, instantané) ; Sem/Mois lisent le fichier
    /// d'usage journalier (chargé une seule fois par ouverture des Réglages).</summary>
    private void RefreshSideStats()
    {
        _days ??= DailyUsageService.Load();
        long dict, words;
        if (PeriodTotal.IsChecked == true)
        {
            dict = _config.Stats.DictationCount;   // cumuls historiques : instantané, zéro migration
            words = _config.Stats.WordCount;
        }
        else
        {
            var from = PeriodWeek.IsChecked == true ? DateTime.Today.AddDays(-6) : DateTime.Today.AddDays(-29);
            (dict, words) = DailyUsageService.Sum(_days, from, DateTime.Today);
        }
        SideStatTime.Text = UsageStatsService.FormatTimeSaved(words);
        SideStatDetail.Text = $"{dict:N0} dictée{(dict > 1 ? "s" : "")} · {words:N0} mot{(words > 1 ? "s" : "")}";
    }
}
