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

    public StyleMenuWindow(IReadOnlyList<SelectionStyle> styles, ScreenInfo screen, double anchorX, double anchorY, bool hasLastText)
    {
        InitializeComponent();

        AddItem("Assistant vocal", () => { CloseOnce(); AgentChosen?.Invoke(); }, VoiceGlyph);
        // Grisée tant qu'aucun texte n'a été produit (même règle que le menu tray).
        AddItem("Copier le dernier message", () => { CloseOnce(); CopyLastChosen?.Invoke(); }, CopyGlyph)
            .IsEnabled = hasLastText;
        AddSeparator();

        var (favs, others) = StyleService.MenuOrder(styles);
        foreach (var s in favs) AddStyle(s);
        if (favs.Count > 0 && others.Count > 0) AddSeparator();
        foreach (var s in others) AddStyle(s);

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
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) CloseOnce(); };
    }

    // Glyphes Segoe Fluent Icons/MDL2 (IconFont), dans une colonne de largeur fixe : tous les libellés sont alignés.
    private const string FavoriteGlyph = "\uE734", VoiceGlyph = "\uE720", CopyGlyph = "\uE8C8";

    private void AddStyle(SelectionStyle s)
        => AddItem(s.Name, () => { CloseOnce(); StyleChosen?.Invoke(s); }, s.IsFavorite ? FavoriteGlyph : null, s.WithVoice);

    private TextBlock MakeIcon(string glyph) => new()
    {
        Text = glyph,
        FontFamily = (FontFamily)FindResource("IconFont"),
        FontSize = 13,
        Foreground = (Brush)FindResource("SecondaryBrush"),
        VerticalAlignment = System.Windows.VerticalAlignment.Center
    };

    private Button AddItem(string text, Action onClick, string? icon = null, bool withVoice = false)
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

        var btn = new Button
        {
            Content = content,
            Style = (Style)FindResource("MenuItem") // survol lisible (voir StyleMenuWindow.xaml)
        };
        System.Windows.Automation.AutomationProperties.SetName(btn, withVoice ? text + " (avec voix)" : text); // contenu composé (icône + texte) : sans nom sinon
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
