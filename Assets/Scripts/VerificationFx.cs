using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Transición suave para devolver al jugador junto a la máquina de verificación:
/// la pantalla se oscurece, el jugador aparece en el punto de control mirando hacia las puertas
/// y la pantalla se aclara. Apaga el CharacterController al moverlo (moverlo con el controlador
/// encendido hacía que la posición «rebotara»: ese era el movimiento raro).
/// </summary>
public class ScreenFader : MonoBehaviour
{
    private static ScreenFader instance;
    private Image overlay;

    public static ScreenFader Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("ScreenFader");
                instance = go.AddComponent<ScreenFader>();
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 70;
                var img = new GameObject("Negro", typeof(RectTransform), typeof(Image));
                img.transform.SetParent(go.transform, false);
                var r = (RectTransform)img.transform;
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                instance.overlay = img.GetComponent<Image>();
                instance.overlay.raycastTarget = false;
                instance.overlay.color = new Color(0f, 0f, 0f, 0f);
            }
            return instance;
        }
    }

    public IEnumerator Fade(float to, float duration)
    {
        float from = overlay.color.a;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            SetAlpha(Mathf.SmoothStep(from, to, t / duration));
            yield return null;
        }
        SetAlpha(to);
    }

    private void SetAlpha(float a)
    {
        overlay.color = new Color(0.02f, 0.03f, 0.08f, a);
    }

    /// <summary>Lleva al jugador al punto indicado (posición y orientación horizontal) con un fundido corto.</summary>
    public IEnumerator Relocate(Transform player, Transform target, float fadeOut = 0.25f, float fadeIn = 0.35f)
    {
        if (player == null || target == null)
            yield break;

        yield return Fade(0.85f, fadeOut);
        Place(player, target);
        yield return null;
        yield return Fade(0f, fadeIn);
    }

    /// <summary>Coloca al jugador sin transición (también se usa en las pruebas).</summary>
    public static void Place(Transform player, Transform target)
    {
        var controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;

        player.position = target.position;
        player.rotation = Quaternion.Euler(0f, target.eulerAngles.y, 0f);

        var look = player.GetComponentInChildren<PlayerLook>() ?? Object.FindFirstObjectByType<PlayerLook>();
        if (look != null)
            look.ResetPitch();

        if (controller != null) controller.enabled = wasEnabled;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}

/// <summary>
/// Parpadeo de las lámparas de la sala de verificación: verde al acertar, rojo al fallar.
/// Usa las luces y lámparas que ya existen (no agrega objetos) y al terminar las deja como estaban.
/// </summary>
public class RoomLightFlash : MonoBehaviour
{
    public static readonly Color Correct = new Color(0.25f, 1f, 0.35f);
    public static readonly Color Wrong = new Color(1f, 0.18f, 0.15f);

    // Zona de la sala de verificación (techo).
    private static readonly Bounds Room = new Bounds(new Vector3(0f, 19f, -156f), new Vector3(62f, 6f, 60f));

    private static RoomLightFlash instance;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private readonly List<Light> lights = new List<Light>();
    private readonly List<Color> lightColors = new List<Color>();
    private readonly List<float> lightIntensities = new List<float>();
    private readonly List<Renderer> fixtures = new List<Renderer>();
    private readonly List<Color> fixtureEmission = new List<Color>();
    private MaterialPropertyBlock block;
    private Coroutine routine;

    public int LightCount => lights.Count;

    public static RoomLightFlash Instance
    {
        get
        {
            if (instance == null)
            {
                instance = new GameObject("RoomLightFlash").AddComponent<RoomLightFlash>();
                instance.Collect();
            }
            return instance;
        }
    }

    public static void Flash(bool correct)
    {
        Instance.Play(correct ? Correct : Wrong);
    }

    private void Collect()
    {
        block = new MaterialPropertyBlock();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional || !Room.Contains(l.transform.position))
                continue;
            lights.Add(l);
            lightColors.Add(l.color);
            lightIntensities.Add(l.intensity);
        }

        foreach (Renderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            Material m = r.sharedMaterial;
            if (m == null || !m.HasProperty(EmissionId) || !Room.Contains(r.bounds.center))
                continue;
            Color e = m.GetColor(EmissionId);
            if (e.maxColorComponent < 0.5f)
                continue;
            fixtures.Add(r);
            fixtureEmission.Add(e);
        }
    }

    private void Play(Color color)
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            Restore();
        }
        routine = StartCoroutine(FlashRoutine(color));
    }

    // Tres destellos que se apagan en ~2 s.
    private IEnumerator FlashRoutine(Color color)
    {
        const float duration = 2f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float pulse = Mathf.Abs(Mathf.Sin(t / duration * Mathf.PI * 3f)) * (1f - t / duration * 0.6f);
            Apply(color, pulse);
            yield return null;
        }
        Restore();
        routine = null;
    }

    private void Apply(Color color, float amount)
    {
        for (int i = 0; i < lights.Count; i++)
        {
            if (lights[i] == null) continue;
            lights[i].color = Color.Lerp(lightColors[i], color, amount * 0.85f);
            lights[i].intensity = lightIntensities[i] * (1f + 0.35f * amount);
        }

        for (int i = 0; i < fixtures.Count; i++)
        {
            if (fixtures[i] == null) continue;
            fixtures[i].GetPropertyBlock(block);
            float strength = fixtureEmission[i].maxColorComponent;
            block.SetColor(EmissionId, Color.Lerp(fixtureEmission[i], color * strength, amount));
            fixtures[i].SetPropertyBlock(block);
        }
    }

    private void Restore()
    {
        for (int i = 0; i < lights.Count; i++)
        {
            if (lights[i] == null) continue;
            lights[i].color = lightColors[i];
            lights[i].intensity = lightIntensities[i];
        }
        foreach (Renderer r in fixtures)
            if (r != null) r.SetPropertyBlock(null);
    }

    private void OnDestroy()
    {
        Restore();
        if (instance == this)
            instance = null;
    }
}
