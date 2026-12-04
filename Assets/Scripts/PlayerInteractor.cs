using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteractor : MonoBehaviour
{
    [Header("Interaction")]
    [SerializeField] private float interactDistance = 3f;

    [Tooltip("Con el modo ampliar (Tab) activo, el correo de una puerta se puede leer desde esta distancia. E y F siguen exigiendo acercarse.")]
    [SerializeField] private float readDistance = 30f;

    private DoorOption farDoor;

    /// <summary>Puerta cuyo correo se está leyendo desde lejos (fuera del alcance de E/F), o null.</summary>
    public DoorOption FarDoor => farDoor;

    /// <summary>Algún jugador está leyendo un correo desde lejos (para el texto de ayuda del visor).</summary>
    public static bool ReadingFromFar { get; private set; }

    /// <summary>Texto de la puerta al alcance (para mostrarlo dentro del visor ampliado), o null.</summary>
    public static string NearDoorPrompt { get; private set; }

    private string lastPrompt;
    [SerializeField] private LayerMask interactableLayers;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerController playerController;

    private IInteractable currentInteractable;
    private IScannable currentScannable;

    private IInteractable lastInteractable;
    private readonly InteractionTargetCache targetCache = new InteractionTargetCache();

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = Camera.main;

        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();
    }

    private void Update()
    {
        CheckForInteractable();
    }

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (!context.performed)
            return;

        TryInteract();
    }

    /// <summary>Interactuar con lo que se está mirando (E o clic izquierdo).</summary>
    public void TryInteract()
    {
        if (GameplayHotkeys.AnyOverlay)
            return;

        if (playerController != null && !playerController.CanInteract)
            return;

        if (currentInteractable == null)
        {
            if (farDoor != null)
            {
                GameAudio.Play("puerta_bloqueada", 0.45f, 1.2f);
                EvidenceViewerUI.Flash(EvidenceViewerUI.GetCloserToChoose);
                return;
            }
            FeedbackUI.Message("No hay nada para interactuar.");
            return;
        }

        // Puerta ya escaneada como phishing: pide confirmar con un segundo E (no la bloquea).
        if (currentInteractable is DoorOption marked && NeedsPhishingConfirm(marked))
        {
            pendingConfirmDoor = marked;
            pendingConfirmUntil = Time.unscaledTime + ConfirmWindowSeconds;
            GameAudio.Play("puerta_bloqueada", 0.5f);
            FeedbackUI.Message(PhishingConfirmMessage, ConfirmWindowSeconds);
            if (EvidenceViewerUI.IsVisible)
                EvidenceViewerUI.Flash("Salió PHISHING: pulsa E otra vez para elegirla igual", warning: true);
            return;
        }
        pendingConfirmDoor = null;

        // Solo desde el frente: desde atrás la puerta se abriría hacia el jugador.
        if (currentInteractable is DoorOption front && !DoorOption.IsInFront(front.transform, ViewerPosition()))
        {
            GameAudio.Play("puerta_bloqueada", 0.45f, 1.2f);
            EvidenceViewerUI.Flash(EvidenceViewerUI.ChooseFromFront);
            return;
        }

        GameAudio.Play("interactuar", 0.6f);

        // Al elegir una puerta se cierra su correo ampliado para leer la respuesta.
        if (currentInteractable is DoorOption)
            EvidenceViewerUI.SuppressCurrent();

        currentInteractable.Interact();
    }

    private Vector3 ViewerPosition()
    {
        return Camera.main != null ? Camera.main.transform.position : transform.position;
    }

    public const float ConfirmWindowSeconds = 4f;
    public const string PhishingConfirmMessage =
        "Escaneaste esta puerta y salió <color=#FF6B6B>PHISHING</color>. Si igual quieres elegirla, pulsa <b>E</b> otra vez.";

    private DoorOption pendingConfirmDoor;
    private float pendingConfirmUntil;

    /// <summary>true si la puerta fue marcada como phishing y aún no se confirmó la elección.</summary>
    public bool NeedsPhishingConfirm(DoorOption door)
    {
        if (door == null || !EvidenceViewerUI.TryGetScanResult(door.GetEvidenceSprite(), out bool safe) || safe)
            return false;
        return !(pendingConfirmDoor == door && Time.unscaledTime <= pendingConfirmUntil);
    }

    public void OnScan(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            if (playerController != null && !playerController.CanScan)
                return;

            if (currentScannable == null)
            {
                if (farDoor != null)
                {
                    if (ScannerSystem.Instance != null && !ScannerSystem.Instance.HasScansLeft)
                        ScannerSystem.Instance.NotifyNoScansLeft();
                    else
                    {
                        GameAudio.Play("puerta_bloqueada", 0.45f, 1.2f);
                        EvidenceViewerUI.Flash(EvidenceViewerUI.GetCloserToScan);
                    }
                    return;
                }
                FeedbackUI.Message("No hay nada para escanear.");
                return;
            }

            if (ScannerSystem.Instance == null)
            {
                FeedbackUI.Message("El escáner no está disponible.");
                return;
            }

            ScannerSystem.Instance.StartScan(currentScannable);
        }

        if (context.canceled && ScannerSystem.Instance != null)
        {
            ScannerSystem.Instance.CancelScan();
        }
    }

    private void CheckForInteractable()
    {
        if (ScannerSystem.Instance != null && ScannerSystem.Instance.IsScanning)
            return;

        Collider detectedCollider = null;

        if (playerCamera != null)
        {
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, interactableLayers))
                detectedCollider = hit.collider;
        }

        targetCache.Refresh(detectedCollider);
        currentInteractable = targetCache.Interactable;
        currentScannable = targetCache.Scannable;

        UpdateFarReading();
        ReadingFromFar = farDoor != null;
        NearDoorPrompt = currentInteractable is DoorOption ? currentInteractable.GetInteractionPrompt() : null;

        // El texto de la puerta cambia tras escanearla (PHISHING / SEGURO) aunque se siga mirando la misma.
        if (currentInteractable != null && currentInteractable == lastInteractable && FeedbackUI.Instance != null)
        {
            string prompt = currentInteractable.GetInteractionPrompt();
            if (prompt != lastPrompt)
            {
                lastPrompt = prompt;
                FeedbackUI.Instance.ShowPrompt(prompt);
            }
        }

        if (currentInteractable == lastInteractable)
            return;

        lastInteractable = currentInteractable;

        bool canUpdateTablet = ScannerSystem.Instance == null || !ScannerSystem.Instance.IsShowingResult;

        if (currentInteractable == null)
        {
            if (FeedbackUI.Instance != null)
                FeedbackUI.Instance.HidePrompt();

            if (canUpdateTablet && TabletUI.Instance != null)
                TabletUI.Instance.ClearTablet();

            return;
        }

        lastPrompt = currentInteractable.GetInteractionPrompt();
        if (FeedbackUI.Instance != null)
            FeedbackUI.Instance.ShowPrompt(lastPrompt);

        if (currentScannable is DoorOption door)
        {
            if (TabletUI.Instance != null)
                TabletUI.Instance.ShowEvidenceImageOnly(door.GetEvidenceSprite());
        }
        else if (canUpdateTablet && TabletUI.Instance != null)
        {
            TabletUI.Instance.ClearTablet();
        }
    }

    /// <summary>
    /// Lectura a distancia: con el modo ampliar activo y sin nada al alcance, si la mira apunta a una
    /// puerta (sin una pared de por medio) su correo se muestra en grande. No habilita elegir ni escanear.
    /// </summary>
    private void UpdateFarReading()
    {
        DoorOption door = null;

        if (currentInteractable == null && EvidenceViewerUI.IsVisible && playerCamera != null)
            door = FindDoorInSight(new Ray(playerCamera.transform.position, playerCamera.transform.forward), readDistance, interactableLayers);

        if (door == farDoor)
            return;

        farDoor = door;

        if (TabletUI.Instance == null || (ScannerSystem.Instance != null && ScannerSystem.Instance.IsShowingResult))
            return;

        if (farDoor != null)
            TabletUI.Instance.ShowEvidenceImageOnly(farDoor.GetEvidenceSprite());
        else if (currentInteractable == null)
            TabletUI.Instance.ClearTablet();
    }

    /// <summary>Puerta apuntada por el rayo, solo si nada sólido se interpone antes.</summary>
    public static DoorOption FindDoorInSight(Ray ray, float maxDistance, LayerMask interactableLayers)
    {
        if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, interactableLayers, QueryTriggerInteraction.Collide))
            return null;

        DoorOption door = hit.collider.GetComponentInParent<DoorOption>();
        if (door == null)
            return null;

        // ¿Hay una pared (u otro sólido que no sea la propia puerta) antes?
        RaycastHit[] blockers = Physics.RaycastAll(ray, hit.distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit b in blockers)
        {
            if (b.collider.GetComponentInParent<DoorOption>() == door)
                continue;
            if (b.collider.GetComponentInParent<CharacterController>() != null)
                continue; // el propio jugador
            if (b.distance < hit.distance - 0.05f)
                return null;
        }

        return door;
    }

    private void OnDrawGizmos()
    {
        if (playerCamera == null)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(
            playerCamera.transform.position,
            playerCamera.transform.forward * interactDistance
        );
    }
}
