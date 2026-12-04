using UnityEngine;

/// <summary>Ajustes del jugador que no son de sonido (se guardan en esta PC).</summary>
public static class GameSettings
{
    public const float MinSensitivity = 0.2f;
    public const float MaxSensitivity = 3f;
    private const string PrefSensitivity = "tv_mouse_sensitivity";

    private static float? sensitivity;

    private const string PrefAllowVideo = "tv_allow_feedback_video";
    private static bool? allowVideo;

    /// <summary>Mostrar el video del cartero / ladrón al elegir una puerta (sí por defecto).</summary>
    public static bool AllowFeedbackVideo
    {
        get
        {
            if (!allowVideo.HasValue)
                allowVideo = PlayerPrefs.GetInt(PrefAllowVideo, 1) != 0;
            return allowVideo.Value;
        }
        set
        {
            allowVideo = value;
            PlayerPrefs.SetInt(PrefAllowVideo, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Multiplicador de la sensibilidad del mouse (1 = la configurada en el Inspector).</summary>
    public static float MouseSensitivity
    {
        get
        {
            if (!sensitivity.HasValue)
                sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefSensitivity, 1f), MinSensitivity, MaxSensitivity);
            return sensitivity.Value;
        }
        set
        {
            sensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(PrefSensitivity, sensitivity.Value);
            PlayerPrefs.Save();
        }
    }
}
