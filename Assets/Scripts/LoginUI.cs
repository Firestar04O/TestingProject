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

        if (keyboard.tabKey.wasPressedThisFrame)
        {
            bool shiftPressed = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            MoveFocus(shiftPressed);
        }

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            Login();
    }

    private void MoveFocus(bool reverse)
    {
        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        TMP_InputField target = selected == passwordInput?.gameObject
            ? usernameInput
            : passwordInput;

        if (reverse)
            target = selected == usernameInput?.gameObject ? passwordInput : usernameInput;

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

        if (loginButton != null)
            loginButton.interactable = false;

        bool success = authManager.ValidateLogin(participantName, passwordInput.text);

        if (success)
        {
            SessionMetricsRecorder.BeginSession(participantName);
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
