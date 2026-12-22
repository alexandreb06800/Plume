using System.Runtime.InteropServices;

namespace Plume.Services;

/// <summary>Trouve la fenêtre d'application où l'utilisateur travaille, même si la barre des tâches vient de prendre
/// le premier plan (dictée lancée ou arrêtée depuis le menu de l'icône). Ne lève jamais.</summary>
public static class AppWindowFinder
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr parent);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, [Out] char[] name, int max);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);

    /// <summary>Fenêtre active si c'est une application ; sinon la première application sous la barre des tâches
    /// dans l'ordre d'empilement, c'est-à-dire la dernière utilisée. <c>IntPtr.Zero</c> si aucune.</summary>
    public static IntPtr Current()
    {
        const uint GW_HWNDNEXT = 2;
        var foreground = GetForegroundWindow();
        if (IsAppWindow(foreground)) return foreground;

        // Borne : la pile peut changer pendant le parcours, ne jamais boucler.
        var window = GetTopWindow(IntPtr.Zero);
        for (int i = 0; i < 2000 && window != IntPtr.Zero; i++, window = GetWindow(window, GW_HWNDNEXT))
            if (IsAppWindow(window) && IsOrdinary(window)) return window;
        return IntPtr.Zero;
    }

    /// <summary>Classes de fenêtres de l'Explorateur qui ne reçoivent pas de texte : barre des tâches, icônes
    /// masquées, bureau. Pur et testable.</summary>
    public static bool IsShellClass(string className) => className is
        "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow"
        or "TopLevelWindowForOverflowXamlIsland" or "Progman" or "WorkerW";

    private static bool IsAppWindow(IntPtr window)
    {
        if (window == IntPtr.Zero || !IsWindowVisible(window) || IsIconic(window)) return false;
        var name = new char[256];
        int length = GetClassName(window, name, name.Length);
        return length > 0 && !IsShellClass(new string(name, 0, length));
    }

    /// <summary>Écarte ce que l'utilisateur n'a pas pu choisir : fenêtres de Plume, toujours visibles, outils, et
    /// fenêtres « voilées » (applications du Store en veille, autres bureaux virtuels).</summary>
    private static bool IsOrdinary(IntPtr window)
    {
        const int GWL_EXSTYLE = -20, DWMWA_CLOAKED = 14;
        const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        if ((GetWindowLong(window, GWL_EXSTYLE) & (WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0) return false;
        GetWindowThreadProcessId(window, out var pid);
        if (pid == Environment.ProcessId) return false;
        return DwmGetWindowAttribute(window, DWMWA_CLOAKED, out int cloaked, sizeof(int)) != 0 || cloaked == 0;
    }
}
