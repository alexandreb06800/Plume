using Plume.Services;
using Xunit;

namespace Plume.Tests;

public class TickSoundServiceTests
{
    [Theory]
    [InlineData("discret", 30)]
    [InlineData("clair", 20)]
    public void GenerateWav_ProduitUnWavValideDeLaBonneDuree(string id, int durationMs)
    {
        var wav = TickSoundService.GenerateWav(id);

        Assert.True(wav.Length > 44); // en-tête WAV (44 octets) + données
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));

        int expectedPcmBytes = 16000 * durationMs / 1000 * 2; // 16 kHz, 16 bits mono
        Assert.Equal(44 + expectedPcmBytes, wav.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("id-inconnu")]
    public void GenerateWav_IdVideOuInconnu_RetourneTableauVide(string id)
    {
        var wav = TickSoundService.GenerateWav(id);
        Assert.Empty(wav);
    }

    [Theory]
    [InlineData("")]
    [InlineData("id-inconnu")]
    public async Task PlayWith_IdVideOuInconnu_NeJoueRien(string id)
    {
        bool joue = false;
        await TickSoundService.PlayWith(id, _ => joue = true);
        Assert.False(joue);
    }

    [Fact]
    public async Task PlayWith_IdConnu_JoueLeSonDemande()
    {
        byte[]? joue = null;
        await TickSoundService.PlayWith("discret", wav => joue = wav);
        Assert.Equal(TickSoundService.GenerateWav("discret"), joue);
    }

    [Fact]
    public async Task PlayWith_PeripheriqueEnEchec_ErreurContenue()
    {
        // Machine sans périphérique audio : l'échec ne doit jamais sortir de la tâche (jamais de crash).
        bool appele = false;
        await TickSoundService.PlayWith("discret", _ => { appele = true; throw new InvalidOperationException("pas de sortie audio"); });
        Assert.True(appele);
    }
}
