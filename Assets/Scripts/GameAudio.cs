using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Efectos de sonido de TecsupVerse.
/// Los clips están en Assets/Resources/Audio (sintetizados para el proyecto, sin licencias de terceros)
/// y se cargan por nombre. Se crea solo al iniciar el juego: no hay que configurar nada en las escenas.
///
/// Uso: GameAudio.Play("acierto");  GameAudio.PlayAt("puerta_corrediza", posición);
/// </summary>
public class GameAudio : MonoBehaviour
{
    public const string ResourceFolder = "Audio/";

    /// <summary>Volumen general (0 a 1).</summary>
    public static float MasterVolume = 1f;
    /// <summary>Música y ambiente (0 a 1). Hoy solo hay ambiente; la música usaría el mismo canal.</summary>
    public static float MusicVolume = 1f;
    /// <summary>Efectos de sonido (0 a 1).</summary>
    public static float SfxVolume = 1f;
    /// <summary>Volumen base del ambiente (antes de los ajustes del jugador).</summary>
    public static float AmbienceVolume = 0.18f;

    private const string PrefMaster = "tv_vol_master", PrefMusic = "tv_vol_music", PrefSfx = "tv_vol_sfx";

    /// <summary>Cambia los volúmenes, los aplica al instante y los guarda en esta PC.</summary>
    public static void SetVolumes(float master, float music, float sfx)
    {
        MasterVolume = Mathf.Clamp01(master);
        MusicVolume = Mathf.Clamp01(music);
        SfxVolume = Mathf.Clamp01(sfx);
        PlayerPrefs.SetFloat(PrefMaster, MasterVolume);
        PlayerPrefs.SetFloat(PrefMusic, MusicVolume);
        PlayerPrefs.SetFloat(PrefSfx, SfxVolume);
        PlayerPrefs.Save();
        if (instance != null && instance.ambience != null)
            instance.ambience.volume = AmbienceVolume * MusicVolume * MasterVolume;
    }

    private static void LoadVolumes()
    {
        MasterVolume = PlayerPrefs.GetFloat(PrefMaster, 1f);
        MusicVolume = PlayerPrefs.GetFloat(PrefMusic, 1f);
        SfxVolume = PlayerPrefs.GetFloat(PrefSfx, 1f);
    }

    private static GameAudio instance;
    private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

    private readonly List<AudioSource> pool2D = new List<AudioSource>();
    private readonly List<AudioSource> pool3D = new List<AudioSource>();
    private AudioSource ambience;

    // ------------------------------------------------------------------ API

    public static AudioClip Clip(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        if (!cache.TryGetValue(name, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>(ResourceFolder + name);
            cache[name] = clip;
            if (clip == null)
                GameLog.Warn("Audio", $"No existe el sonido '{name}' en Resources/{ResourceFolder}");
        }

        return clip;
    }

    /// <summary>Sonido sin posición (interfaz, resultados).</summary>
    public static AudioSource Play(string name, float volume = 1f, float pitch = 1f)
    {
        if (!Application.isPlaying) return null;
        return Ensure().PlayOn(Ensure().Get(Ensure().pool2D, false), name, volume, pitch, null);
    }

    /// <summary>Sonido en un punto del mundo (puertas): se oye más fuerte cerca.</summary>
    public static AudioSource PlayAt(string name, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        if (!Application.isPlaying) return null;
        return Ensure().PlayOn(Ensure().Get(Ensure().pool3D, true), name, volume, pitch, position);
    }

    public static void Stop(AudioSource source)
    {
        if (source != null)
            source.Stop();
    }

    // ------------------------------------------------------------------ interno

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        LoadVolumes();
        Ensure();
    }

    private static GameAudio Ensure()
    {
        if (instance == null)
        {
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameAudio>();
            SceneManager.sceneLoaded += instance.OnSceneLoaded;
            instance.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        return instance;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this)
            instance = null;
    }

    // En la escena del juego: ambiente de fondo y pasos del jugador. En el Login: silencio.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null && player.GetComponent<PlayerFootsteps>() == null)
            player.gameObject.AddComponent<PlayerFootsteps>();

        if (ambience == null)
        {
            ambience = gameObject.AddComponent<AudioSource>();
            ambience.loop = true;
            ambience.playOnAwake = false;
            ambience.spatialBlend = 0f;
            ambience.priority = 200;
        }

        if (player != null)
        {
            ambience.clip = Clip("ambiente");
            ambience.volume = AmbienceVolume * MusicVolume * MasterVolume;
            if (ambience.clip != null && !ambience.isPlaying)
                ambience.Play();
        }
        else
        {
            ambience.Stop();
        }
    }

    private AudioSource Get(List<AudioSource> pool, bool spatial)
    {
        foreach (AudioSource s in pool)
            if (s != null && !s.isPlaying)
                return s;

        var go = new GameObject(spatial ? "Sonido3D" : "Sonido2D");
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial ? 1f : 0f;
        if (spatial)
        {
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 8f;
            source.maxDistance = 90f;
            source.dopplerLevel = 0f;
        }
        pool.Add(source);
        return source;
    }

    private AudioSource PlayOn(AudioSource source, string name, float volume, float pitch, Vector3? position)
    {
        AudioClip clip = Clip(name);
        if (clip == null)
            return null;

        if (position.HasValue)
            source.transform.position = position.Value;

        source.clip = clip;
        source.volume = Mathf.Clamp01(volume * SfxVolume * MasterVolume);
        source.pitch = pitch;
        source.loop = false;
        source.Play();
        return source;
    }
}

/// <summary>
/// Pasos del jugador según la distancia recorrida (más seguidos y un poco más fuertes al correr).
/// Lo agrega GameAudio al cargar la escena del juego.
/// </summary>
public class PlayerFootsteps : MonoBehaviour
{
    [SerializeField] private float strideWalking = 3.4f;
    [SerializeField] private float strideSprinting = 4.6f;
    [SerializeField] private float volume = 0.45f;

    private static readonly string[] Steps = { "paso_1", "paso_2", "paso_3", "paso_4" };

    private PlayerController controller;
    private Vector3 lastPosition;
    private float travelled;
    private int lastIndex = -1;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        lastPosition = transform.position;
    }

    private void Update()
    {
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;
        delta.y = 0f;

        float distance = delta.magnitude;
        // Saltos de posición (reubicación en el checkpoint) no cuentan como pasos.
        if (distance > 3f || controller == null || !controller.CanMove)
        {
            travelled = 0f;
            return;
        }

        travelled += distance;
        bool sprinting = controller.IsSprinting;
        float stride = sprinting ? strideSprinting : strideWalking;

        if (travelled < stride)
            return;

        travelled = 0f;
        int index;
        do { index = Random.Range(0, Steps.Length); } while (index == lastIndex && Steps.Length > 1);
        lastIndex = index;
        GameAudio.Play(Steps[index], volume * (sprinting ? 1.2f : 1f), Random.Range(0.92f, 1.08f));
    }
}
