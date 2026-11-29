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

    private void Awake()
    {
        EnsureScansText();
    }

    private void Update()
    {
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
        if (timerText != null)
            timerText.text = $"Tiempo: {displayedSecond} s";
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
