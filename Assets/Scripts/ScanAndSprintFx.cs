using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barrido de escaneo sobre la puerta: una línea dorada que sube por el frente de la puerta
/// mientras se mantiene F (lienzo en el mundo, sin modelos nuevos).
/// </summary>
/// <summary>
/// Etiqueta «PHISHING» / «SEGURO» sobre la puerta escaneada (como marcar una mina en el buscaminas).
/// Dura hasta la siguiente ronda. Es un lienzo en el mundo: no agrega modelos.
/// </summary>
public static class DoorScanLabel
{
    public const string PhishingText = "PHISHING";
    public const string SafeText = "SEGURO";
    public static readonly Color PhishingColor = new Color(0.86f, 0.2f, 0.2f, 0.95f);
    public static readonly Color SafeColor = new Color(0.2f, 0.72f, 0.38f, 0.95f);

    private static readonly System.Collections.Generic.List<GameObject> labels = new System.Collections.Generic.List<GameObject>();

    public static int Count
    {
        get { labels.RemoveAll(l => l == null); return labels.Count; }
    }

    public static string TextFor(bool safe) => safe ? SafeText : PhishingText;

    public static GameObject Show(Component door, bool safe)
    {
        if (door == null)
            return null;

        Renderer[] renderers = door.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return null;

        Renderer leaf = renderers[0];
        foreach (Renderer r in renderers)
            if (r.bounds.size.sqrMagnitude < leaf.bounds.size.sqrMagnitude)
                leaf = r;
        Bounds b = leaf.bounds;

        Camera cam = Camera.main;
        Vector3 toCam = cam != null ? cam.transform.position - b.center : door.transform.forward;
        toCam.y = 0f;
        Vector3 normal = Mathf.Abs(toCam.x) > Mathf.Abs(toCam.z)
            ? new Vector3(Mathf.Sign(toCam.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(toCam.z));
        float depth = Mathf.Abs(normal.x) > 0f ? b.extents.x : b.extents.z;
        float width = Mathf.Abs(normal.x) > 0f ? b.size.z : b.size.x;

        var go = new GameObject("EtiquetaEscaneo", typeof(RectTransform), typeof(Canvas));
        go.transform.position = new Vector3(b.center.x, b.max.y - 0.45f, b.center.z) + normal * (depth + 0.06f);
        go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
        go.transform.SetParent(leaf.transform, true);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)go.transform;
        const float ppu = 100f;
        rect.sizeDelta = new Vector2(Mathf.Min(width * 0.9f, 1.4f), 0.42f) * ppu;
        Vector3 ls = leaf.transform.lossyScale;
        rect.localScale = new Vector3(1f / (ppu * Mathf.Max(0.0001f, Mathf.Abs(ls.x))),
                                      1f / (ppu * Mathf.Max(0.0001f, Mathf.Abs(ls.y))),
                                      1f / (ppu * Mathf.Max(0.0001f, Mathf.Abs(ls.z))));
        // Mantener la orientación/escala en el mundo aunque la hoja tenga escala no uniforme.
        go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);

        var bg = new GameObject("Fondo", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(rect, false);
        var br = (RectTransform)bg.transform;
        br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = safe ? SafeColor : PhishingColor;
        img.raycastTarget = false;

        var t = new GameObject("Texto", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        t.transform.SetParent(rect, false);
        var tr = (RectTransform)t.transform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        var text = t.GetComponent<TMPro.TextMeshProUGUI>();
        text.text = TextFor(safe);
        text.enableAutoSizing = true;
        text.fontSizeMin = 8; text.fontSizeMax = 30;
        text.fontStyle = TMPro.FontStyles.Bold;
        text.characterSpacing = 6f;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;

        labels.Add(go);
        return go;
    }

    public static void ClearAll()
    {
        foreach (GameObject l in labels)
            if (l != null) UnityEngine.Object.Destroy(l);
        labels.Clear();
    }
}

public class DoorScanSweep : MonoBehaviour
{
    private RectTransform line;
    private RectTransform trail;
    private Transform target;

    public static DoorScanSweep Begin(Component door)
    {
        if (door == null)
            return null;

        Renderer[] renderers = door.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return null;

        // La hoja de la puerta (la pieza más pequeña), no el marco: así la línea queda pegada a ella.
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
            if (r.bounds.size.sqrMagnitude < b.size.sqrMagnitude)
                b = r.bounds;

        // Cara de la puerta que mira hacia la cámara (eje horizontal dominante).
        Camera cam = Camera.main;
        Vector3 toCam = cam != null ? cam.transform.position - b.center : door.transform.forward;
        toCam.y = 0f;
        Vector3 normal = Mathf.Abs(toCam.x) > Mathf.Abs(toCam.z)
            ? new Vector3(Mathf.Sign(toCam.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(toCam.z));
        float depth = Mathf.Abs(normal.x) > 0f ? b.extents.x : b.extents.z;
        float width = Mathf.Abs(normal.x) > 0f ? b.size.z : b.size.x;

        var go = new GameObject("BarridoEscaneo", typeof(RectTransform), typeof(Canvas));
        var sweep = go.AddComponent<DoorScanSweep>();
        sweep.target = door.transform;
        go.transform.position = b.center + normal * (depth + 0.05f);
        go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)go.transform;
        const float pixelsPerUnit = 100f;
        rect.sizeDelta = new Vector2(width, b.size.y) * pixelsPerUnit;
        rect.localScale = Vector3.one / pixelsPerUnit;

        sweep.trail = Bar(rect, "Estela", new Color(0.96f, 0.72f, 0.25f, 0.22f));
        sweep.line = Bar(rect, "Linea", new Color(1f, 0.82f, 0.35f, 0.95f));
        sweep.line.sizeDelta = new Vector2(0f, 12f);
        return sweep;
    }

