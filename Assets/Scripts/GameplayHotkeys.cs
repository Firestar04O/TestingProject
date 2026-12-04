using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Teclas y clics extra durante el juego:
///   F1           abre/cierra la ayuda («Cómo reconocer un correo de phishing») y pausa el juego.
///   Esc          abre/cierra el menú de pausa (si la ayuda está abierta, la cierra).
///   Clic derecho igual que Tab (ver el correo en grande).
///   Clic izquierdo igual que E (solo con el cursor bloqueado, es decir, jugando).
/// La ayuda y el menú nunca se superponen. Se crea solo en la escena del juego.
/// </summary>
public class GameplayHotkeys : MonoBehaviour
{
    private const string HelpOwner = "ayuda";

    private PlayerInteractor interactor;
    private TabletFocusController tablet;
    private MinigameTutorialUI tutorial;
    private bool helpOpen;

    public static bool HelpOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GamePause.ResetAll();
        HelpOpen = false;

        if (FindFirstObjectByType<PlayerController>() == null || FindFirstObjectByType<GameplayHotkeys>() != null)
            return;

        new GameObject("GameplayHotkeys").AddComponent<GameplayHotkeys>();

        var player = FindFirstObjectByType<PlayerController>();
        if (player.GetComponent<SprintFeedback>() == null)
            player.gameObject.AddComponent<SprintFeedback>();
    }

    private void Start()
    {
        interactor = FindFirstObjectByType<PlayerInteractor>();
        tablet = FindFirstObjectByType<TabletFocusController>(FindObjectsInactive.Include);
        tutorial = FindFirstObjectByType<MinigameTutorialUI>(FindObjectsInactive.Include);
    }

    /// <summary>Hay alguna pantalla encima del juego (no se debe interactuar con el mundo).</summary>
    public static bool AnyOverlay =>
        GamePause.IsPaused || SessionFlowUI.IsOpen || MinigameTutorialUI.AnyOpen || PauseMenuUI.IsOpen || FeedbackVideo.IsPlaying;

    private void Update()
    {
        Keyboard k = Keyboard.current;

        if (k != null && k.escapeKey.wasPressedThisFrame)
        {
            if (helpOpen) CloseHelp();
            else PauseMenuUI.Toggle();
            return;
        }

        if (k != null && k.f1Key.wasPressedThisFrame)
        {
            if (helpOpen) CloseHelp();
            else TryOpenHelp();
            return;
        }

        // Si la ayuda se cerró con su propio botón o con Enter, se suelta la pausa.
        if (helpOpen && !MinigameTutorialUI.AnyOpen)
            OnHelpClosed();

        Mouse m = Mouse.current;
        if (m == null || AnyOverlay || Cursor.lockState != CursorLockMode.Locked)
            return;

        if (m.leftButton.wasPressedThisFrame && interactor != null)
            interactor.TryInteract();

        if (m.rightButton.wasPressedThisFrame && tablet != null)
            tablet.ToggleFromInput();
    }

    private void TryOpenHelp()
    {
        // No se superpone con el menú, los cuestionarios ni el tutorial inicial.
        if (PauseMenuUI.IsOpen || SessionFlowUI.IsOpen || MinigameTutorialUI.AnyOpen || tutorial == null)
            return;

        GamePause.Pause(HelpOwner);
        helpOpen = HelpOpen = true;
        tutorial.Show(null);
    }

    private void CloseHelp()
    {
        if (tutorial != null && tutorial.IsOpen)
            tutorial.Continue();
        OnHelpClosed();
    }

    private void OnHelpClosed()
    {
        helpOpen = HelpOpen = false;
        GamePause.Resume(HelpOwner);
    }
}
