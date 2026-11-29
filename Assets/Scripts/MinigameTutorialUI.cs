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
            titleText.text = "Tutorial de verificación";

        if (instructionsText != null)
        {
            instructionsText.text =
                "1. Observa las tres puertas y revisa la evidencia mostrada.\n" +
                "2. Apunta con la mira y presiona E para elegir la opción más segura.\n" +
                "3. Completa los cuatro niveles antes de que termine el tiempo.\n" +
                "4. Una decisión incorrecta reduce la integridad del intento.\n\n" +
                "Presiona Enter o haz clic en Continuar.";
        }

        if (panel != null)
            panel.SetActive(true);

        AnyOpen = IsOpen;
        SetPlayerFrozen(true);
        ShowCursorForUI();
        SelectContinueButton();
    }

    public void Continue()
    {
        if (!IsOpen)
            return;

        Action continuation = onContinue;
        onContinue = null;
        Hide();
        SetPlayerFrozen(false);
        RestoreGameplayCursor();
        continuation?.Invoke();
    }

    public void Hide()
    {
        if (panel != null)
            panel.SetActive(false);

        AnyOpen = false;
    }

    private void Update()
    {
        if (!IsOpen)
            return;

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
