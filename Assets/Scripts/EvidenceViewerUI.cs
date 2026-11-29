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
    private TextMeshProUGUI hintText;
    private bool visible;

    public static bool IsVisible => instance != null && instance.visible;

    public static void Show()
    {
        Ensure().SetVisible(true);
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

        var imageGo = new GameObject("Evidencia", typeof(RectTransform), typeof(Image));
        imageGo.transform.SetParent(root.transform, false);
        var imageRect = (RectTransform)imageGo.transform;
        imageRect.anchorMin = new Vector2((1f - widthFraction) / 2f, 0.12f);
        imageRect.anchorMax = new Vector2(1f - (1f - widthFraction) / 2f, 0.94f);
        imageRect.offsetMin = imageRect.offsetMax = Vector2.zero;
        evidenceImage = imageGo.GetComponent<Image>();
        evidenceImage.preserveAspect = true;
        evidenceImage.raycastTarget = false;

        var hintGo = new GameObject("Ayuda", typeof(RectTransform), typeof(TextMeshProUGUI));
        hintGo.transform.SetParent(root.transform, false);
        var hintRect = (RectTransform)hintGo.transform;
        hintRect.anchorMin = new Vector2(0.1f, 0.02f);
        hintRect.anchorMax = new Vector2(0.9f, 0.1f);
        hintRect.offsetMin = hintRect.offsetMax = Vector2.zero;
        hintText = hintGo.GetComponent<TextMeshProUGUI>();
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.fontSize = 30;
        hintText.color = Color.white;
        hintText.raycastTarget = false;

        SetVisible(false);
    }

    private void SetVisible(bool value)
    {
        visible = value;
        if (root != null)
            root.SetActive(value);

        if (value)
            Refresh();
    }

    private void Update()
    {
        if (visible)
            Refresh();
    }

    // Muestra el correo de la puerta que el jugador está mirando (el mismo que la tableta).
    private void Refresh()
    {
        Sprite sprite = TabletUI.Instance != null ? TabletUI.Instance.CurrentEvidence : null;
        evidenceImage.enabled = sprite != null;
        if (evidenceImage.sprite != sprite)
            evidenceImage.sprite = sprite;

        hintText.text = sprite != null
            ? "Revisa el remitente, «Responder a» y el enlace de abajo.  Tab para volver"
            : "Apunta a una puerta para ver su correo.  Tab para volver";
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
