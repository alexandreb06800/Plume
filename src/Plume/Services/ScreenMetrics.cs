using System.Runtime.InteropServices;

namespace Plume.Services;

/// <summary>Rectangle d'une fenêtre en pixels physiques.</summary>
public readonly record struct PhysicalRect(int Left, int Top, int Width, int Height);

/// <summary>Conversions pixels physiques (Win32Screens.ScreenInfo) ↔ unités WPF (DIP), par moniteur.
/// L'app est PerMonitorV2 (app.manifest) : Window.Left/Top est en DIP alors que Win32Screens.ScreenInfo
/// est en pixels physiques — sans conversion, un écran à 125/150 % décale pastille et menus (voire hors
/// écran). Un point en DIP seul ne dit PAS sur quel écran il est : avec des échelles différentes, les zones
/// converties se chevauchent. L'écran d'une fenêtre se lit donc sur son rectangle physique (ScreenOf), et une
/// fenêtre se place en pixels physiques (MoveTo). Ne lève jamais.</summary>
public static class ScreenMetrics
{
    private const int MDT_EFFECTIVE_DPI = 0;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT pt);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    /// <summary>Facteur d'échelle (1.0 = 100 %) du moniteur contenant ce point PHYSIQUE. Ne lève jamais.</summary>
    public static double ScaleAtPhysicalPoint(int x, int y)
    {
        try
        {
            var mon = MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST);
            if (GetDpiForMonitor(mon, MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0 && dpiX > 0)
                return dpiX / 96.0;
        }
        catch { /* shcore indisponible (Windows très ancien) : 100 % */ }
        return 1.0;
    }

    /// <summary>Facteur d'échelle d'un écran (lu en son centre).</summary>
    public static double ScaleOf(ScreenInfo screen)
        => ScaleAtPhysicalPoint(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2);

    /// <summary>Zone de travail d'un écran, convertie des pixels physiques vers les DIP WPF.</summary>
    public static (double Left, double Top, double Width, double Height) WorkAreaDip(ScreenInfo screen)
    {
        var scale = ScaleOf(screen);
        return (screen.Left / scale, screen.Top / scale, screen.Width / scale, screen.Height / scale);
    }

    /// <summary>Position du curseur en pixels physiques, ou null si Windows la refuse (session verrouillée).</summary>
    public static (int X, int Y)? CursorPosition() => GetCursorPos(out var p) ? (p.X, p.Y) : null;

    /// <summary>Rectangle physique d'une fenêtre, ou null si elle n'existe pas (encore).</summary>
    public static PhysicalRect? WindowRect(IntPtr hwnd)
        => hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var r)
            ? new PhysicalRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top)
            : null;

    /// <summary>Écran qui porte la plus grande part de ce rectangle, sinon le plus proche.</summary>
    public static ScreenInfo ScreenOf(PhysicalRect rect)
        => BestScreen(Win32Screens.All(), rect) ?? Win32Screens.FromPoint(rect.Left, rect.Top);

    /// <summary>Choix de l'écran, pur : plus grande surface commune ; aucune surface commune → centre le plus
    /// proche de la zone de travail. Null seulement si la liste est vide.</summary>
    public static ScreenInfo? BestScreen(IReadOnlyList<ScreenInfo> screens, PhysicalRect rect)
    {
        ScreenInfo? best = null;
        long bestArea = -1, bestDistance = long.MaxValue;
        long cx = rect.Left + rect.Width / 2, cy = rect.Top + rect.Height / 2;
        foreach (var s in screens)
        {
            long w = Math.Max(0, Math.Min(rect.Left + rect.Width, s.Right) - Math.Max(rect.Left, s.Left));
            long h = Math.Max(0, Math.Min(rect.Top + rect.Height, s.Bottom) - Math.Max(rect.Top, s.Top));
            long dx = Math.Max(0, Math.Max(s.Left - cx, cx - s.Right));
            long dy = Math.Max(0, Math.Max(s.Top - cy, cy - s.Bottom));
            long area = w * h, distance = dx * dx + dy * dy;
            if (area > bestArea || (area == bestArea && distance < bestDistance))
            {
                best = s; bestArea = area; bestDistance = distance;
            }
        }
        return best;
    }

    /// <summary>Ramène un rectangle dans la zone de travail d'un écran, pur : réduit s'il est trop grand, puis
    /// décalé s'il dépasse. Inchangé s'il tient déjà.</summary>
    public static PhysicalRect FitInto(PhysicalRect rect, ScreenInfo screen)
    {
        int w = Math.Min(rect.Width, screen.Width), h = Math.Min(rect.Height, screen.Height);
        return new PhysicalRect(
            Math.Clamp(rect.Left, screen.Left, screen.Right - w),
            Math.Clamp(rect.Top, screen.Top, screen.Bottom - h), w, h);
    }

    /// <summary>Déplace une fenêtre (pixels physiques), sans l'activer ni la redimensionner.</summary>
    public static void MoveTo(IntPtr hwnd, int x, int y)
    {
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        // Changer d'échelle en route fait redimensionner la fenêtre par WPF, ce qui peut la décaler : on repose.
        if (WindowRect(hwnd) is { } r && (r.Left != x || r.Top != y))
            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>Place une fenêtre à une position en DIP de l'écran donné (même convention que WorkAreaDip).</summary>
    public static void MoveToDip(IntPtr hwnd, ScreenInfo screen, double x, double y)
    {
        var scale = ScaleOf(screen);
        MoveTo(hwnd, (int)Math.Round(x * scale), (int)Math.Round(y * scale));
    }

    /// <summary>Réduit et recale une fenêtre plus grande que la zone de travail de son écran : sa barre de titre
    /// reste toujours accessible. Sans effet si elle tient déjà.</summary>
    public static void KeepInWorkArea(IntPtr hwnd)
    {
        if (WindowRect(hwnd) is not { } rect) return;
        var fitted = FitInto(rect, ScreenOf(rect));
        if (fitted != rect)
            SetWindowPos(hwnd, IntPtr.Zero, fitted.Left, fitted.Top, fitted.Width, fitted.Height, SWP_NOZORDER | SWP_NOACTIVATE);
    }
}
