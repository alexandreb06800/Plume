using Plume.Services;
using Xunit;

namespace Plume.Tests;

public class AudioCaptureServiceTests
{
    private const int BytesPerSecond = 16000 * 2; // 16 kHz, 16 bits, mono

    private static byte[] Loud(int byteCount)
    {
        var pcm = new byte[byteCount];
        for (int i = 0; i + 1 < pcm.Length; i += 2) { pcm[i] = 0x00; pcm[i + 1] = 0x7D; } // ~32000
        return pcm;
    }

    [Fact]
    public void IsLongSilence_DeuxSecondesDeSilence_RetourneVrai()
        => Assert.True(AudioCaptureService.IsLongSilence(new byte[2 * BytesPerSecond]));

    [Fact]
    public void IsLongSilence_UneSecondePile_RetourneVrai()
        => Assert.True(AudioCaptureService.IsLongSilence(new byte[BytesPerSecond]));

    [Fact]
    public void IsLongSilence_AppuiBref_RetourneFaux()
        => Assert.False(AudioCaptureService.IsLongSilence(new byte[BytesPerSecond / 2])); // 0,5 s : appui accidentel

    [Fact]
    public void IsLongSilence_DeuxSecondesDeVoix_RetourneFaux()
        => Assert.False(AudioCaptureService.IsLongSilence(Loud(2 * BytesPerSecond)));

    [Fact]
    public void IsLongSilence_AucunAudio_RetourneFaux()
        => Assert.False(AudioCaptureService.IsLongSilence(Array.Empty<byte>()));
}
