using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TabletUI : MonoBehaviour
{
    public static TabletUI Instance { get; private set; }

    /// <summary>Correo que muestra la tableta en este momento (null si no apunta a una puerta).</summary>
    public Sprite CurrentEvidence => evidenceImage != null && evidenceImage.enabled ? evidenceImage.sprite : null;

    [Header("References")]
    [SerializeField] private Image evidenceImage;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("Default")]
    [SerializeField] private string defaultText = "Sistema de verificación listo.";

    [Header("Ayuda fija del escáner")]
    [Tooltip("Línea fija al pie de la tableta: cómo escanear y cuántos escaneos quedan. Se crea sola si queda vacía.")]
    [SerializeField] private TextMeshProUGUI scanHintText;

    private int lastScansLeft = int.MinValue;
    private int lastScansMax = int.MinValue;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            GameLog.Warn("TabletUI", "Hay más de una TabletUI en la escena; se usará la primera.");
            return;
        }

        Instance = this;
        EnsureScanHint();
        ClearTablet();
    }

    private void Update()
    {
        RefreshScanHint();
        UpdateNoScansFlash();
    }

    /// <summary>Texto de la línea fija: controles de la tableta y, debajo, los escaneos que quedan.</summary>
    public static string ScanHint(int scansLeft, int maxScans)
    {
        return ScanHint(scansLeft, maxScans, false);
    }

    /// <summary>Con el modo ampliar activo, «Tab» se ve como una tecla encendida (fondo dorado).</summary>
    public static string ScanHint(int scansLeft, int maxScans, bool expandOn)
    {
        string count = maxScans <= 0 ? "ilimitados" : $"{scansLeft}/{maxScans}";
        string color = maxScans > 0 && scansLeft <= 0 ? "#E06060" : "#F4B740";
        string scan = maxScans > 0 && scansLeft <= 0
            ? "<color=#E06060><b>F</b> escanear</color>"
            : "<b>F</b> escanear";
        string tab = expandOn
            ? "<mark=#F4B74059><color=#FFD27A> <b>Tab</b>/<b>clic der.</b> ampliar </color></mark>"
            : "<color=#8A97A8><b>Tab</b>/<b>clic der.</b> ampliar</color>";
        return $"{tab} · {scan}\nEscaneos: <color={color}><b>{count}</b></color> · <b>F1</b> ayuda";
    }

    private bool lastExpandOn;

    private float noScansFlashAt = -10f;

    /// <summary>Se intentó escanear sin escaneos: la línea del escáner parpadea en rojo.</summary>
    public void FlashNoScans()
    {
        noScansFlashAt = Time.unscaledTime;
        if (statusText != null)
            statusText.text = "<color=#E06060><b>No te quedan escaneos</b></color>";
    }

    private void UpdateNoScansFlash()
    {
        if (scanHintText == null)
            return;
        float t = Time.unscaledTime - noScansFlashAt;
        if (t < 1.5f)
        {
            float b = Mathf.Abs(Mathf.Cos(t / 1.5f * Mathf.PI * 3f));
            scanHintText.color = Color.Lerp(statusText != null ? statusText.color : Color.white, new Color(1f, 0.35f, 0.3f), b);
            scanHintText.transform.localScale = Vector3.one * (1f + 0.08f * b);
        }
        else if (scanHintText.transform.localScale != Vector3.one)
        {
            scanHintText.transform.localScale = Vector3.one;
            if (statusText != null) scanHintText.color = statusText.color;
        }
    }

    // ------------------------------------------------------------------ barra de escaneo (0 a 100 %)

    private RectTransform scanBar;
    private RectTransform scanBarFill;

    /// <summary>Progreso del escaneo, de 0 a 1.</summary>
    public void ShowScanProgress(float progress)
    {
        EnsureScanBar();
        progress = Mathf.Clamp01(progress);
        if (scanBar != null)
        {
            scanBar.gameObject.SetActive(true);
            scanBarFill.anchorMax = new Vector2(progress, 1f);
        }

        if (statusText != null)
            statusText.text = $"Escaneando... {Mathf.FloorToInt(progress * 100f)} %";
    }

    public void ShowStatus(string text)
    {
        if (statusText != null)
            statusText.text = text;
    }

    public void HideScanProgress()
    {
        if (scanBar != null)
            scanBar.gameObject.SetActive(false);
    }

    private void EnsureScanBar()
    {
        if (scanBar != null || statusText == null)
            return;

        var bg = new GameObject("BarraEscaneo", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(statusText.transform.parent, false);
        scanBar = (RectTransform)bg.transform;
        scanBar.anchorMin = new Vector2(0.08f, 0.815f);
        scanBar.anchorMax = new Vector2(0.92f, 0.833f);
        scanBar.offsetMin = scanBar.offsetMax = Vector2.zero;
        var bgImage = bg.GetComponent<Image>();
        bgImage.color = new Color(0f, 0f, 0f, 0.65f);
        bgImage.raycastTarget = false;

        var fill = new GameObject("Relleno", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(scanBar, false);
        scanBarFill = (RectTransform)fill.transform;
        scanBarFill.anchorMin = Vector2.zero;
        scanBarFill.anchorMax = new Vector2(0f, 1f);
        scanBarFill.offsetMin = new Vector2(3f, 3f);
        scanBarFill.offsetMax = new Vector2(-3f, -3f);
        var fillImage = fill.GetComponent<Image>();
        fillImage.color = new Color(0.96f, 0.72f, 0.25f);
        fillImage.raycastTarget = false;
        bg.SetActive(false);
    }

    private void RefreshScanHint()
    {
        if (scanHintText == null)
            return;

        ScannerSystem scanner = ScannerSystem.Instance;
        int max = scanner != null ? scanner.MaxScansPerLevel : 0;
        int left = scanner != null ? Mathf.Max(0, max - scanner.ScansUsedThisLevel) : 0;
        bool expandOn = EvidenceViewerUI.IsVisible;
        if (left == lastScansLeft && max == lastScansMax && expandOn == lastExpandOn)
            return;

        lastScansLeft = left;
        lastScansMax = max;
        lastExpandOn = expandOn;
        scanHintText.text = ScanHint(left, max, expandOn);
    }

    // Reserva una franja justo debajo del estado (la parte de la tableta que siempre se ve en pantalla)
    // y crea ahí la línea fija; la imagen del correo se achica un poco.
    private void EnsureScanHint()
    {
        if (scanHintText != null || statusText == null)
            return;

        if (evidenceImage != null)
        {
            RectTransform img = evidenceImage.rectTransform;
            img.anchorMax = new Vector2(img.anchorMax.x, 0.695f);
        }

        var go = new GameObject("ScanHint", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(statusText.transform.parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 0.70f);
        rect.anchorMax = new Vector2(1f, 0.81f);
        rect.offsetMin = new Vector2(12f, 4f);
        rect.offsetMax = new Vector2(-12f, -2f);

        scanHintText = go.GetComponent<TextMeshProUGUI>();
        scanHintText.font = statusText.font;
        scanHintText.fontSize = 20;
        scanHintText.enableAutoSizing = true;
        scanHintText.fontSizeMin = 12;
        scanHintText.fontSizeMax = 26;
        scanHintText.alignment = TextAlignmentOptions.Center;
        scanHintText.color = statusText.color;
        scanHintText.raycastTarget = false;
        RefreshScanHint();
    }

    public void ShowEvidence(Sprite sprite)
    {
        if (evidenceImage != null)
        {
            evidenceImage.enabled = sprite != null;
            evidenceImage.sprite = sprite;
        }

        if (statusText != null)
            statusText.text = "Evidencia detectada.";
    }

    public void ShowScanning()
    {
        ShowScanProgress(0f);
    }

    public void ShowResult(bool safe)
    {
        ShowResult(safe, null);
    }

    // El detalle explica qué indicadores sustentan el resultado (ver SecurityFeedbackCatalog).
    // Si el texto no entra en la tableta, activar Auto Size o Overflow "Ellipsis/Scroll" en el TMP.
    public void ShowResult(bool safe, string detail)
    {
        if (statusText == null)
            return;

        string verdict = safe ? "Puerta segura" : "Puerta insegura";
        statusText.text = string.IsNullOrEmpty(detail) ? verdict : $"{verdict}\n<size=75%>{detail}</size>";
    }

    public void ClearTablet()
    {
        if (evidenceImage != null)
        {
            evidenceImage.sprite = null;
            evidenceImage.enabled = false;
        }

        if (statusText != null)
            statusText.text = defaultText;
    }
    public void ShowEvidenceImageOnly(Sprite sprite)
    {
        if (evidenceImage != null)
        {
            evidenceImage.enabled = sprite != null;
            evidenceImage.sprite = sprite;
        }
    }
}
