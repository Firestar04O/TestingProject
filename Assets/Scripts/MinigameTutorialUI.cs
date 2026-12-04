using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MinigameTutorialUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text instructionsText;
    [SerializeField] private Button continueButton;

    [Header("Jugador (se buscan solos si quedan vacíos)")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private PlayerLook playerLook;
    [SerializeField] private CursorManager cursorManager;

    private Action onContinue;

    // Al empezar el minijuego, el botón queda bloqueado unos segundos para que se lean las reglas.
    // (Con F1 se abre como ayuda y se puede cerrar al instante.)
    public const float ReadSeconds = 3f;
    private float unlockAt;
    private string continueLabel;
    private int lastShownSecond = -1;
    private TMP_Text continueText;

    public bool IsLocked => IsOpen && Time.unscaledTime < unlockAt;

    /// <summary>Instrucciones: las cuatro señales de phishing que el juego enseña y los controles.</summary>
    public const string TutorialText =
        "Cada puerta muestra un correo. Solo una lleva un correo legítimo: elígela.\n\n" +
        "<b>Revisa estas cuatro señales:</b>\n" +
        "• <b>Dominio</b>: ¿el remitente es exactamente @tecsupverse.edu.pe? Una letra de más o de menos ya es falso.\n" +
        "• <b>Urgencia o amenaza</b>: «tu cuenta será eliminada hoy» busca que actúes sin pensar.\n" +
        "• <b>Pedido de datos o premio</b>: nadie legítimo te pide tu contraseña por correo; desconfía de premios inesperados.\n" +
        "• <b>Enlace y «Responder a»</b>: mira a dónde lleva realmente el enlace (abajo) y a quién responderías.\n\n" +
        "<b>Controles del minijuego:</b> Tab o clic derecho: ver el correo en grande · " +
        "mantén F para escanear (1 vez por nivel) · E o clic izquierdo: elegir la puerta · F1: esta ayuda.\n" +
        "Una elección incorrecta o el tiempo agotado reducen la integridad.\n\n" +
        "Presiona Enter o haz clic en Continuar.";

    public bool IsOpen => panel != null && panel.activeSelf;

    /// <summary>True mientras algún tutorial está abierto (lo usan otros sistemas, como la tableta).</summary>
    public static bool AnyOpen { get; private set; }

    private void Awake()
    {
        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(Continue);
            continueButton.onClick.AddListener(Continue);
        }

        Hide();
    }

    public void Show(Action continuation)
    {
        onContinue = continuation;

        if (titleText != null)
            titleText.text = "Cómo reconocer un correo de phishing";

        if (instructionsText != null)
        {
            instructionsText.text = TutorialText;
        }

        if (panel != null)
            panel.SetActive(true);

        AnyOpen = IsOpen;
        unlockAt = continuation != null ? Time.unscaledTime + ReadSeconds : 0f;
        lastShownSecond = -1;
        RefreshLock();
        SetPlayerFrozen(true);
        ShowCursorForUI();
        SelectContinueButton();
    }

    public void Continue()
    {
        if (!IsOpen || IsLocked)
            return;

        Action continuation = onContinue;
        onContinue = null;
        GameAudio.Play("ui_click", 0.7f);
        Hide();
        SetPlayerFrozen(false);
        RestoreGameplayCursor();
        continuation?.Invoke();
    }

    private void RefreshLock()
    {
        if (continueButton == null)
            return;

        if (continueText == null)
        {
            continueText = continueButton.GetComponentInChildren<TMP_Text>(true);
            if (continueText != null)
                continueLabel = continueText.text;
        }

        float left = unlockAt - Time.unscaledTime;
        bool locked = IsOpen && left > 0f;
        continueButton.interactable = !locked;

        int shown = locked ? Mathf.CeilToInt(left) : 0;
        if (shown == lastShownSecond || continueText == null)
            return;
        lastShownSecond = shown;
        continueText.text = locked ? $"LEE LAS INSTRUCCIONES · {shown}" : continueLabel;
    }

    public void Hide()
    {
        if (panel != null)
            panel.SetActive(false);

        AnyOpen = false;
    }

    private void Update()
    {
        // Con el menú de pausa encima, el tutorial no responde a Enter/Espacio.
        if (!IsOpen || PauseMenuUI.IsOpen)
            return;

        RefreshLock();

        // BUG corregido: si la ventana perdía el foco (salir de pantalla completa), el botón
        // quedaba sin seleccionar y el cursor bloqueado e invisible, sin forma de continuar.
        // Ahora Enter/Espacio/botón A continúan siempre, sin depender de la selección del EventSystem.
        Keyboard keyboard = Keyboard.current;
        bool confirm = keyboard != null &&
                       (keyboard.enterKey.wasPressedThisFrame ||
                        keyboard.numpadEnterKey.wasPressedThisFrame ||
                        keyboard.spaceKey.wasPressedThisFrame);

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame)
            confirm = true;

        if (confirm)
        {
            Continue();
            return;
        }

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            SelectContinueButton();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // Al volver a la ventana, el CursorManager vuelve a bloquear el cursor: se libera otra vez.
        if (hasFocus && IsOpen)
        {
            ShowCursorForUI();
            SelectContinueButton();
        }
    }

    private void SetPlayerFrozen(bool frozen)
    {
        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();
        if (playerLook == null)
            playerLook = FindFirstObjectByType<PlayerLook>();

        if (playerController != null)
        {
            playerController.EnableMovement(!frozen);
            playerController.EnableInteraction(!frozen);
            playerController.EnableScanner(!frozen);
        }

        if (playerLook != null)
            playerLook.EnableLook(!frozen);
    }

    private void ShowCursorForUI()
    {
        if (cursorManager == null)
            cursorManager = FindFirstObjectByType<CursorManager>();

        if (cursorManager != null)
            cursorManager.SetMode(CursorModeType.UI);
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void RestoreGameplayCursor()
    {
        if (cursorManager != null)
            cursorManager.SetMode(CursorModeType.Gameplay);
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void SelectContinueButton()
    {
        if (continueButton != null && continueButton.gameObject.activeInHierarchy)
            continueButton.Select();
    }
}
