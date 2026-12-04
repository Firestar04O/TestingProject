using System.Collections;
using UnityEngine;

public class VerificationManager : MonoBehaviour
{
    [Header("State")]
    [SerializeField] private bool verificationActive;
    [SerializeField] private bool verificationCompleted;
    [SerializeField] private bool choosingLocked;

    [Header("References")]
    [SerializeField] private GameObject consoleObject;
    [SerializeField] private SlidingDoorGroup entranceDoor;
    [SerializeField] private LockedLabDoor labDoor;
    [SerializeField] private VerificationUI verificationUI;
    [SerializeField] private TabletFocusController tabletController;
    [SerializeField] private IntegritySystem integritySystem;
    [SerializeField] private StrikeManager strikeManager;
    [SerializeField] private TimerSystem timerSystem;
    [SerializeField] private SceneController sceneController;
    [SerializeField] private MinigameTutorialUI tutorialUI;
    [Tooltip("Flujo de la sesión (postest, SUS y pantalla final). Si queda vacío, se busca en la escena.")]
    [SerializeField] private SessionFlowController sessionFlow;

    [Header("Player")]
    [SerializeField] private Transform player;
    [SerializeField] private Transform verificationCheckpoint;

    [Header("Level Config")]
    [Tooltip("Niveles como assets (Assets/Evidencias/Niveles). Si hay alguno, reemplazan a la lista 'Levels'.")]
    [SerializeField] private LevelDefinition[] levelAssets;
    [SerializeField] private LevelConfig[] levels;
    [SerializeField] private int currentLevelIndex = 0;

    [Header("Spawner")]
    [SerializeField] private DoorSpawner doorSpawner;

    [Header("Timing")]
    [SerializeField] private float feedbackDelay = 1.5f;
    [Tooltip("Segundos que permanece visible la explicación de seguridad tras elegir una puerta.")]
    [SerializeField] private float explanationDuration = 4f;
    [Tooltip("Pausa mínima tras una elección incorrecta para leer la explicación antes de regenerar el nivel.")]
    [SerializeField] private float wrongChoiceReadDelay = 3f;

    // Errores para el repaso progresivo: los del intento actual y los de toda la sesión.
    private readonly System.Collections.Generic.List<EvidenceData> attemptMistakes = new System.Collections.Generic.List<EvidenceData>();
    private readonly System.Collections.Generic.List<EvidenceData> sessionMistakes = new System.Collections.Generic.List<EvidenceData>();
    private int attemptTimeouts;
    private int sessionTimeouts;

    public System.Collections.Generic.IList<EvidenceData> SessionMistakes => sessionMistakes;
    public int SessionTimeouts => sessionTimeouts;

    public bool VerificationActive => verificationActive;
    public bool VerificationCompleted => verificationCompleted;
    public int CurrentLevelIndex => currentLevelIndex;
    public int LevelCount => levels != null ? levels.Length : 0;

    public void ConfigureLevels(LevelConfig[] newLevels)
    {
        levels = newLevels;
    }

    public void ConfigureLevels(LevelDefinition[] definitions)
    {
        levelAssets = definitions;
        ApplyLevelAssets();
    }

    private void Awake()
    {
        ApplyLevelAssets();
    }

    // Los assets de nivel tienen prioridad sobre la lista serializada en la escena.
    private void ApplyLevelAssets()
    {
        if (levelAssets == null || levelAssets.Length == 0)
            return;

        var configs = new System.Collections.Generic.List<LevelConfig>(levelAssets.Length);
        foreach (LevelDefinition definition in levelAssets)
        {
            if (definition != null && definition.config != null)
                configs.Add(definition.config);
        }

        if (configs.Count > 0)
        {
            levels = configs.ToArray();
            GameLog.Verbose("Verification", $"{levels.Length} niveles cargados desde assets.");
        }
    }

    private bool TryGetCurrentLevel(out LevelConfig level)
    {
        if (levels != null && currentLevelIndex >= 0 && currentLevelIndex < levels.Length)
        {
            level = levels[currentLevelIndex];
            return true;
        }

        level = null;
        return false;
    }

