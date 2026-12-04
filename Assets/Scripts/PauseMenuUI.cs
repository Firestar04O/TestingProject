using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menú de pausa (Esc): Continuar, Ajustes (volumen general, música/ambiente y efectos) y
/// Volver al Login (con aviso de que se pierde el progreso de la sesión).
/// Se construye solo en tiempo de ejecución.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    private const string Owner = "menu";
    public const string LoseProgressWarning =
        "Si vuelves al Login se perderá el progreso de esta sesión: no se guardará ningún registro.\n\n¿Quieres volver?";

    private static PauseMenuUI instance;

    private GameObject root, mainPanel, settingsPanel, confirmPanel;
    private Slider master, music, sfx, mouse;
    private TextMeshProUGUI masterValue, musicValue, sfxValue, mouseValue;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;

    public static void Toggle()
    {
        if (IsOpen) Ensure().Back();
        else Ensure().Open();
    }

    private static PauseMenuUI Ensure()
    {
        if (instance == null)
        {
            var go = new GameObject("PauseMenuUI");
            instance = go.AddComponent<PauseMenuUI>();
            instance.Build();
        }
        return instance;
    }

    private void Open()
    {
        GamePause.Pause(Owner);
        root.SetActive(true);
        ShowPanel(mainPanel);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>Esc dentro del menú: de Ajustes o del aviso vuelve al menú; desde el menú, continúa.</summary>
    private void Back()
    {
        if (settingsPanel.activeSelf || confirmPanel.activeSelf)
        {
            GameAudio.Play("ui_click", 0.6f);
            ShowPanel(mainPanel);
        }
        else
        {
            Close();
        }
    }

    private void Close()
    {
        GameAudio.Play("ui_click", 0.6f);
        root.SetActive(false);
        GamePause.Resume(Owner);
    }

    private void GoToLogin()
    {
        GameLog.Info("Session", "Sesión descartada desde el menú de pausa (no se guardó registro).");
        root.SetActive(false);
        GamePause.ResetAll();
        EvidenceViewerUI.Hide();
        SessionFlowUI.Instance.Close();
        SessionMetricsRecorder.EndSession();
        SceneManager.LoadScene("Login");
    }

    private void ShowPanel(GameObject panel)
    {
        mainPanel.SetActive(panel == mainPanel);
        settingsPanel.SetActive(panel == settingsPanel);
        confirmPanel.SetActive(panel == confirmPanel);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (panel == settingsPanel)
        {
            master.SetValueWithoutNotify(GameAudio.MasterVolume);
            music.SetValueWithoutNotify(GameAudio.MusicVolume);
            sfx.SetValueWithoutNotify(GameAudio.SfxVolume);
            mouse.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            RefreshValues();
        }
    }

    private float lastPreview;

    // Muestra del volumen de efectos al mover el control, sin saturar.
    private void PreviewSfx()
    {
        if (Time.unscaledTime - lastPreview < 0.2f)
            return;
        lastPreview = Time.unscaledTime;
        GameAudio.Play("ui_click", 0.8f);
    }

    private void RefreshValues()
    {
        masterValue.text = $"{GameAudio.MasterVolume * 100f:0} %";
        musicValue.text = $"{GameAudio.MusicVolume * 100f:0} %";
        sfxValue.text = $"{GameAudio.SfxVolume * 100f:0} %";
        mouseValue.text = $"x{GameSettings.MouseSensitivity:0.0}";
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && IsOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    // ------------------------------------------------------------------ construcción

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        root = Panel(transform, "Fondo", Vector2.zero, Vector2.one, new Color(0.03f, 0.04f, 0.1f, 0.82f));

        mainPanel = Box("Menu", new Vector2(0.36f, 0.25f), new Vector2(0.64f, 0.75f));
        Label(mainPanel.transform, "Pausa", new Vector2(0f, 0.78f), new Vector2(1f, 0.95f), 52, FontStyles.Bold);
        Button(mainPanel.transform, "Continuar", new Vector2(0.1f, 0.54f), new Vector2(0.9f, 0.70f), Close);
        Button(mainPanel.transform, "Ajustes", new Vector2(0.1f, 0.34f), new Vector2(0.9f, 0.50f), () => ShowPanel(settingsPanel));
        Button(mainPanel.transform, "Volver al Login", new Vector2(0.1f, 0.14f), new Vector2(0.9f, 0.30f), () => ShowPanel(confirmPanel));

        settingsPanel = Box("Ajustes", new Vector2(0.3f, 0.12f), new Vector2(0.7f, 0.88f));
        Label(settingsPanel.transform, "Ajustes", new Vector2(0f, 0.88f), new Vector2(1f, 0.98f), 44, FontStyles.Bold);
        master = SliderRow(settingsPanel.transform, "Volumen general", 0.74f, out masterValue, v => { GameAudio.SetVolumes(v, GameAudio.MusicVolume, GameAudio.SfxVolume); RefreshValues(); });
        music = SliderRow(settingsPanel.transform, "Música y ambiente", 0.62f, out musicValue, v => { GameAudio.SetVolumes(GameAudio.MasterVolume, v, GameAudio.SfxVolume); RefreshValues(); });
        sfx = SliderRow(settingsPanel.transform, "Efectos de sonido", 0.50f, out sfxValue, v => { GameAudio.SetVolumes(GameAudio.MasterVolume, GameAudio.MusicVolume, v); RefreshValues(); PreviewSfx(); });
        mouse = SliderRow(settingsPanel.transform, "Sensibilidad del mouse", 0.38f, out mouseValue, v => { GameSettings.MouseSensitivity = v; RefreshValues(); },
            GameSettings.MinSensitivity, GameSettings.MaxSensitivity);
        VideoToggleRow(settingsPanel.transform, 0.24f);
        Button(settingsPanel.transform, "Volver", new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.15f), () => ShowPanel(mainPanel));

        confirmPanel = Box("Aviso", new Vector2(0.3f, 0.3f), new Vector2(0.7f, 0.7f));
        Label(confirmPanel.transform, "¿Volver al Login?", new Vector2(0f, 0.78f), new Vector2(1f, 0.95f), 44, FontStyles.Bold);
        Label(confirmPanel.transform, LoseProgressWarning, new Vector2(0.08f, 0.32f), new Vector2(0.92f, 0.76f), 30, FontStyles.Normal);
        Button(confirmPanel.transform, "Sí, volver", new Vector2(0.08f, 0.08f), new Vector2(0.47f, 0.26f), GoToLogin, new Color(0.88f, 0.38f, 0.35f));
        Button(confirmPanel.transform, "Cancelar", new Vector2(0.53f, 0.08f), new Vector2(0.92f, 0.26f), () => ShowPanel(mainPanel));

        root.SetActive(false);
    }

    private GameObject Box(string name, Vector2 min, Vector2 max)
    {
        GameObject box = Panel(root.transform, name, min, max, new Color(0.10f, 0.12f, 0.26f, 0.98f));
        return box;
    }

    private static GameObject Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform, min, max);
        go.GetComponent<Image>().color = color;
        return go;
    }

    private static TextMeshProUGUI Label(Transform parent, string text, Vector2 min, Vector2 max, float size, FontStyles style)
    {
        var go = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform, min, max);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    private static Button Button(Transform parent, string label, Vector2 min, Vector2 max, Action onClick, Color? color = null)
    {
        GameObject go = Panel(parent, "Boton", min, max, color ?? new Color(0.96f, 0.72f, 0.25f));
        var button = go.AddComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.85f);
        button.colors = colors;
        button.onClick.AddListener(() => { GameAudio.Play("ui_click", 0.6f); onClick(); });
        TextMeshProUGUI t = Label(go.transform, label, Vector2.zero, Vector2.one, 32, FontStyles.Bold);
        t.color = new Color(0.12f, 0.11f, 0.3f);
        return button;
    }

    public const string VideoOptionLabel = "Permitir video de respuesta";

    // Interruptor Sí/No: mostrar o no el video del cartero / ladrón al elegir una puerta.
    private void VideoToggleRow(Transform parent, float y)
    {
        TextMeshProUGUI l = Label(parent, VideoOptionLabel, new Vector2(0.06f, y), new Vector2(0.62f, y + 0.12f), 28, FontStyles.Normal);
        l.alignment = TextAlignmentOptions.MidlineLeft;
        TextMeshProUGUI state = null;
        Button b = null;
        Action paint = () =>
        {
            bool on = GameSettings.AllowFeedbackVideo;
            state.text = on ? "Sí" : "No";
            b.GetComponent<Image>().color = on ? new Color(0.36f, 0.82f, 0.52f) : new Color(0.55f, 0.58f, 0.66f);
        };
        b = Button(parent, "Sí", new Vector2(0.66f, y + 0.02f), new Vector2(0.94f, y + 0.10f), () =>
        {
            GameSettings.AllowFeedbackVideo = !GameSettings.AllowFeedbackVideo;
            paint();
        });
        state = b.GetComponentInChildren<TextMeshProUGUI>();
        paint();
    }

    private Slider SliderRow(Transform parent, string label, float y, out TextMeshProUGUI value, Action<float> onChange,
        float min = 0f, float max = 1f)
    {
        TextMeshProUGUI l = Label(parent, label, new Vector2(0.06f, y), new Vector2(0.40f, y + 0.12f), 28, FontStyles.Normal);
        l.alignment = TextAlignmentOptions.MidlineLeft;
        value = Label(parent, "100 %", new Vector2(0.82f, y), new Vector2(0.96f, y + 0.12f), 28, FontStyles.Bold);

        GameObject sliderGo = new GameObject("Slider", typeof(RectTransform));
        sliderGo.transform.SetParent(parent, false);
        Stretch((RectTransform)sliderGo.transform, new Vector2(0.42f, y + 0.035f), new Vector2(0.80f, y + 0.085f));

        GameObject bg = Panel(sliderGo.transform, "Fondo", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.18f));
        bg.GetComponent<Image>().raycastTarget = true;
        var fillArea = new GameObject("Relleno", typeof(RectTransform));
        fillArea.transform.SetParent(sliderGo.transform, false);
        Stretch((RectTransform)fillArea.transform, Vector2.zero, Vector2.one);
        GameObject fill = Panel(fillArea.transform, "Barra", Vector2.zero, Vector2.one, new Color(0.96f, 0.72f, 0.25f));
        var handleArea = new GameObject("Tirador", typeof(RectTransform));
        handleArea.transform.SetParent(sliderGo.transform, false);
        Stretch((RectTransform)handleArea.transform, Vector2.zero, Vector2.one);
        GameObject handle = Panel(handleArea.transform, "Perilla", Vector2.zero, new Vector2(0f, 1f), Color.white);
        var hr = (RectTransform)handle.transform;
        hr.sizeDelta = new Vector2(22f, 18f);

        var slider = sliderGo.AddComponent<Slider>();
        slider.fillRect = (RectTransform)fill.transform;
        slider.handleRect = hr;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        // El rango se fija antes de escuchar cambios: si no, ajustarlo dispararía onChange con un valor falso.
        slider.minValue = min;
        slider.maxValue = max;
        slider.onValueChanged.AddListener(v => onChange(v));
        return slider;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
