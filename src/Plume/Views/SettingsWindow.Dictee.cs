using System.Collections.Generic;
using System.Windows.Input;
using Plume.Models;
using Plume.Services;

namespace Plume.Views;

/// <summary>Logique de l'onglet « Dictée » : raccourci (capture partagée avec celui de l'assistant), mode, micro, durée,
/// sons.</summary>
public partial class SettingsWindow
{
    private bool _capturingDictation; // capture du raccourci de dictée
    private bool _capturingAgent;
    private List<(string? Name, string Label)> _micChoices = new(); // même ordre que MicBox

    private void InitDictee()
    {
        RefreshDictationHotkeyButton();
        PanelDictee.DictationHotkeyButton.Click += (_, _) => StartDictationCapture();
        PreviewKeyDown += OnPreviewKeyDown;
        PanelDictee.ModeBox.SelectedIndex = _config.DictationMode == "hold" ? 1 : 0;
        PanelDictee.MaxDurationBox.SelectedIndex = MaxSecondsToIndex(_config.MaxListeningSeconds);
        PopulateMicBox();
        PanelDictee.TickSoundsBox.IsChecked = _config.TickSoundsEnabled;
        PopulateSoundCombo(PanelDictee.StartTickBox);
        PopulateSoundCombo(PanelDictee.EndTickBox);
        PanelDictee.StartTickBox.SelectedIndex = SoundComboIndex(_config.StartTickSound);
        PanelDictee.EndTickBox.SelectedIndex = SoundComboIndex(_config.EndTickSound);

        PanelDictee.ModeBox.SelectionChanged += (_, _) => Persist();
        PanelDictee.MaxDurationBox.SelectionChanged += (_, _) => Persist();
        PanelDictee.MicBox.SelectionChanged += (_, _) => Persist();
        PanelDictee.TickSoundsBox.Checked += (_, _) => Persist();
        PanelDictee.TickSoundsBox.Unchecked += (_, _) => Persist();
        PanelDictee.StartTickBox.SelectionChanged += (_, _) => Persist();
        PanelDictee.EndTickBox.SelectionChanged += (_, _) => Persist();
    }