    private void SpawnCurrentLevel()
    {
        if (doorSpawner == null)
            return;

        if (TryGetCurrentLevel(out LevelConfig level))
            doorSpawner.SpawnLevel(level);
    }

    public void StartVerification()
    {
        if (verificationActive)
            return;

        if (verificationCompleted)
        {
            FeedbackUI.Message("La verificación ya fue completada.", 2f);
            return;
        }

        if (LevelCount == 0)
        {
            FeedbackUI.Message("No hay niveles configurados.", 2f);
            return;
        }

        if (verificationUI != null)
            verificationUI.ShowVerificationUI();

        if (integritySystem != null)
            integritySystem.ResetIntegrity();

        if (tabletController != null)
            tabletController.ShowTablet();

        verificationActive = true;
        verificationCompleted = false;
        choosingLocked = true;
        currentLevelIndex = 0;

        if (consoleObject != null)
            consoleObject.SetActive(false);

        if (entranceDoor != null)
        {
            entranceDoor.Close();
            entranceDoor.Lock();
        }

        if (labDoor != null)
            labDoor.SetUnlocked(false);

        ResetPlayerToCheckpoint();

        attemptMistakes.Clear();
        attemptTimeouts = 0;
        SessionMetricsRecorder.Current.StartAttempt();
        GameLog.Verbose("Verification", "Intento de verificación iniciado.");

        if (tutorialUI != null)
        {
            FeedbackUI.Message("Revisa las instrucciones antes de comenzar.", 2f);
            tutorialUI.Show(BeginFirstLevel);
        }
        else
        {
            BeginFirstLevel();
        }
    }

    private void BeginFirstLevel()
    {
        if (!verificationActive)
            return;

        choosingLocked = false;

        if (verificationUI != null)
            verificationUI.UpdateLevel(currentLevelIndex + 1, LevelCount);

        FeedbackUI.Message("Verificación iniciada. Analiza las tres evidencias.", 2f);
        SpawnCurrentLevel();
        MarkLevelPresented();

        if (timerSystem != null)
            timerSystem.StartTimer();
    }

    // Registra el inicio (o reinicio) de un nivel: desde aquí se mide el tiempo de decisión
    // y se reinicia el cupo de escaneos del nivel.
    private void MarkLevelPresented()
    {
        SessionMetricsRecorder.Current.PresentLevel(currentLevelIndex);

        if (ScannerSystem.Instance != null)
            ScannerSystem.Instance.ResetLevelScans();
    }

    private float CurrentIntegrity => integritySystem != null ? integritySystem.CurrentIntegrity : 0f;

    public void ChooseDoor(DoorOption selectedDoor)
    {
        if (!verificationActive)
            return;

        if (choosingLocked)
            return;

        choosingLocked = true;

        bool correct = selectedDoor.IsCorrectDoor();
        Sprite evidence = selectedDoor.GetEvidenceSprite();
        string evidenceName = evidence != null ? evidence.name : null;
        EvidenceData evidenceData = selectedDoor.GetEvidenceData();

        SessionMetricsRecorder.Current.RecordChoice(
            selectedDoor.GetDoorType(), evidenceName, correct, CurrentIntegrity,
            evidenceData != null ? evidenceData.signals : null);
        GameLog.Verbose("Verification",
            $"Nivel {currentLevelIndex + 1}: eligió {selectedDoor.GetDoorType()} ({evidenceName}) -> {(correct ? "correcta" : "incorrecta")}");

        string explanation = SecurityFeedbackCatalog.GetExplanation(selectedDoor);

        if (!correct && evidenceData != null)
        {
            attemptMistakes.Add(evidenceData);
            sessionMistakes.Add(evidenceData);
        }

        if (correct)
            StartCoroutine(HandleCorrectChoice(explanation, selectedDoor));
        else
            StartCoroutine(HandleWrongChoice(explanation, selectedDoor));
    }

    private IEnumerator HandleCorrectChoice(string explanation, DoorOption door = null)
    {
        if (timerSystem != null)
            timerSystem.StopTimer();

        RoomLightFlash.Flash(true);

        // La puerta elegida se abre y sale el cartero (acierto). Sin video, vuelve al mensaje y sonido de antes.
        float videoStart = Time.unscaledTime;
        yield return FeedbackVideo.Play(true, door);
        if (Time.unscaledTime - videoStart < 0.2f)
        {
            FeedbackUI.Message($"Acceso permitido. {explanation}", explanationDuration);
            GameAudio.Play("acierto", 0.8f);
            yield return new WaitForSeconds(feedbackDelay);
        }

        yield return RelocateRoutine();
        NextLevel();
    }