    private static RectTransform Bar(RectTransform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = new Vector2(0f, 0f);
        r.anchorMax = new Vector2(1f, 0f);
        r.pivot = new Vector2(0.5f, 0.5f);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return r;
    }

    private void Update()
    {
        ScannerSystem scanner = ScannerSystem.Instance;
        if (scanner == null || !scanner.IsScanning || target == null)
        {
            Destroy(gameObject);
            return;
        }

        SetProgress(line, trail, scanner.ScanProgress);
    }

    /// <summary>Línea en la altura del progreso y estela tenue desde abajo hasta la línea.</summary>
    /// <param name="downward">true: la línea baja y la estela queda arriba de ella.</param>
    public static void SetProgress(RectTransform line, RectTransform trail, float progress, bool downward = false)
    {
        progress = Mathf.Clamp01(progress);
        float y = downward ? 1f - progress : progress;
        line.anchorMin = new Vector2(0f, y);
        line.anchorMax = new Vector2(1f, y);
        line.anchoredPosition = Vector2.zero;

        // El relleno crece desde el inicio hasta la línea (barra que avanza, no una franja).
        trail.anchorMin = new Vector2(0f, downward ? y : 0f);
        trail.anchorMax = new Vector2(1f, downward ? 1f : y);
        trail.offsetMin = trail.offsetMax = Vector2.zero;
    }
}

/// <summary>
/// Al correr con Shift: la cámara abre un poco su campo de visión y los bordes de la pantalla
/// se oscurecen suave (viñeta). Funciona con la cámara de Cinemachine sin depender de su paquete.
/// </summary>
public class SprintFeedback : MonoBehaviour
{
    public const float ExtraFov = 7f;
    public const float VignetteAlpha = 0.6f;

    private PlayerController controller;
    private Component cineCamera;
    private FieldInfo lensField, fovField;
    private Camera plainCamera;
    private float baseFov = -1f;
    private float amount;
    private Image vignette;

    private void Start()
    {
        controller = GetComponent<PlayerController>();

        Type t = Type.GetType("Unity.Cinemachine.CinemachineCamera, Unity.Cinemachine");
        if (t != null)
        {
            cineCamera = FindFirstObjectByType(t) as Component;
            lensField = t.GetField("Lens");
            if (lensField != null)
                fovField = lensField.FieldType.GetField("FieldOfView");
        }

        if (cineCamera != null && lensField != null && fovField != null)
            baseFov = (float)fovField.GetValue(lensField.GetValue(cineCamera));
        else if ((plainCamera = Camera.main) != null)
            baseFov = plainCamera.fieldOfView;

        vignette = BuildVignette();
    }

    private void Update()
    {
        if (controller == null)
            return;

        float target = controller.IsSprinting && !GameplayHotkeys.AnyOverlay ? 1f : 0f;
        amount = Mathf.MoveTowards(amount, target, Time.deltaTime * (target > amount ? 4f : 3f));
        float eased = amount * amount * (3f - 2f * amount);

        SetFov(baseFov + ExtraFov * eased);

        if (vignette != null)
        {
            vignette.enabled = eased > 0.001f;
            vignette.color = new Color(0f, 0f, 0f, VignetteAlpha * eased);
        }
    }

    private void SetFov(float fov)
    {
        if (baseFov <= 0f)
            return;

        if (cineCamera != null)
        {
            object lens = lensField.GetValue(cineCamera);
            fovField.SetValue(lens, fov);
            lensField.SetValue(cineCamera, lens);
        }
        else if (plainCamera != null)
        {
            plainCamera.fieldOfView = fov;
        }
    }

    private void OnDisable()
    {
        SetFov(baseFov);
        if (vignette != null)
            vignette.enabled = false;
    }

    // Degradado radial: transparente al centro, negro en los bordes.
    private static Image BuildVignette()
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.3f, d));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(pixels);
        tex.Apply();

        var go = new GameObject("VinetaCorrer", typeof(Canvas));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        var imgGo = new GameObject("Vineta", typeof(RectTransform), typeof(Image));
        imgGo.transform.SetParent(go.transform, false);
        var r = (RectTransform)imgGo.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        var img = imgGo.GetComponent<Image>();
        img.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        img.raycastTarget = false;
        img.enabled = false;
        return img;
    }
}
