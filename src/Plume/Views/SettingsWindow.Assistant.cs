using Plume.Services;

namespace Plume.Views;

/// <summary>Logique de l'onglet « Assistant vocal » : activation, raccourci, modèle.</summary>
public partial class SettingsWindow
{
    private void InitAssistant()
    {
        PanelAssistant.AgentEnabledBox.IsChecked = _config.AgentEnabled;
        RefreshAgentHotkeyButton();
        ShowModel(PanelAssistant.AgentModelBox, _config.AgentModel);
        PanelAssistant.AgentEnabledBox.Checked += (_, _) => Persist();
        PanelAssistant.AgentEnabledBox.Unchecked += (_, _) => Persist();
        PanelAssistant.AgentModelBox.SelectionChanged += (_, _) => Persist();
        PanelAssistant.AgentHotkeyButton.Click += (_, _) => StartAgentCapture();
        PanelAssistant.AgentHotkeyClearButton.Click += (_, _) => ClearAgentHotkey();
    }

    private void RefreshAgentHotkeyButton()
        => PanelAssistant.AgentHotkeyButton.Content = _config.AgentHotkey is null ? "Aucun" : HotkeyParser.Describe(_config.AgentHotkey);

    private void StartAgentCapture()
    {
        CancelHotkeyCapture();
        _capturingAgent = true;
        PanelAssistant.AgentHotkeyButton.Content = "Appuie sur la combinaison…";
        PanelAssistant.AgentHotkeyError.Text = "";
    }

    private void ClearAgentHotkey()
    {
        _capturingAgent = false;
        _config.AgentHotkey = null;
        RefreshAgentHotkeyButton();
        PanelAssistant.AgentHotkeyError.Text = "";
        Persist(); // le raccourci agent vit dans _config (pas dans un brouillon) → persister tout de suite
    }
}