    private IEnumerator HandleWrongChoice(string explanation, DoorOption door = null)
    {
        if (timerSystem != null)
            timerSystem.StopTimer();

        RoomLightFlash.Flash(false);

        // La puerta elegida se abre y el cartero resulta ser un ladrón (error). El daño se aplica al terminar (o al saltarlo): si con este error
        // se pierde el intento, el repaso aparece recién después del video y no encima.
        float videoStart = Time.unscaledTime;
        yield return FeedbackVideo.Play(false, door);
        bool hadVideo = Time.unscaledTime - videoStart >= 0.2f;

        if (integritySystem != null)
            integritySystem.TakeDamage();

        if (!verificationActive)
            yield break;

        FeedbackUI.Message($"Acceso denegado. {explanation}", explanationDuration);
        if (!hadVideo)
        {
            GameAudio.Play("error", 0.8f);
            // Se da tiempo extra para leer la explicación antes de regenerar el nivel.
            yield return new WaitForSeconds(Mathf.Max(feedbackDelay, wrongChoiceReadDelay));
        }
        else
        {
            yield return new WaitForSeconds(feedbackDelay);
        }

        if (!verificationActive)
            yield break;

        yield return RelocateRoutine();

        SpawnCurrentLevel();
        MarkLevelPresented();

        if (timerSystem != null)
            timerSystem.StartTimer();

        choosingLocked = false;
    }

    // Devuelve al jugador junto a la máquina con un fundido corto, mirando hacia las puertas.
    private void ResetPlayerToCheckpoint()
    {
        StartCoroutine(RelocateRoutine());
    }

    private IEnumerator RelocateRoutine()
    {
        if (player != null && verificationCheckpoint != null)
            yield return ScreenFader.Instance.Relocate(player, verificationCheckpoint);
    }

    public void NextLevel()
    {
        currentLevelIndex++;

        if (!TryGetCurrentLevel(out LevelConfig level))
        {
            CompleteVerification();
            return;
        }

        if (verificationUI != null)
            verificationUI.UpdateLevel(currentLevelIndex + 1, LevelCount);

        FeedbackUI.Message($"Nivel {currentLevelIndex + 1}", 2f);

        if (doorSpawner != null)
            doorSpawner.SpawnLevel(level);

        MarkLevelPresented();

        if (timerSystem != null)
            timerSystem.StartTimer();

        choosingLocked = false;
    }

    public void CompleteVerification()
    {
        verificationActive = false;
        verificationCompleted = true;
        choosingLocked = false;

        if (labDoor != null)
            labDoor.UnlockAndOpen();

        if (doorSpawner != null)
            doorSpawner.ClearDoors();

        if (verificationUI != null)
            verificationUI.ShowExplorationUI();

        if (tabletController != null)
            tabletController.HideTablet();

        if (timerSystem != null)
            timerSystem.StopTimer();

        // Nada se guarda aquí: el registro se escribe solo si el participante lo acepta en la pantalla final.
        SessionMetrics metrics = SessionMetricsRecorder.Current;
        metrics.Complete();
        GameLog.Info("Verification",
            $"Verificación completada. Aciertos {metrics.CorrectChoices}/{metrics.Choices}, sesión {metrics.SessionCode}.");

        FeedbackUI.Message(
            "Verificación completada. El laboratorio está abierto: entra y busca tu puesto para terminar.", 6f);
    }

