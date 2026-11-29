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
    }

    /// <summary>Texto de la línea fija: «Mantén F para escanear · Tab para ampliar», y debajo los escaneos.</summary>
    public static string ScanHint(int scansLeft, int maxScans)
    {
        string count = maxScans <= 0 ? "ilimitados" : $"{scansLeft}/{maxScans}";
        string color = maxScans > 0 && scansLeft <= 0 ? "#E06060" : "#F4B740";
        return $"Mantén <b>F</b> para escanear · <b>Tab</b> para ampliar\nEscaneos: <color={color}><b>{count}</b></color>";
    }

    private void RefreshScanHint()
    {
        if (scanHintText == null)
            return;

        ScannerSystem scanner = ScannerSystem.Instance;
        int max = scanner != null ? scanner.MaxScansPerLevel : 0;
        int left = scanner != null ? Mathf.Max(0, max - scanner.ScansUsedThisLevel) : 0;
        if (left == lastScansLeft && max == lastScansMax)
            return;

        lastScansLeft = left;
        lastScansMax = max;
        scanHintText.text = ScanHint(left, max);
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
        rect.anchorMax = new Vector2(1f, 0.83f);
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
        if (statusText != null)
            statusText.text = "Escaneando...";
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