    /// <summary>Remplit le menu « Micro » et sélectionne le micro enregistré, même débranché.</summary>
    private void PopulateMicBox()
    {
        _micChoices = AudioCaptureService.InputChoices(AudioCaptureService.ListInputDevices(), _config.InputDevice);
        PanelDictee.MicBox.Items.Clear();
        foreach (var c in _micChoices) PanelDictee.MicBox.Items.Add(c.Label);
        var saved = string.IsNullOrWhiteSpace(_config.InputDevice) ? null : _config.InputDevice;
        PanelDictee.MicBox.SelectedIndex = _micChoices.FindIndex(c => c.Name == saved);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_capturingDictation && !_capturingAgent) return;
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            // Touche modificatrice seule : Windows exige une touche normale en plus.
            var lbl = _capturingAgent ? PanelAssistant.AgentHotkeyError : PanelDictee.DictationHotkeyError;
            lbl.Text = "Ajoute une touche (lettre, chiffre, Espace, F1…) en plus des modificateurs.";
            return;
        }

        var mods = new List<string>();
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods.Add("Ctrl");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods.Add("Alt");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods.Add("Maj");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) mods.Add("Win");

        var candidate = new HotkeyConfig { Modifiers = mods, Key = key.ToString() };

        // Capture du raccourci de l'assistant vocal (V4-C).
        if (_capturingAgent)
        {
            _capturingAgent = false;
            if (!HotkeyParser.TryParse(candidate, out _, out _, out var aerr))
            {
                PanelAssistant.AgentHotkeyError.Text = aerr;
                RefreshAgentHotkeyButton();
                return;
            }
            if (_config.Hotkey is not null && SameHotkey(_config.Hotkey, candidate))
            {
                PanelAssistant.AgentHotkeyError.Text = "Ce raccourci est déjà utilisé par la dictée.";
                RefreshAgentHotkeyButton();
                return;
            }
            _config.AgentHotkey = candidate;
            RefreshAgentHotkeyButton();
            PanelAssistant.AgentHotkeyError.Text = "";
            Persist();
            return;
        }

        // Capture du raccourci de dictée.
        _capturingDictation = false;
        if (!HotkeyParser.TryParse(candidate, out _, out _, out var derr))
        {
            PanelDictee.DictationHotkeyError.Text = derr;
            RefreshDictationHotkeyButton();
            return;
        }
        // Conflit avec le raccourci de l'assistant vocal ?
        if (_config.AgentHotkey is not null && SameHotkey(_config.AgentHotkey, candidate))
        {
            PanelDictee.DictationHotkeyError.Text = "Ce raccourci est déjà utilisé par l'assistant vocal.";
            RefreshDictationHotkeyButton();
            return;
        }
        _config.Hotkey = candidate;
        RefreshDictationHotkeyButton();
        PanelDictee.DictationHotkeyError.Text = "";
        Persist();
    }

    private void RefreshDictationHotkeyButton()
        => PanelDictee.DictationHotkeyButton.Content = HotkeyParser.Describe(_config.Hotkey);

    private void StartDictationCapture()
    {
        CancelHotkeyCapture(); // une seule capture à la fois, sinon la touche suivante serait avalée
        _capturingDictation = true;
        PanelDictee.DictationHotkeyButton.Content = "Appuie sur la combinaison…";
        PanelDictee.DictationHotkeyError.Text = "";
    }

    /// <summary>Abandonne la capture en cours (autre raccourci, changement d'onglet) : le bouton réaffiche le
    /// raccourci enregistré.</summary>
    private void CancelHotkeyCapture()
    {
        if (_capturingDictation)
        {
            _capturingDictation = false;
            RefreshDictationHotkeyButton();
            PanelDictee.DictationHotkeyError.Text = "";
        }
        if (_capturingAgent)
        {
            _capturingAgent = false;
            RefreshAgentHotkeyButton();
            PanelAssistant.AgentHotkeyError.Text = "";
        }
    }

    private static bool SameHotkey(HotkeyConfig a, HotkeyConfig b)
        => HotkeyParser.TryParse(a, out var ma, out var va, out _)
        && HotkeyParser.TryParse(b, out var mb, out var vb, out _)
        && ma == mb && va == vb;

    /// <summary>Durées d'écoute proposées (s) ; l'ordre suit les items du menu « Durée max ».</summary>
    private static readonly int[] MaxDurations = { 30, 60, 120, 300 };

    /// <summary>Index du menu → secondes (repli sur 60 s si index hors plage).</summary>
    private static int IndexToMaxSeconds(int index)
        => index >= 0 && index < MaxDurations.Length ? MaxDurations[index] : 60;

    /// <summary>Secondes → index du menu (repli sur 60 s si valeur non proposée).</summary>
    private static int MaxSecondsToIndex(int seconds)
    {
        var idx = System.Array.IndexOf(MaxDurations, seconds);
        return idx >= 0 ? idx : 1; // 1 = 60 s
    }

    // --- Choix du son (tops début/fin d'écoute, V8-K) ---
    private static void PopulateSoundCombo(System.Windows.Controls.ComboBox combo)
    {
        combo.Items.Clear();
        foreach (var s in SoundCatalog.All) combo.Items.Add(s.DisplayName);
    }

    /// <summary>Index du combo pour un id de son. Id absent/inconnu → 0 (« Aucun »).</summary>
    private static int SoundComboIndex(string? id)
    {
        for (int i = 0; i < SoundCatalog.All.Count; i++)
            if (SoundCatalog.All[i].Id == id) return i;
        return 0;
    }

    /// <summary>Id de son depuis l'index du combo. Index hors bornes → <see cref="SoundCatalog.None"/>.</summary>
    private static string SoundComboId(int index)
        => (index < 0 || index >= SoundCatalog.All.Count) ? SoundCatalog.None : SoundCatalog.All[index].Id;
}