    public void FailVerification()
    {
        verificationActive = false;
        verificationCompleted = false;
        choosingLocked = false;

        if (strikeManager != null)
            strikeManager.AddStrike();

        if (doorSpawner != null)
            doorSpawner.ClearDoors();

        if (verificationUI != null)
            verificationUI.ShowExplorationUI();

        if (tabletController != null)
            tabletController.HideTablet();

        if (timerSystem != null)
            timerSystem.StopTimer();

        ResetPlayerToCheckpoint();

        int strikes = strikeManager != null ? strikeManager.CurrentStrikes : 0;
        SessionMetricsRecorder.Current.FailAttempt(strikes);
        GameLog.Info("Verification", $"Intento fallido ({strikes} acumulados).");

        if (strikeManager != null && strikeManager.HasReachedMaxStrikes())
        {
            // No reactivamos la consola aquí: si se habilita de inmediato, el jugador puede volver
            // a interactuar con ella durante los 2s de espera de ReturnToLogin y reiniciar la
            // verificación antes de que la escena cambie (BUG-003). Se reactiva recién dentro de
            // ReturnToLogin, justo antes de ir a Login.
            if (ResolveSessionFlow() != null)
            {
                // Postest, SUS y pantalla final (con la opción de guardar) antes de volver al Login.
                FeedbackUI.Message("Se agotaron los intentos de verificación.", 2f);
                StartCoroutine(EndSessionAfterFailure());
                return;
            }

            FeedbackUI.Message("Demasiados intentos fallidos. Regresando al login.", 2f);

            StartCoroutine(ReturnToLogin());

            return;
        }

        // Repaso progresivo: cada intento perdido enseña un poco más antes de reintentar.
        StartCoroutine(ShowReviewWhenVideoEnds(strikes));
    }

    // Nunca encima del video de respuesta: espera a que termine o a que lo salten.
    private IEnumerator ShowReviewWhenVideoEnds(int strikes)
    {
        while (FeedbackVideo.IsPlaying)
            yield return null;

        PlayerFreeze.Set(true);
        ReviewFlow.ShowForStrike(strikes, new System.Collections.Generic.List<EvidenceData>(attemptMistakes), attemptTimeouts, () =>
        {
            SessionFlowUI.Instance.Close();
            PlayerFreeze.Set(false);

            if (consoleObject != null)
                consoleObject.SetActive(true);

            FeedbackUI.Message("Verificación fallida. Vuelve a la consola para intentarlo otra vez.", 3f);
        });
    }
    public void TimeExpired()
    {
        if (!verificationActive)
            return;

        if (choosingLocked)
            return;

        choosingLocked = true;

        StartCoroutine(HandleTimeExpired());
    }
    private IEnumerator HandleTimeExpired()
    {
        if (timerSystem != null)
            timerSystem.StopTimer();

        attemptTimeouts++;
        sessionTimeouts++;
        SessionMetricsRecorder.Current.RecordTimeout(CurrentIntegrity);
        GameLog.Verbose("Verification", $"Nivel {currentLevelIndex + 1}: tiempo agotado.");

        FeedbackUI.Message("Tiempo agotado.", 2f);
        GameAudio.Play("tiempo_agotado", 0.8f);
        RoomLightFlash.Flash(false);

        if (integritySystem != null)
            integritySystem.TakeDamage();

        yield return new WaitForSeconds(feedbackDelay);

        if (!verificationActive)
            yield break;

        yield return RelocateRoutine();

        SpawnCurrentLevel();
        MarkLevelPresented();

        if (timerSystem != null)
            timerSystem.StartTimer();

        choosingLocked = false;
    }
    private SessionFlowController ResolveSessionFlow()
    {
        if (sessionFlow == null)
            sessionFlow = FindFirstObjectByType<SessionFlowController>();
        return sessionFlow;
    }

    private IEnumerator EndSessionAfterFailure()
    {
        yield return new WaitForSeconds(2f);

        SessionMetricsRecorder.Current.ReturnedToLogin(strikeManager != null ? strikeManager.CurrentStrikes : 0);
        sessionFlow.BeginEnd(false);
    }

    private IEnumerator ReturnToLogin()
    {
        yield return new WaitForSeconds(2f);

        if (consoleObject != null)
            consoleObject.SetActive(true);

        // Se cierra la sesión del participante: el próximo inicio de sesión abre una nueva.
        SessionMetricsRecorder.Current.ReturnedToLogin(strikeManager != null ? strikeManager.CurrentStrikes : 0);
        SessionMetricsRecorder.EndSession();

        if (sceneController != null)
            sceneController.GoToScene("Login");
    }
}
