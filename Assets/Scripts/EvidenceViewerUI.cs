using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Visor de evidencias a pantalla completa.
/// La tableta es vertical y los correos son horizontales: en la tableta el correo ocupa
/// pocos píxeles y no se pueden leer el remitente, «Responder a» ni el destino del enlace,
/// que son justamente las señales que el juego enseña. Al enfocar la tableta (Tab), este
/// visor muestra el correo de la puerta apuntada en grande, sobre el centro de la pantalla.
///
/// Se crea solo en tiempo de ejecución; no requiere configurar nada en la escena.
/// </summary>
public class EvidenceViewerUI : MonoBehaviour
{
    private static EvidenceViewerUI instance;

    [SerializeField, Range(0.5f, 0.95f)] private float widthFraction = 0.82f;

    private GameObject root;
    private Image evidenceImage;
    private RectTransform imageFrame;
    private AspectRatioFitter frameFitter;
    private RectTransform corners;
    private readonly System.Collections.Generic.List<Image> cornerImages = new System.Collections.Generic.List<Image>();
    private RectTransform sweepLine, sweepTrail;

    // Resultado del escaneo por correo (hasta la siguiente ronda): verde seguro, rojo inseguro.
    private static readonly System.Collections.Generic.Dictionary<Sprite, bool> scanResults =
        new System.Collections.Generic.Dictionary<Sprite, bool>();
    private static Sprite flashSprite;
    private static float flashAt = -10f;

    public static readonly Color FrameDefault = new Color(0.96f, 0.72f, 0.25f, 0.95f);
    public static readonly Color FrameSafe = new Color(0.30f, 0.90f, 0.45f, 0.98f);
    public static readonly Color FrameUnsafe = new Color(0.95f, 0.28f, 0.25f, 0.98f);

    public static void MarkScanned(Sprite email, bool safe)
    {
        if (email == null) return;
        scanResults[email] = safe;
        flashSprite = email;
        flashAt = Time.unscaledTime;
    }

    public static void ClearScanResults()
    {
        scanResults.Clear();
        flashSprite = null;
    }

    /// <summary>¿Este correo ya se escaneó en la ronda? safe = resultado.</summary>
    public static bool TryGetScanResult(Sprite email, out bool safe)
    {
        safe = false;
        return email != null && scanResults.TryGetValue(email, out safe);
    }

    /// <summary>Color del marco para un correo: dorado sin escanear, verde o rojo tras el escaneo.</summary>
    public static Color FrameColorFor(Sprite email)
    {
        if (email != null && scanResults.TryGetValue(email, out bool safe))
            return safe ? FrameSafe : FrameUnsafe;
        return FrameDefault;
    }
    private float shownAt;
    private TextMeshProUGUI hintText;
    private bool visible;

    /// <summary>Modo ampliar activo (aunque en este momento no se esté mirando ninguna puerta).</summary>
    public static bool IsVisible => instance != null && instance.visible;

    /// <summary>El correo ampliado está en pantalla ahora mismo.</summary>
    public static bool IsShowingImage => instance != null && instance.root != null && instance.root.activeSelf;

    public static void Show()
    {
        Ensure().SetVisible(true);
    }

    // Correo de la puerta recién elegida: no se vuelve a ampliar mientras se lee la respuesta.
    private static Sprite suppressed;

    /// <summary>Oculta el correo ampliado de la puerta elegida hasta que se mire otra cosa.</summary>
    public static void SuppressCurrent()
    {
        suppressed = TabletUI.Instance != null ? TabletUI.Instance.CurrentEvidence : null;
    }

    public static void Hide()
    {
        if (instance != null)
            instance.SetVisible(false);
    }

