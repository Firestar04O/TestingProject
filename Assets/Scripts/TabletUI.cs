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

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            GameLog.Warn("TabletUI", "Hay más de una TabletUI en la escena; se usará la primera.");
            return;
        }

        Instance = this;
        ClearTablet();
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
