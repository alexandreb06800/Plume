using System.Runtime.InteropServices;
using System.Windows.Threading;
using Plume.Models;

namespace Plume.Services;

/// <summary>Issue d'un collage. Tout sauf <see cref="Pasted"/> = rien n'a été inséré.</summary>
public enum PasteResult { Pasted, EmptyText, ClipboardBusy, TargetLost, TargetElevated }

/// <summary>Insère du texte au curseur via presse-papiers + Ctrl+V, puis restaure le presse-papiers.</summary>
public class InsertionService
{
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_V = 0x56;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion U; }

    // L'union doit avoir la taille du plus gros membre (MOUSEINPUT) sinon
    // sizeof(INPUT) est faux et SendInput rejette l'appel (retourne 0).
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg; public ushort wParamL; public ushort wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(IntPtr token, int infoClass, out int info, int size, out int needed);

    /// <summary>Raison d'un échec de collage, en une phrase pour l'utilisateur. Pur et testable.</summary>
    public static string FailureReason(PasteResult result) => result switch
    {
        PasteResult.EmptyText => "Texte vide : rien à insérer.",
        PasteResult.TargetLost => "Fenêtre d'origine fermée ou inaccessible : texte non inséré.",
        PasteResult.TargetElevated => "Windows interdit le collage dans une fenêtre ouverte en administrateur : texte non inséré.",
        _ => "Presse-papiers indisponible : texte non inséré.",
    };

    /// <summary>Colle `text` au curseur en préservant le presse-papiers courant (voir <see cref="PasteAndRestore"/>).</summary>
    public PasteResult Paste(string text, IntPtr targetWindow)
    {
        if (string.IsNullOrEmpty(text)) return PasteResult.EmptyText;
        if (!ClipboardSnapshot.WaitUntilFree()) return PasteResult.ClipboardBusy; // avant la sauvegarde : voir Capture
        // Sauvegarde du presse-papiers courant (texte, image ou fichiers), puis collage en le restaurant ensuite.
        var previous = ClipboardSnapshot.Capture();
        return PasteAndRestore(text, targetWindow, previous);
    }

    /// <summary>Fins de ligne Windows (CRLF), attendues dans le presse-papiers : les anciens champs de saisie
    /// ignorent un LF seul et colleraient tout sur une ligne. Un CRLF déjà présent n'est pas doublé. Pur et testable.</summary>
    public static string ToWindowsLineEnds(string text) => text.Replace("\r\n", "\n").Replace("\n", "\r\n");

    /// <summary>Colle `text` au curseur (presse-papiers + Ctrl+V), puis restaure le presse-papiers vers
    /// `restoreTo` (ou le vide si null). Utilisé par la reformulation, qui doit restaurer le presse-papiers
    /// INITIAL (et non la sélection capturée juste avant).
    /// Ctrl+V n'est envoyé que si `targetWindow` est vraiment au premier plan (<c>IntPtr.Zero</c> = pas de cible
    /// connue, collage dans la fenêtre active). Le résultat dit pourquoi rien n'a été collé, le cas échéant.</summary>
    // Restauration en attente (timer de 400 ms pas encore écoulé). Tout vit sur le thread UI
    // (appels du contrôleur + Tick du DispatcherTimer) : aucun verrou nécessaire.
    private DispatcherTimer? _restoreTimer;
    private ClipboardSnapshot? _pendingRestore;

    public PasteResult PasteAndRestore(string text, IntPtr targetWindow, ClipboardSnapshot? restoreTo)
    {
        if (string.IsNullOrEmpty(text)) return PasteResult.EmptyText;
        // Fenêtre administrateur : Windows jette notre Ctrl+V sans aucune erreur, autant le dire tout de suite.
        if (IsBlockedByElevation(targetWindow)) return PasteResult.TargetElevated;

        // Deux opérations enchaînées en < 400 ms : la restauration précédente n'a pas encore eu lieu, donc
        // l'instantané `restoreTo` capturé par l'opération courante contient encore le TEXTE INSÉRÉ par la
        // précédente — pas le presse-papiers de l'utilisateur. On reprend l'instantané en attente (le vrai)
        // et on annule l'ancien timer, qui aurait sinon écrasé le collage en cours à mi-chemin.
        var inherited = _pendingRestore;
        if (inherited is not null)
        {
            _restoreTimer?.Stop();
            _restoreTimer = null;
            _pendingRestore = null;
            restoreTo = inherited;
        }

        // Marqué comme transitoire : la dictée n'a pas sa place dans l'historique du presse-papiers (Win+V)
        // ni dans le presse-papiers infonuagique, même si elle n'y reste que le temps du Ctrl+V.
        try { ClipboardSnapshot.SetTextExcludedFromHistory(ToWindowsLineEnds(text)); }
        catch
        {
            // Presse-papiers verrouillé : rien n'a été modifié. Ne pas perdre une restauration héritée —
            // le presse-papiers contient encore le texte de l'opération précédente, à restaurer quand même.
            if (inherited is not null) ArmRestore(inherited);
            return PasteResult.ClipboardBusy;
        }

        // Cible absente du premier plan : ne rien envoyer, Ctrl+V partirait dans une autre fenêtre.
        bool sent = FocusWindow(targetWindow) && SendCtrlV() > 0;

        // Restauration différée pour laisser l'app cible consommer le collage.
        ArmRestore(restoreTo ?? ClipboardSnapshot.Empty());
        return sent ? PasteResult.Pasted : PasteResult.TargetLost;
    }

    /// <summary>Programme la restauration du presse-papiers dans 400 ms. Une insertion plus récente
    /// peut la reprendre à son compte entre-temps (voir `_pendingRestore` dans PasteAndRestore).
    /// Presse-papiers verrouillé à l'échéance : nouvel essai toutes les 400 ms (~10 s au plus), sans figer
    /// l'interface — abandonner perdrait définitivement le contenu de l'utilisateur.</summary>
    private void ArmRestore(ClipboardSnapshot snapshot)
    {
        _restoreTimer?.Stop();
        _pendingRestore = snapshot;
        int attempts = 0;
        var timer = _restoreTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        timer.Tick += (_, _) =>
        {
            if (_restoreTimer != timer) { timer.Stop(); return; } // une insertion plus récente a repris la restauration à son compte
            if (!snapshot.Restore() && ++attempts < 25) return;
            timer.Stop();
            _restoreTimer = null;
            _pendingRestore = null;
        };
        timer.Start();
    }

    /// <summary>Restauration impossible tout de suite (presse-papiers verrouillé) : la programme. Une restauration
    /// déjà en attente est gardée, c'est elle qui détient le vrai contenu de l'utilisateur.</summary>
    public void RestoreLater(ClipboardSnapshot snapshot) => ArmRestore(_pendingRestore ?? snapshot);

    /// <summary>Redonne le focus à la fenêtre cible (AttachThreadInput lève la restriction SetForegroundWindow).
    /// Utilisé avant le collage, et avant une capture de sélection (Ctrl+C synthétique) déclenchée depuis
    /// une fenêtre qui n'a pas le focus (ex. menu de la pastille). Ne lève jamais.
    /// Retourne <c>true</c> si la cible est bien au premier plan (ou si aucune cible n'est donnée). Aucune attente
    /// quand elle y est déjà ou y passe tout de suite ; ~100 ms au pire, seulement avant de conclure à un échec.</summary>
    public bool FocusWindow(IntPtr targetWindow)
    {
        if (targetWindow == IntPtr.Zero) return true;
        try
        {
            if (IsReady(targetWindow)) return true; // déjà au premier plan
            if (!IsWindow(targetWindow)) return false;

            BringToFront(targetWindow, GetWindowThreadProcessId(targetWindow, out _));
            if (IsReady(targetWindow)) return true;

            // Refus de Windows : second essai rattaché à la fenêtre active, qui a le droit de céder le premier plan.
            BringToFront(targetWindow, GetWindowThreadProcessId(GetForegroundWindow(), out _));
            for (int waited = 0; waited < 100; waited += 10)
            {
                if (IsReady(targetWindow)) return true;
                Thread.Sleep(10);
            }
            return IsReady(targetWindow);
        }
        catch { return false; /* jamais de crash sur la restauration du focus */ }
    }

    private static bool IsReady(IntPtr window) => GetForegroundWindow() == window && !IsIconic(window);

    private static void BringToFront(IntPtr window, uint attachTo)
    {
        uint currentThread = GetCurrentThreadId();
        bool attached = attachTo != 0 && attachTo != currentThread && AttachThreadInput(currentThread, attachTo, true);
        try { SetForegroundWindow(window); }
        finally { if (attached) AttachThreadInput(currentThread, attachTo, false); }
    }

    /// <summary>True si la fenêtre appartient à un programme lancé en administrateur alors que Plume ne l'est pas.
    /// Dans le doute (processus illisible) : false, on tente le collage. Quelques microsecondes.</summary>
    private static bool IsBlockedByElevation(IntPtr window)
    {
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000, TOKEN_QUERY = 0x0008;
        const int TokenElevation = 20;
        if (window == IntPtr.Zero || Environment.IsPrivilegedProcess) return false;
        GetWindowThreadProcessId(window, out var pid);
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return false;
        try
        {
            if (!OpenProcessToken(process, TOKEN_QUERY, out var token)) return false;
            try { return GetTokenInformation(token, TokenElevation, out int elevated, sizeof(int), out _) && elevated != 0; }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }

    private static uint SendCtrlV()
    {
        var inputs = new INPUT[]
        {
            Key(VK_CONTROL, false),
            Key(VK_V, false),
            Key(VK_V, true),
            Key(VK_CONTROL, true),
        };
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT Key(ushort vk, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = up ? KEYEVENTF_KEYUP : 0 } }
    };
}
