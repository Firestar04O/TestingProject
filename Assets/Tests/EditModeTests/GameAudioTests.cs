using NUnit.Framework;
using UnityEngine;

// Todos los sonidos que usa el código existen en Assets/Resources/Audio.
public class GameAudioTests
{
    private static readonly string[] UsedSounds =
    {
        "paso_1", "paso_2", "paso_3", "paso_4",
        "puerta_corrediza", "puerta_bloqueada", "desbloqueo",
        "interactuar", "ui_click", "tableta",
        "escaneo", "escaneo_seguro", "escaneo_inseguro",
        "acierto", "error", "tic", "tiempo_agotado", "ambiente"
    };

    [TestCaseSource(nameof(UsedSounds))]
    public void Sound_ExistsInResources(string name)
    {
        var clip = Resources.Load<AudioClip>(GameAudio.ResourceFolder + name);
        Assert.That(clip, Is.Not.Null, $"Falta Resources/Audio/{name}.wav");
        Assert.That(clip.length, Is.GreaterThan(0f));
    }

    [Test]
    public void Ambience_IsAtLeastSixSecondsForASmoothLoop()
    {
        var clip = Resources.Load<AudioClip>(GameAudio.ResourceFolder + "ambiente");
        Assert.That(clip.length, Is.GreaterThanOrEqualTo(6f));
    }
}