    private static EvidenceViewerUI Ensure()
    {
        if (instance == null)
        {
            var go = new GameObject("EvidenceViewerUI");
            instance = go.AddComponent<EvidenceViewerUI>();
            instance.Build();
        }

        return instance;
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        root = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(transform, false);
        var rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
        var background = root.GetComponent<Image>();
        background.color = new Color(0.04f, 0.05f, 0.12f, 0.72f);
        background.raycastTarget = false;

        // Área → marco con la proporción exacta del correo → imagen y esquinas de «lectura».
        var areaGo = new GameObject("Area", typeof(RectTransform));
        areaGo.transform.SetParent(root.transform, false);
        var areaRect = (RectTransform)areaGo.transform;
        areaRect.anchorMin = new Vector2((1f - widthFraction) / 2f, 0.14f);
        areaRect.anchorMax = new Vector2(1f - (1f - widthFraction) / 2f, 0.93f);
        areaRect.offsetMin = areaRect.offsetMax = Vector2.zero;

        var frameGo = new GameObject("Marco", typeof(RectTransform), typeof(AspectRatioFitter));
        frameGo.transform.SetParent(areaRect, false);
        imageFrame = (RectTransform)frameGo.transform;
        frameFitter = frameGo.GetComponent<AspectRatioFitter>();
        frameFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        frameFitter.aspectRatio = 2f;

        var imageGo = new GameObject("Evidencia", typeof(RectTransform), typeof(Image));
        imageGo.transform.SetParent(imageFrame, false);
        var imageRect = (RectTransform)imageGo.transform;
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = imageRect.offsetMax = Vector2.zero;
        evidenceImage = imageGo.GetComponent<Image>();
        evidenceImage.raycastTarget = false;

        corners = BuildCorners(imageFrame);
        BuildStamp(imageFrame);
        BuildCallout();

        // Barrido del escaneo sobre el correo ampliado.
        var sweepRoot = new GameObject("Barrido", typeof(RectTransform));
        sweepRoot.transform.SetParent(imageFrame, false);
        var sr = (RectTransform)sweepRoot.transform;
        sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = sr.offsetMax = Vector2.zero;
        sweepTrail = SweepBar(sr, new Color(0.96f, 0.72f, 0.25f, 0.26f));
        sweepLine = SweepBar(sr, new Color(1f, 0.82f, 0.35f, 0.95f));
        sweepLine.sizeDelta = new Vector2(0f, 8f);

        var hintGo = new GameObject("Ayuda", typeof(RectTransform), typeof(TextMeshProUGUI));
        hintGo.transform.SetParent(root.transform, false);
        var hintRect = (RectTransform)hintGo.transform;
        hintRect.anchorMin = new Vector2(0.1f, 0.02f);
        hintRect.anchorMax = new Vector2(0.9f, 0.1f);
        hintRect.offsetMin = hintRect.offsetMax = Vector2.zero;

        // Fondo oscuro detrás de la ayuda: el texto se lee igual sobre piso claro o pared oscura.
        var hintBg = new GameObject("FondoAyuda", typeof(RectTransform), typeof(Image));
        hintBg.transform.SetParent(root.transform, false);
        hintBg.transform.SetSiblingIndex(hintGo.transform.GetSiblingIndex());
        var hbr = (RectTransform)hintBg.transform;
        hbr.anchorMin = new Vector2(0.08f, 0.012f);
        hbr.anchorMax = new Vector2(0.92f, 0.108f);
        hbr.offsetMin = hbr.offsetMax = Vector2.zero;
        var hbi = hintBg.GetComponent<Image>();
        hbi.color = new Color(0.03f, 0.04f, 0.10f, 0.9f);
        hbi.raycastTarget = false;
        hintText = hintGo.GetComponent<TextMeshProUGUI>();
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.fontSize = 30;
        hintText.color = Color.white;
        hintText.raycastTarget = false;

        SetVisible(false);
    }

    // ---------------- video de respuesta (cartero / ladrón) en el lugar del correo

    private RawImage videoImage;
    private Texture videoTexture;
    private float videoAspect = 16f / 9f;
    private float videoAlpha = 1f;

    /// <summary>Muestra un video en el visor (como el modo Tab), mire o no a una puerta.</summary>
    public static void ShowVideo(Texture texture, float aspect)
    {
        EvidenceViewerUI v = Ensure();
        v.videoTexture = texture;
        v.videoAspect = aspect;
        v.videoAlpha = 0f;
        v.shownAt = Time.unscaledTime;
        v.Refresh();
    }

    public static void SetVideoAlpha(float alpha)
    {
        if (instance != null)
            instance.videoAlpha = alpha;
    }

    public static void HideVideo()
    {
        if (instance == null)
            return;
        instance.videoTexture = null;
        instance.Refresh();
    }

    public static bool IsShowingVideo => instance != null && instance.videoTexture != null;

