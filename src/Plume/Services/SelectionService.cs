using System.Runtime.InteropServices;
using Plume.Models;

namespace Plume.Services;

/// <summary>Texte capturé depuis la sélection active.</summary>
public sealed class CapturedSelection
{
    public string? Text { get; init; } // null/vide = aucune sélection
    public bool ClipboardBusy { get; init; } // presse-papiers verrouillé : rien n'a été lu ni écrit
}

/// <summary>
/// Capture la sélection courante via Ctrl+C, en distinguant « aucune sélection » d'un vrai contenu
/// grâce à un sentinel : on écrit un marqueur dans le presse-papiers, on envoie Ctrl+C, puis on relit.
/// Si le presse-papiers vaut encore le sentinel, Ctrl+C n'a rien copié → aucune sélection.
/// </summary>
public class SelectionService
{
    private readonly Action<ClipboardSnapshot> _restoreLater;

    /// <param name="restoreLater">Appelé si le presse-papiers est verrouillé au moment de le restaurer.</param>
    public SelectionService(Action<ClipboardSnapshot> restoreLater) => _restoreLater = restoreLater;

    private const string Sentinel = "PLUME_SENTINEL";
    private const int PollMs = 30;
    private const int TimeoutMs = 600;

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_C = 0x43;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion U; }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT { public uint uMsg; public ushort wParamL; public ushort wParamH; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    /// <summary>Décide du résultat de la capture : null si le presse-papiers n'a pas changé
    /// (= aucune sélection), sinon le texte copié. Pur et testable.</summary>
    public static string? InterpretCapture(string sentinel, string? clipboardAfter)
    {
        if (string.IsNullOrEmpty(clipboardAfter)) return null;
        if (clipboardAfter == sentinel) return null;
        return clipboardAfter;
    }

    /// <summary>Capture la sélection de la fenêtre au premier plan. Ne lève jamais. Rend le presse-papiers
    /// à l'utilisateur dès la sélection lue : ce qu'il copie pendant que le style écoute ou travaille est à lui,
    /// l'appelant n'a donc rien à restaurer et colle le résultat comme une dictée.
    /// Async non-bloquant : `await Task.Delay` entre les lectures → le thread UI ne gèle jamais (l'overlay
    /// reste fluide). À appeler SUR le thread UI (le presse-papiers WPF exige le thread STA).</summary>
    public async Task<CapturedSelection> CaptureSelectionAsync()
    {
        if (!ClipboardSnapshot.WaitUntilFree()) return new CapturedSelection { ClipboardBusy = true };
        var original = ClipboardSnapshot.Capture();

        try { ClipboardSnapshot.SetTextExcludedFromHistory(Sentinel); }
        catch { return new CapturedSelection { ClipboardBusy = true }; }

        SendCtrlC();

        string? after = Sentinel;
        int waited = 0;
        while (waited < TimeoutMs)
        {
            await Task.Delay(PollMs); // non-bloquant : rend la main au message loop UI
            waited += PollMs;
            if (!ClipboardSnapshot.WaitUntilFree(0)) continue; // l'app est en train d'écrire : relire au tour suivant
            try { after = Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { after = Sentinel; }
            // Vide ou illisible = l'app n'a pas fini d'écrire (elle vide avant de remplir) : conclure « aucune
            // sélection » ferait insérer le résultat d'un style vocal par-dessus le texte sélectionné.
            if (!string.IsNullOrEmpty(after) && after != Sentinel) break; // l'app a écrit la sélection
        }

        // Presse-papiers verrouillé : restauration confiée à `restoreLater`, reprise par le collage du résultat
        // si elle est encore en attente à ce moment-là.
        if (!original.Restore()) _restoreLater(original);

        return new CapturedSelection { Text = InterpretCapture(Sentinel, after) };
    }

    private static void SendCtrlC()
    {
        var inputs = new INPUT[]
        {
            Key(VK_CONTROL, false),
            Key(VK_C, false),
            Key(VK_C, true),
            Key(VK_CONTROL, true),
        };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT Key(ushort vk, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = up ? KEYEVENTF_KEYUP : 0 } }
    };
}
