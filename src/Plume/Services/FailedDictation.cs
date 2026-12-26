using System.Windows.Threading;

namespace Plume.Services;

/// <summary>Audio de la dernière dictée dont la transcription a échoué, gardé pour « Réessayer la dernière dictée ».
/// En mémoire seulement : jamais écrit sur le disque ni journalisé. Oublié tout seul au bout de <see cref="Lifetime"/>.
/// À utiliser depuis le thread UI uniquement (minuteur WPF, aucun verrou).</summary>
public sealed class FailedDictation
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly TimeSpan _lifetime;
    private byte[]? _wav;
    private long _deadline; // en ms depuis le démarrage de Windows
    private DispatcherTimer? _timer;

    public FailedDictation(TimeSpan? lifetime = null) => _lifetime = lifetime ?? Lifetime;

    /// <summary>L'audio gardé, ou null. L'échéance est relue ici : en veille, le minuteur s'arrête, pas l'horloge.</summary>
    public byte[]? Wav
    {
        get
        {
            if (_wav is not null && Environment.TickCount64 >= _deadline) Forget();
            return _wav;
        }
    }

    public void Keep(byte[] wav)
    {
        Forget();
        _wav = wav;
        _deadline = Environment.TickCount64 + (long)_lifetime.TotalMilliseconds;
        _timer = new DispatcherTimer { Interval = _lifetime };
        _timer.Tick += (_, _) => Forget();
        _timer.Start();
    }

    public void Forget()
    {
        _timer?.Stop();
        _timer = null;
        _wav = null;
    }
}
