using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Plume.Models;
using Plume.Services;
// Alias locaux : lève l'ambiguïté WPF / WinForms (ImplicitUsings + UseWindowsForms importent les deux),
// cf. GlobalUsings.cs pour Application/Clipboard/MessageBox — ceux-ci sont propres à cette fenêtre.
using Button = System.Windows.Controls.Button;
using Border = System.Windows.Controls.Border;
using Brushes = System.Windows.Media.Brushes;
using Brush = System.Windows.Media.Brush;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;

namespace Plume.Views;

public partial class StyleMenuWindow : Window
{
    public event Action? AgentChosen;
    public event Action<SelectionStyle>? StyleChosen;
    public event Action? CopyLastChosen;
    public event Action? RetryChosen;
    public event Action? SettingsChosen;

    // Empêche un double Close() : un clic appelle Close(), ce qui désactive la fenêtre et déclenche
    // Deactivated → Close() une 2e fois pendant la fermeture (InvalidOperationException « Window en cours
    // de fermeture »). Toutes les fermetures passent par CloseOnce() (idempotent).
    private bool _closing;

    public void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }

    public StyleMenuWindow(IReadOnlyList<SelectionStyle> styles, ScreenInfo screen, double anchorX, double anchorY,
                           bool hasLastText, bool agentEnabled, bool canRetry)
    {
        InitializeComponent();

        // En tête, et absente s'il n'y a rien à renvoyer (transcription ratée il y a moins de 10 minutes).
        if (canRetry)
        {
            AddItem("Réessayer la dernière dictée", () => { CloseOnce(); RetryChosen?.Invoke(); }, RetryGlyph);
            AddSeparator();
        }

        var (favs, others) = StyleService.MenuOrder(styles);
        foreach (var s in favs) AddStyle(s);
        if (favs.Count > 0 && others.Count > 0) AddSeparator();
        foreach (var s in others) AddStyle(s);
        if (favs.Count + others.Count > 0) AddSeparator();

        if (agentEnabled) AddItem("Assistant vocal", () => { CloseOnce(); AgentChosen?.Invoke(); }, VoiceGlyph);
        // Grisée tant qu'aucun texte n'a été produit (même règle que le menu tray).
        AddItem("Copier le dernier texte", () => { CloseOnce(); CopyLastChosen?.Invoke(); }, CopyGlyph)
            .IsEnabled = hasLastText;
        AddItem("Réglages", () => { CloseOnce(); SettingsChosen?.Invoke(); }, SettingsGlyph);

        // Positionnement : ancré près de la pastille, borné à la zone de travail de SON écran (V8-J :
        // plusieurs pastilles, une par écran — SystemParameters.WorkArea ne donnerait que l'écran principal).
        Loaded += (_, _) =>
        {
            // anchorX/anchorY sont en DIP de l'écran de la pastille : zone de travail convertie en DIP aussi,
            // sinon le menu s'ouvre décalé (voire hors écran) sur un écran à 125/150 %.
            var (l, t, w, h) = ScreenMetrics.WorkAreaDip(screen);
            var x = Math.Min(anchorX, l + w - ActualWidth - 4);
            var y = Math.Min(anchorY - ActualHeight, t + h - ActualHeight - 4);
            if (y < t) y = t + 4;
            ScreenMetrics.MoveToDip(new System.Windows.Interop.WindowInteropHelper(this).Handle, screen, x, y);
            Activate();
        };
        Deactivated += (_, _) => CloseOnce();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { CloseOnce(); return; }
            if (DigitIndex(e.Key) < 0 || (Keyboard.Modifiers & ~ModifierKeys.Shift) != 0) return;
            _digitKey = e.Key;
            e.Handled = true;
        };
        // Le style part au relâchement de toutes les touches : encore enfoncé, le chiffre se répéterait dans le
        // document et remplacerait la sélection ; Maj transformerait le Ctrl+C de la capture en Ctrl+Maj+C.
        PreviewKeyUp += (_, _) =>
        {
            if (_digitKey is not { } key || Keyboard.IsKeyDown(key) || Keyboard.Modifiers != ModifierKeys.None) return;
            _digitKey = null;
            if (DigitIndex(key) < _numbered.Count) Choose(_numbered[DigitIndex(key)]);
        };
    }

    private readonly List<SelectionStyle> _numbered = new(); // styles 1 à 9, dans l'ordre affiché
    private Key? _digitKey; // chiffre appuyé, pas encore relâché

    /// <summary>Rang (0 à 8) désigné par une touche 1 à 9, ou -1. Rangée du haut : le code de touche est celui du
    /// chiffre même en AZERTY, avec ou sans Maj. Pur et testable.</summary>
    public static int DigitIndex(Key key) => key switch
    {
        >= Key.D1 and <= Key.D9 => key - Key.D1,
        >= Key.NumPad1 and <= Key.NumPad9 => key - Key.NumPad1,
        _ => -1
    };

    private void Choose(SelectionStyle s) { CloseOnce(); StyleChosen?.Invoke(s); }

    // Glyphes Segoe Fluent Icons/MDL2 (IconFont), dans une colonne de largeur fixe : tous les libellés sont alignés.
    private const string FavoriteGlyph = "\uE734", VoiceGlyph = "\uE720", CopyGlyph = "\uE8C8", SettingsGlyph = "\uE713",
        RetryGlyph = "\uE72C";

    private void AddStyle(SelectionStyle s)
    {
        if (_numbered.Count < 9) _numbered.Add(s);
        int rank = _numbered.IndexOf(s) + 1; // 0 au-delà du neuvième : pas de chiffre
        AddItem(s.Name, () => Choose(s), s.IsFavorite ? FavoriteGlyph : null, s.WithVoice, rank);
    }

    private TextBlock MakeIcon(string glyph) => new()
    {
        Text = glyph,
        FontFamily = (FontFamily)FindResource("IconFont"),
        FontSize = 13,
        Foreground = (Brush)FindResource("SecondaryBrush"),
        VerticalAlignment = System.Windows.VerticalAlignment.Center
    };

    private Button AddItem(string text, Action onClick, string? icon = null, bool withVoice = false, int digit = 0)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        var lead = MakeIcon(icon ?? "");
        lead.Width = 24;
        content.Children.Add(lead);
        content.Children.Add(new TextBlock { Text = text, VerticalAlignment = System.Windows.VerticalAlignment.Center });
        if (withVoice) // ce style écoute une instruction
        {
            var mic = MakeIcon(VoiceGlyph);
            mic.Margin = new Thickness(8, 0, 0, 0);
            content.Children.Add(mic);
        }

        var line = new DockPanel();
        if (digit > 0)
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(16, 0, 0, 0),
                Background = (Brush)FindResource("IconBoxBrush"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Child = new TextBlock { Text = digit.ToString(), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("SecondaryBrush") }
            };
            DockPanel.SetDock(box, Dock.Right);
            line.Children.Add(box);
        }
        line.Children.Add(content);

        var btn = new Button
        {
            Content = line,
            Style = (Style)FindResource("MenuItem") // survol lisible (voir StyleMenuWindow.xaml)
        };
        System.Windows.Automation.AutomationProperties.SetName(btn, withVoice ? text + " (avec voix)" : text); // contenu composé (icône + texte) : sans nom sinon
        if (digit > 0) System.Windows.Automation.AutomationProperties.SetAcceleratorKey(btn, digit.ToString());
        btn.Click += (_, _) => onClick();
        ItemsHost.Children.Add(btn);
        return btn;
    }

    private void AddSeparator()
        => ItemsHost.Children.Add(new Border
        {
            Height = 1,
            Background = (Brush)FindResource("HairlineBrush"),
            Margin = new Thickness(8, 4, 8, 4)
        });
}