    private void RefreshVideo()
    {
        if (videoImage == null)
        {
            var go = new GameObject("VideoRespuesta", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(imageFrame, false);
            go.transform.SetSiblingIndex(evidenceImage.transform.GetSiblingIndex() + 1);
            var rr = (RectTransform)go.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            videoImage = go.GetComponent<RawImage>();
            videoImage.raycastTarget = false;
        }

        if (!root.activeSelf)
            root.SetActive(true);
        videoImage.gameObject.SetActive(true);
        videoImage.texture = videoTexture;
        videoImage.color = new Color(1f, 1f, 1f, videoAlpha);
        evidenceImage.enabled = false;
        frameFitter.aspectRatio = videoAspect;
        if (stamp != null && stamp.activeSelf) stamp.SetActive(false);
        if (sweepLine.gameObject.activeSelf) { sweepLine.gameObject.SetActive(false); sweepTrail.gameObject.SetActive(false); }
        if (callout != null && callout.gameObject.activeSelf) callout.gameObject.SetActive(false);

        AnimateCorners();
        foreach (Image img in cornerImages)
            img.color = FrameDefault;
        hintText.fontSize = 30;
        hintText.text = $"{KeyCap("Clic")} o {KeyCap("E")} para continuar";
    }

    private void SetVisible(bool value)
    {
        visible = value;
        Refresh();
    }

    private void Update()
    {
        Refresh();
    }

    // Muestra el correo de la puerta que el jugador está mirando (el mismo que la tableta).
    // El panel se muestra solo si el modo está activo Y se está mirando una puerta con correo.
    // Al dejar de mirarla (o al elegirla con E) el panel desaparece, pero el modo sigue activo.
    private void Refresh()
    {
        if (root == null)
            return;

        if (videoTexture != null)
        {
            RefreshVideo();
            return;
        }
        if (videoImage != null && videoImage.gameObject.activeSelf)
        {
            videoImage.gameObject.SetActive(false);
            evidenceImage.enabled = true;
            evidenceImage.sprite = null; // fuerza a recalcular la proporción del correo
        }

        Sprite current = TabletUI.Instance != null ? TabletUI.Instance.CurrentEvidence : null;
        if (suppressed != null && current != suppressed)
            suppressed = null;

        Sprite sprite = visible && current != suppressed ? current : null;
        bool show = sprite != null && !GameplayHotkeys.AnyOverlay;

        if (root.activeSelf != show)
        {
            root.SetActive(show);
            if (show)
                shownAt = Time.unscaledTime;
        }

        if (!show)
            return;

        if (evidenceImage.sprite != sprite)
        {
            evidenceImage.sprite = sprite;
            frameFitter.aspectRatio = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
            shownAt = Time.unscaledTime;
        }

        AnimateCorners();
        UpdateSweep(sprite);
        UpdateFrameColor(sprite);
        UpdateStamp(sprite);

        // Cerca de la puerta: la indicación de qué hacer (E/F) va dentro del visor, grande y fija,
        // porque la del HUD queda tapada por el visor.
        string near = PlayerInteractor.NearDoorPrompt;
        hintText.text = !string.IsNullOrEmpty(near)
            ? NearDoorHint(current)
            : PlayerInteractor.ReadingFromFar ? FarHint : NearHint;
        hintText.fontSize = !string.IsNullOrEmpty(near) ? 36 : 30;
        UpdateCallout();
    }

    /// <summary>Tecla resaltada en dorado y entre corchetes (TMP dibuja &lt;mark&gt; encima del texto, por eso no se usa).</summary>
    public static string KeyCap(string key) =>
        $"<color=#FFC94D><b>[{key}]</b></color>";

    /// <summary>Ayuda al estar al alcance de la puerta: teclas resaltadas y el resultado del escaneo en un color fuerte.</summary>
    public static string NearDoorHint(Sprite email)
    {
        string status = "";
        if (TryGetScanResult(email, out bool safe))
            status = safe
                ? "   <color=#6CF29A><b>SEGURA</b></color>"
                : "   <color=#FF7A7A><b>PHISHING</b></color>";
        return $"{KeyCap("E")} Elegir esta puerta{status}     <size=80%>{KeyCap("F")} escanear    {KeyCap("Tab")} cerrar</size>";
    }

    public const string FarHint = "Lo estás leyendo desde lejos: acércate a la puerta para elegirla (E) o escanearla (F).  Tab o clic derecho para cerrar";

    // ---------------- aviso grande que parpadea (p. ej. «Acércate…», «No te quedan escaneos»)

    public const string GetCloserToChoose = "Acércate a la puerta para elegirla";
    public const string GetCloserToScan = "Acércate a la puerta para escanearla";
    public const string NoScansLeft = "No te quedan escaneos";
    public const string ChooseFromFront = "Elige la puerta desde el frente";
    public const float CalloutSeconds = 1.6f;

    private TextMeshProUGUI callout;
    private float calloutAt = -10f;
    private Color calloutColor;

    public static string LastCallout { get; private set; }

    /// <summary>Aviso grande y parpadeante en el centro del visor (dorado por defecto).</summary>
    public static void Flash(string text, bool warning = false)
    {
        LastCallout = text;
        EvidenceViewerUI v = Ensure();
        v.calloutColor = warning ? new Color(1f, 0.38f, 0.33f, 1f) : new Color(1f, 0.8f, 0.3f, 1f);
        if (v.callout != null)
            v.callout.text = text;
        v.calloutAt = Time.unscaledTime;
        flashSprite = null;
        v.cornerFlashAt = Time.unscaledTime;
    }

    private float cornerFlashAt = -10f;

    private void BuildCallout()
    {
        var go = new GameObject("AvisoGrande", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(root.transform, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = new Vector2(0.05f, 0.42f);
        r.anchorMax = new Vector2(0.95f, 0.60f);
        r.offsetMin = r.offsetMax = Vector2.zero;
        callout = go.GetComponent<TextMeshProUGUI>();
        callout.fontSize = 78;
        callout.fontStyle = FontStyles.Bold;
        callout.alignment = TextAlignmentOptions.Center;
        callout.outlineWidth = 0.22f;
        callout.outlineColor = new Color32(20, 16, 6, 255);
        callout.raycastTarget = false;
        callout.gameObject.SetActive(false);
    }

    private void UpdateCallout()
    {
        if (callout == null)
            return;
        float t = Time.unscaledTime - calloutAt;
        bool on = t < CalloutSeconds;
        if (callout.gameObject.activeSelf != on)
            callout.gameObject.SetActive(on);
        if (!on)
            return;
        // Tres parpadeos fuertes y un leve «golpe» de escala al aparecer.
        float blink = Mathf.Abs(Mathf.Cos(t / CalloutSeconds * Mathf.PI * 3f));
        Color c = calloutColor;
        c.a = Mathf.Lerp(0.25f, 1f, blink) * Mathf.Clamp01((CalloutSeconds - t) / 0.25f);
        callout.color = c;
        callout.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Max(0f, 1f - t / 0.2f));
    }
    public const string NearHint = "Revisa el remitente, «Responder a» y el enlace de abajo.  Tab o clic derecho para cerrar";

    // Esquinas doradas como la mira del modo ampliar: al aparecer se cierran sobre el correo
    // («fijando» la lectura) y luego laten suave mientras se lee.
    public const float CornerGap = 14f;

    private RectTransform BuildCorners(RectTransform frame)
    {
        var go = new GameObject("Esquinas", typeof(RectTransform));
        go.transform.SetParent(frame, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(-CornerGap, -CornerGap);
        r.offsetMax = new Vector2(CornerGap, CornerGap);

        Color c = FrameDefault;
        const float len = 70f, thick = 7f;
        foreach (var corner in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
        {
            cornerImages.Add(Bar(r, corner, new Vector2(len, thick), c));
            cornerImages.Add(Bar(r, corner, new Vector2(thick, len), c));
        }
        return r;
    }

    private static RectTransform SweepBar(RectTransform parent, Color color)
    {
        var go = new GameObject("Barra", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        go.SetActive(false);
        return (RectTransform)go.transform;
    }

    private void UpdateSweep(Sprite current)
    {
        ScannerSystem scanner = ScannerSystem.Instance;
        bool scanning = scanner != null && scanner.IsScanning && scanner.ScanningEvidence == current;
        if (sweepLine.gameObject.activeSelf != scanning)
        {
            sweepLine.gameObject.SetActive(scanning);
            sweepTrail.gameObject.SetActive(scanning);
        }
        if (scanning)
            DoorScanSweep.SetProgress(sweepLine, sweepTrail, scanner.ScanProgress, downward: true); // de arriba hacia abajo
    }

    private void UpdateFrameColor(Sprite current)
    {
        Color c = FrameColorFor(current);

        // Intento de E/F desde lejos (o sin escaneos): las esquinas parpadean con el color del aviso.
        float sinceCallout = Time.unscaledTime - cornerFlashAt;
        if (sinceCallout < CalloutSeconds)
        {
            float b = Mathf.Abs(Mathf.Cos(sinceCallout / CalloutSeconds * Mathf.PI * 3f));
            c = Color.Lerp(c, calloutColor, b);
            if (corners != null)
                corners.localScale = Vector3.one * (1f + 0.025f * b);
            foreach (Image img in cornerImages)
                img.color = c;
            return;
        }

        // Destello al recibir el resultado: el marco brilla y engrosa un instante.
        float since = current == flashSprite ? Time.unscaledTime - flashAt : 10f;
        float flash = since < 0.6f ? Mathf.Abs(Mathf.Sin(since / 0.6f * Mathf.PI * 2f)) : 0f;
        c = Color.Lerp(c, Color.white, flash * 0.6f);
        foreach (Image img in cornerImages)
            img.color = c;
        if (flash > 0f && corners != null)
            corners.localScale = Vector3.one * (1f + 0.02f * flash);
        else if (corners != null)
            corners.localScale = Vector3.one;
    }

    // Sello «PHISHING» / «SEGURO» sobre el borde superior del correo, tras escanearlo.
    private GameObject stamp;
    private Image stampImage;
    private TextMeshProUGUI stampText;

    private void BuildStamp(RectTransform frame)
    {
        stamp = new GameObject("Sello", typeof(RectTransform), typeof(Image));
        stamp.transform.SetParent(frame, false);
        var r = (RectTransform)stamp.transform;
        // Sello en el centro del correo, inclinado, semitransparente: se lee el correo a través.
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(620f, 150f);
        r.localRotation = Quaternion.Euler(0f, 0f, 12f);
        stampImage = stamp.GetComponent<Image>();
        stampImage.raycastTarget = false;
        // Borde del sello (4 lados) en vez de un fondo lleno.
        stampEdges.Clear();
        stampEdges.Add(StampEdge(r, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -10), Vector2.zero));
        stampEdges.Add(StampEdge(r, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 10)));
        stampEdges.Add(StampEdge(r, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(10, 0)));
        stampEdges.Add(StampEdge(r, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-10, 0), Vector2.zero));

        var t = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        t.transform.SetParent(r, false);
        var tr = (RectTransform)t.transform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        stampText = t.GetComponent<TextMeshProUGUI>();
        stampText.fontSize = 96;
        stampText.fontStyle = FontStyles.Bold;
        stampText.characterSpacing = 10f;
        stampText.alignment = TextAlignmentOptions.Center;
        stampText.color = new Color(1f, 1f, 1f, 0.8f);
        stampText.raycastTarget = false;
        stamp.SetActive(false);
    }

    private void UpdateStamp(Sprite current)
    {
        if (stamp == null)
            return;
        bool scanned = TryGetScanResult(current, out bool safe);
        if (stamp.activeSelf != scanned)
            stamp.SetActive(scanned);
        if (!scanned)
            return;
        stampText.text = DoorScanLabel.TextFor(safe);
        Color c = safe ? DoorScanLabel.SafeColor : DoorScanLabel.PhishingColor;
        // Parpadeo suave, siempre visible (entre 45 % y 80 %).
        float a = Mathf.Lerp(0.45f, 0.8f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.5f));
        stampImage.color = new Color(c.r, c.g, c.b, a * 0.18f);
        stampText.color = new Color(c.r, c.g, c.b, a);
        foreach (Image e in stampEdges)
            e.color = new Color(c.r, c.g, c.b, a);
    }

    private readonly System.Collections.Generic.List<Image> stampEdges = new System.Collections.Generic.List<Image>();

    private static Image StampEdge(RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = new GameObject("BordeSello", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = oMin; r.offsetMax = oMax;
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private static Image Bar(Transform parent, Vector2 corner, Vector2 size, Color color)
    {
        var go = new GameObject("Esquina", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = corner;
        r.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private void AnimateCorners()
    {
        if (corners == null)
            return;

        float t = Time.unscaledTime - shownAt;
        float lockOn = Mathf.Clamp01(t / 0.22f);
        float ease = 1f - Mathf.Pow(1f - lockOn, 3f);
        float gap = Mathf.Lerp(CornerGap + 60f, CornerGap, ease) + (lockOn >= 1f ? 4f * Mathf.Sin(t * 4f) : 0f);
        corners.offsetMin = new Vector2(-gap, -gap);
        corners.offsetMax = new Vector2(gap, gap);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
