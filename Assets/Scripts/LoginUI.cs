using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Pantalla de ingreso. El participante escribe su nombre y la contraseña común de la sesión.
/// Al entrar se abre una sesión nueva con ese nombre (ver SessionMetricsRecorder.BeginSession).
/// También muestra el aviso de que TecsupVerse es una réplica de entrenamiento.
/// </summary>
public class LoginUI : MonoBehaviour
{
    public const string TrainingNotice =
        "TecsupVerse es una réplica de entrenamiento. No es una plataforma oficial: no uses aquí tus contraseñas reales.";

    [SerializeField] private TMP_InputField usernameInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private Button loginButton;
    [SerializeField] private TMP_Text statusText;

    [SerializeField] private AuthenticationManager authManager;
    [SerializeField] private SceneController sceneController;

    [Header("Textos")]
    [SerializeField] private string namePlaceholder = "Escribe tu nombre";
    [SerializeField] private string passwordPlaceholder = "Contraseña de la sesión";
    [SerializeField] private bool showTrainingNotice = true;

    private void Start()
    {
        if (usernameInput != null && usernameInput.placeholder is TMP_Text namePh)
            namePh.text = namePlaceholder;

        if (passwordInput != null && passwordInput.placeholder is TMP_Text passPh)
            passPh.text = passwordPlaceholder;

        if (usernameInput != null)
            usernameInput.characterLimit = AuthenticationManager.MaxNameLength;

        if (showTrainingNotice)
            CreateNotice();

        CreateParticipantNumberField();
        CreateExitButton();

        // Al volver del juego (nuevo participante) el cursor debe estar libre.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnEnable()
    {
        if (usernameInput != null)
        {
            usernameInput.Select();
            usernameInput.ActivateInputField();
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (exitDialog != null && exitDialog.activeSelf) CloseExitDialog();
            else OpenExitDialog();
            return;
        }

        if (exitDialog != null && exitDialog.activeSelf)
            return;

        if (keyboard.tabKey.wasPressedThisFrame)
        {
            bool shiftPressed = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            MoveFocus(shiftPressed);
        }

        // Si cambian el número después del aviso de repetido, el aviso se vuelve a mostrar.
        if (numberInput != null && numberInput.text != confirmedDuplicate)
            confirmedDuplicate = null;

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            Login();
    }

    private void MoveFocus(bool reverse)
    {
        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        var order = new System.Collections.Generic.List<TMP_InputField>();
        if (usernameInput != null) order.Add(usernameInput);
        if (passwordInput != null) order.Add(passwordInput);
        if (numberInput != null) order.Add(numberInput);
        if (order.Count == 0)
            return;

        int index = order.FindIndex(f => f.gameObject == selected);
        index = index < 0 ? 0 : (index + (reverse ? order.Count - 1 : 1)) % order.Count;
        TMP_InputField target = order[index];

        if (target == null)
            return;

        target.Select();
        target.ActivateInputField();
    }

    public void Login()
    {
        if (usernameInput == null || passwordInput == null || authManager == null || sceneController == null)
        {
            SetStatus("La pantalla de acceso no está configurada correctamente.");
            return;
        }

        string participantName = AuthenticationManager.NormalizeName(usernameInput.text);

        if (string.IsNullOrEmpty(participantName) || string.IsNullOrEmpty(passwordInput.text))
        {
            SetStatus("Escribe tu nombre y la contraseña de la sesión.");
            return;
        }

        string number = numberInput != null ? SessionArchive.NormalizeParticipantNumber(numberInput.text) : "";
        if (number.Length > 0 && confirmedDuplicate != numberInput.text && SessionArchive.UsedParticipantNumbers().Contains(number))
        {
            confirmedDuplicate = numberInput.text;
            SetStatus(DuplicateWarning(number));
            return;
        }

        if (loginButton != null)
            loginButton.interactable = false;

        bool success = authManager.ValidateLogin(participantName, passwordInput.text);

        if (success)
        {
            SessionMetricsRecorder.BeginSession(participantName, null, number);
            SetStatus($"Hola, {participantName}. Cargando el campus...");
            sceneController.GoToScene("TesisProject");
        }
        else
        {
            SetStatus("Contraseña incorrecta. Pídela al facilitador de la sesión.");
            passwordInput.text = string.Empty;
            passwordInput.Select();
            passwordInput.ActivateInputField();

            if (loginButton != null)
                loginButton.interactable = true;
        }
    }

    public static string DuplicateWarning(string number) =>
        $"El participante {number} ya tiene una sesión guardada. Si es correcto, pulsa Ingresar otra vez.";

    // ---------------- N.° de participante ----------------

    private TMP_InputField numberInput;
    private string confirmedDuplicate;

    /// <summary>
    /// Campo opcional «N.° de participante» al lado del nombre. Se copia el estilo del campo de nombre
    /// y se llena con el siguiente número libre según TecsupVerse_Resumen.csv.
    /// </summary>
    private void CreateParticipantNumberField()
    {
        if (usernameInput == null || numberInput != null)
            return;

        var userRect = (RectTransform)usernameInput.transform;
        Vector2 min = userRect.anchorMin, max = userRect.anchorMax;
        float split = Mathf.Lerp(min.x, max.x, 0.72f);

        numberInput = Instantiate(usernameInput, userRect.parent);
        numberInput.name = "ParticipantNumberInput";
        numberInput.onSubmit.RemoveAllListeners();
        numberInput.onEndEdit.RemoveAllListeners();
        numberInput.onValueChanged.RemoveAllListeners();
        var numRect = (RectTransform)numberInput.transform;
        numRect.anchorMin = new Vector2(split + 0.015f, min.y);
        numRect.anchorMax = max;
        userRect.anchorMax = new Vector2(split - 0.015f, max.y);

        numberInput.contentType = TMP_InputField.ContentType.IntegerNumber;
        numberInput.characterLimit = 4;
        numberInput.text = SessionArchive.NextParticipantNumber().ToString();
        if (numberInput.placeholder is TMP_Text ph)
            ph.text = "N.°";

        // Etiqueta pequeña encima del campo.
        var labelGo = new GameObject("ParticipantNumberLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(userRect.parent, false);
        var lr = (RectTransform)labelGo.transform;
        lr.anchorMin = new Vector2(numRect.anchorMin.x, max.y);
        lr.anchorMax = new Vector2(max.x, max.y + 0.035f);
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        var label = labelGo.GetComponent<TextMeshProUGUI>();
        label.text = "N.° de participante";
        label.fontSize = 18;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12;
        label.fontSizeMax = 18;
        label.alignment = TextAlignmentOptions.BottomLeft;
        label.color = new Color(0.26f, 0.29f, 0.36f, 1f);
        label.raycastTarget = false;
        if (statusText != null)
            label.font = statusText.font;
    }

    // ---------------- Salir del programa ----------------

    public const string ExitQuestion = "¿Salir de TecsupVerse?";
    private GameObject exitDialog;

    public bool ExitDialogOpen => exitDialog != null && exitDialog.activeSelf;

    private Canvas RootCanvas()
    {
        Canvas canvas = loginButton != null ? loginButton.GetComponentInParent<Canvas>() : FindFirstObjectByType<Canvas>();
        return canvas != null ? canvas.rootCanvas : null;
    }

    private void CreateExitButton()
    {
        Canvas canvas = RootCanvas();
        if (canvas == null || exitDialog != null)
            return;

        Button exit = MakeButton(canvas.transform, "BotonSalir", "Salir", new Color(0.16f, 0.2f, 0.28f, 0.92f), Color.white);
        var er = (RectTransform)exit.transform;
        er.anchorMin = er.anchorMax = er.pivot = new Vector2(1f, 0f);
        er.anchoredPosition = new Vector2(-28f, 28f);
        er.sizeDelta = new Vector2(150f, 52f);
        exit.onClick.AddListener(OpenExitDialog);

        // Diálogo de confirmación (oculto).
        exitDialog = new GameObject("DialogoSalir", typeof(RectTransform), typeof(Image));
        exitDialog.transform.SetParent(canvas.transform, false);
        var dr = (RectTransform)exitDialog.transform;
        dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one;
        dr.offsetMin = dr.offsetMax = Vector2.zero;
        exitDialog.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        var card = new GameObject("Tarjeta", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(exitDialog.transform, false);
        var cr = (RectTransform)card.transform;
        cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
        cr.sizeDelta = new Vector2(560f, 260f);
        card.GetComponent<Image>().color = Color.white;

        var qGo = new GameObject("Pregunta", typeof(RectTransform), typeof(TextMeshProUGUI));
        qGo.transform.SetParent(card.transform, false);
        var qr = (RectTransform)qGo.transform;
        qr.anchorMin = new Vector2(0.06f, 0.5f); qr.anchorMax = new Vector2(0.94f, 0.92f);
        qr.offsetMin = qr.offsetMax = Vector2.zero;
        var q = qGo.GetComponent<TextMeshProUGUI>();
        q.text = ExitQuestion;
        q.fontSize = 34;
        q.fontStyle = FontStyles.Bold;
        q.alignment = TextAlignmentOptions.Center;
        q.color = new Color(0.1f, 0.13f, 0.2f, 1f);
        if (statusText != null) q.font = statusText.font;

        Button cancel = MakeButton(card.transform, "Cancelar", "Cancelar", new Color(0.88f, 0.9f, 0.93f, 1f), new Color(0.1f, 0.13f, 0.2f, 1f));
        var car = (RectTransform)cancel.transform;
        car.anchorMin = new Vector2(0.06f, 0.1f); car.anchorMax = new Vector2(0.47f, 0.4f);
        car.offsetMin = car.offsetMax = Vector2.zero;
        cancel.onClick.AddListener(CloseExitDialog);

        Button quit = MakeButton(card.transform, "ConfirmarSalir", "Salir", new Color(0.78f, 0.2f, 0.22f, 1f), Color.white);
        var qbr = (RectTransform)quit.transform;
        qbr.anchorMin = new Vector2(0.53f, 0.1f); qbr.anchorMax = new Vector2(0.94f, 0.4f);
        qbr.offsetMin = qbr.offsetMax = Vector2.zero;
        quit.onClick.AddListener(QuitApplication);

        exitDialog.SetActive(false);
    }

    private Button MakeButton(Transform parent, string name, string label, Color bg, Color fg)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = bg;
        var tGo = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        tGo.transform.SetParent(go.transform, false);
        var tr = (RectTransform)tGo.transform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        var t = tGo.GetComponent<TextMeshProUGUI>();
        t.text = label;
        t.fontSize = 26;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = fg;
        t.raycastTarget = false;
        if (statusText != null) t.font = statusText.font;
        return go.GetComponent<Button>();
    }

    public void OpenExitDialog()
    {
        if (exitDialog == null)
            return;
        exitDialog.SetActive(true);
        exitDialog.transform.SetAsLastSibling();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void CloseExitDialog()
    {
        if (exitDialog != null)
            exitDialog.SetActive(false);
        if (usernameInput != null)
        {
            usernameInput.Select();
            usernameInput.ActivateInputField();
        }
    }

    private void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        if (sceneController != null) sceneController.QuitGame();
        else Application.Quit();
#endif
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;

        // Nunca se registra la contraseña; el nombre solo se registra al guardar la sesión.
        GameLog.Verbose("Login", message);
    }

    // Aviso fijo en la parte inferior de la pantalla de ingreso (se crea en tiempo de ejecución).
    private void CreateNotice()
    {
        Canvas canvas = loginButton != null ? loginButton.GetComponentInParent<Canvas>() : FindFirstObjectByType<Canvas>();
        if (canvas == null)
            return;

        canvas = canvas.rootCanvas;
        var go = new GameObject("AvisoReplica", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(canvas.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.05f, 0f);
        rect.anchorMax = new Vector2(0.95f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 16f);
        rect.sizeDelta = new Vector2(0f, 60f);

        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = TrainingNotice;
        text.fontSize = 22;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.26f, 0.29f, 0.36f, 1f);
        text.raycastTarget = false;
        if (statusText != null)
            text.font = statusText.font;
    }
}
