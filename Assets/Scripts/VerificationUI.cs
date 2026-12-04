using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class VerificationUI : MonoBehaviour
{
    [Header("HUD Groups")]
    [SerializeField] private GameObject hudCommon;
    [SerializeField] private GameObject hudExploration;
    [SerializeField] private GameObject hudVerification;
    [SerializeField] private GameObject hudPause;

    [Header("Common UI")]
    [SerializeField] private TMP_Text strikesText;

    [Header("Verification UI")]
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text integrityText;
    [SerializeField] private Slider integritySlider;
    [Tooltip("Escaneos disponibles en el nivel. Si queda vacío se crea a partir del texto del tiempo.")]
    [SerializeField] private TMP_Text scansText;

    private int lastScansLeft = int.MinValue;

    // Reloj grande arriba al centro (más visible que la línea del panel).
    private RectTransform bigTimer;
    private TextMeshProUGUI bigTimerText;
    private Image bigTimerBackground;
    private int bigTimerSeconds = -1;
    public const int UrgentSeconds = 10;

    private void Awake()
    {
        EnsureScansText();
        EnsureBigTimer();
    }

    private void EnsureBigTimer()
    {
        if (bigTimer != null || timerText == null)
            return;

        Canvas canvas = timerText.canvas != null ? timerText.canvas.rootCanvas : null;
        if (canvas == null)
            return;

        var go = new GameObject("RelojGrande", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvas.transform, false);
        bigTimer = (RectTransform)go.transform;
        bigTimer.anchorMin = bigTimer.anchorMax = new Vector2(0.5f, 1f);
        bigTimer.pivot = new Vector2(0.5f, 1f);
        bigTimer.anchoredPosition = new Vector2(0f, -18f);
        bigTimer.sizeDelta = new Vector2(230f, 96f);
        bigTimerBackground = go.GetComponent<Image>();
        bigTimerBackground.color = new Color(0.06f, 0.08f, 0.18f, 0.82f);
        bigTimerBackground.raycastTarget = false;

        var textGo = new GameObject("Segundos", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(bigTimer, false);
        var tr = (RectTransform)textGo.transform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        bigTimerText = textGo.GetComponent<TextMeshProUGUI>();
        bigTimerText.font = timerText.font;
        bigTimerText.fontSize = 64;
        bigTimerText.fontStyle = FontStyles.Bold;
        bigTimerText.alignment = TextAlignmentOptions.Center;
        bigTimerText.color = Color.white;
        bigTimerText.raycastTarget = false;
        go.SetActive(false);

        // Objetivo siempre visible bajo el reloj (en las pruebas, al empezar no quedaba claro qué puerta elegir).
        var obj = new GameObject("Objetivo", typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(canvas.transform, false);
        objective = (RectTransform)obj.transform;
        objective.anchorMin = objective.anchorMax = new Vector2(0.5f, 1f);
        objective.pivot = new Vector2(0.5f, 1f);
        objective.anchoredPosition = new Vector2(0f, -122f);
        objective.sizeDelta = new Vector2(820f, 50f);
        var objBg = obj.GetComponent<Image>();
        objBg.color = new Color(0.06f, 0.08f, 0.18f, 0.72f);
        objBg.raycastTarget = false;
        var objTextGo = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        objTextGo.transform.SetParent(objective, false);
        var otr = (RectTransform)objTextGo.transform;
        otr.anchorMin = Vector2.zero; otr.anchorMax = Vector2.one; otr.offsetMin = otr.offsetMax = Vector2.zero;
        var objText = objTextGo.GetComponent<TextMeshProUGUI>();
        objText.font = timerText.font;
        objText.text = ObjectiveText;
        objText.fontSize = 28;
        objText.alignment = TextAlignmentOptions.Center;
        objText.color = Color.white;
        objText.raycastTarget = false;
        obj.SetActive(false);
    }

    public const string ObjectiveText = "Objetivo: elige la puerta con el correo <color=#5BE08A><b>SEGURO</b></color> (el legítimo)";
    private RectTransform objective;

    /// <summary>Texto del reloj grande: «0:45».</summary>
    public static string FormatSeconds(int seconds)
    {
        seconds = Mathf.Max(0, seconds);
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    private void UpdateBigTimer()
    {
        if (bigTimer == null)
            return;

        bool inVerification = hudVerification != null && hudVerification.activeInHierarchy;
        if (objective != null && objective.gameObject.activeSelf != inVerification)
            objective.gameObject.SetActive(inVerification);

        bool show = inVerification && bigTimerSeconds >= 0;
        if (bigTimer.gameObject.activeSelf != show)
            bigTimer.gameObject.SetActive(show);
        if (!show)
            return;

        bool urgent = bigTimerSeconds <= UrgentSeconds;
        bigTimerText.color = urgent ? new Color(1f, 0.35f, 0.3f) : Color.white;
        bigTimerBackground.color = urgent ? new Color(0.30f, 0.05f, 0.06f, 0.88f) : new Color(0.06f, 0.08f, 0.18f, 0.82f);

        // En los últimos segundos late una vez por segundo (se detiene con la pausa).
        float beat = urgent ? Mathf.Pow(1f - Mathf.Repeat(Time.time, 1f), 3f) : 0f;
        bigTimer.localScale = Vector3.one * (1f + 0.12f * beat);
    }

    private void Update()
    {
        UpdateBigTimer();

        if (scansText == null || hudVerification == null || !hudVerification.activeInHierarchy)
            return;

        ScannerSystem scanner = ScannerSystem.Instance;
        if (scanner == null || scanner.MaxScansPerLevel <= 0)
        {
            scansText.text = "";
            return;
        }

        int left = Mathf.Max(0, scanner.MaxScansPerLevel - scanner.ScansUsedThisLevel);
        if (left == lastScansLeft)
            return;

        lastScansLeft = left;
        scansText.text = left > 0
            ? $"Escaneos disponibles: {left} (mantén F)"
            : "Escaneos disponibles: 0";
    }

    // Copia la línea del tiempo debajo de la barra de integridad y agranda el panel lo justo.
    private void EnsureScansText()
    {
        if (scansText != null || timerText == null || hudVerification == null)
            return;

        GameObject copy = Instantiate(timerText.gameObject, timerText.transform.parent);
        copy.name = "ScansText";
        copy.transform.SetAsLastSibling();
        scansText = copy.GetComponent<TMP_Text>();
        scansText.text = "";

        var rect = (RectTransform)copy.transform;
        var reference = integritySlider != null ? (RectTransform)integritySlider.transform : (RectTransform)timerText.transform;
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, reference.anchoredPosition.y - 36f);

        var panel = hudVerification.transform as RectTransform;
        if (panel != null)
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, panel.sizeDelta.y + 34f);
    }

    public void ShowExplorationUI()
    {
        if (hudCommon != null)
            hudCommon.SetActive(true);

        if (hudExploration != null)
            hudExploration.SetActive(true);

        if (hudVerification != null)
            hudVerification.SetActive(false);

        if (hudPause != null)
            hudPause.SetActive(false);
    }

    public void ShowVerificationUI()
    {
        if (hudCommon != null)
            hudCommon.SetActive(true);

        if (hudExploration != null)
            hudExploration.SetActive(false);

        if (hudVerification != null)
            hudVerification.SetActive(true);

        if (hudPause != null)
            hudPause.SetActive(false);
    }

    public void ShowPauseUI()
    {
        if (hudPause != null)
            hudPause.SetActive(true);
    }

    public void HidePauseUI()
    {
        if (hudPause != null)
            hudPause.SetActive(false);
    }

    private int totalLevels = 4;

    public void UpdateLevel(int currentLevel)
    {
        UpdateLevel(currentLevel, totalLevels);
    }

    // El total viene de VerificationManager.LevelCount: si se agregan niveles en el
    // Inspector, el HUD ya no queda fijo en "de 4".
    public void UpdateLevel(int currentLevel, int levelCount)
    {
        if (levelCount > 0)
            totalLevels = levelCount;

        if (levelText != null)
            levelText.text = $"Nivel {currentLevel} de {totalLevels}";
    }

    public void UpdateTimer(float currentTime)
    {
        UpdateTimer(Mathf.CeilToInt(currentTime));
    }

    public void UpdateTimer(int displayedSecond)
    {
        // El reloj grande reemplaza a la línea del panel.
        if (timerText != null)
            timerText.text = bigTimer != null ? "" : $"Tiempo: {displayedSecond} s";

        bigTimerSeconds = displayedSecond;
        if (bigTimerText != null)
            bigTimerText.text = FormatSeconds(displayedSecond);
    }

    public void UpdateIntegrity(float currentIntegrity, float maxIntegrity)
    {
        if (integrityText != null)
        {
            float percentage = maxIntegrity > 0f
                ? Mathf.Clamp01(currentIntegrity / maxIntegrity) * 100f
                : 0f;
            integrityText.text = $"Integridad: {percentage:0} %";
        }

        if (integritySlider != null)
            integritySlider.value = maxIntegrity > 0f ? currentIntegrity / maxIntegrity : 0f;
    }

    public void UpdateStrikes(int currentStrikes, int maxStrikes)
    {
        if (strikesText != null)
            strikesText.text = $"Intentos: {currentStrikes} / {maxStrikes}";
    }
}
