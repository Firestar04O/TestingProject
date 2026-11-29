using System.Collections;
using UnityEngine;

public class ScannerSystem : MonoBehaviour
{
    public static ScannerSystem Instance { get; private set; }

    [Header("Settings")]
    [SerializeField] private float scanDuration = 3f;

    [Header("References")]
    [SerializeField] private PlayerController playerController;

    [SerializeField] private float resultDisplayTime = 2f;

    [Header("Diseño del desafío")]
    [Tooltip("Escaneos permitidos por nivel. 0 = ilimitado (comportamiento original). " +
             "Con escaneos ilimitados el jugador puede escanear las tres puertas y conocer la respuesta " +
             "sin analizar la evidencia; se recomienda 1 para la evaluación con participantes.")]
    [SerializeField] private int maxScansPerLevel = 0;

    [Tooltip("Muestra en la tableta el motivo del resultado (indicadores de phishing) además del veredicto.")]
    [SerializeField] private bool showExplanationOnScan = true;

    private int scansUsedThisLevel;

    public int MaxScansPerLevel => maxScansPerLevel;
    public int ScansUsedThisLevel => scansUsedThisLevel;
    public bool HasScansLeft => maxScansPerLevel <= 0 || scansUsedThisLevel < maxScansPerLevel;

    public void SetMaxScansPerLevel(int value)
    {
        maxScansPerLevel = Mathf.Max(0, value);
    }

    public void ResetLevelScans()
    {
        scansUsedThisLevel = 0;
    }

    public bool IsShowingResult { get; private set; }

    private Coroutine scanRoutine;
    private AudioSource scanSound;
    private IScannable currentTarget;

    private bool isScanning;

    public bool IsScanning => isScanning;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void StartScan(IScannable target)
    {
        if (target == null || isScanning || IsShowingResult)
            return;

        if (!HasScansLeft)
        {
            FeedbackUI.Message("No quedan escaneos en este nivel. Analiza la evidencia y decide.", 2f);
            GameAudio.Play("puerta_bloqueada", 0.5f, 1.3f);
            return;
        }

        currentTarget = target;
        scanRoutine = StartCoroutine(ScanRoutine());
    }

    public void CancelScan()
    {
        if (!isScanning)
            return;

        if (scanRoutine != null)
            StopCoroutine(scanRoutine);

        isScanning = false;
        GameAudio.Stop(scanSound);
        scanSound = null;

        if (playerController != null)
            playerController.EnableMovement(true);

        currentTarget?.OnScanCancelled();

        currentTarget = null;
    }

    private IEnumerator ScanRoutine()
    {
        isScanning = true;

        IScannable target = currentTarget;

        if (playerController != null)
            playerController.EnableMovement(false);

        target.OnScanStarted();

        if (TabletUI.Instance != null)
            TabletUI.Instance.ShowScanning();

        scanSound = GameAudio.Play("escaneo", 0.7f, 3f / Mathf.Max(0.5f, scanDuration));

        yield return new WaitForSeconds(scanDuration);

        GameAudio.Stop(scanSound);
        scanSound = null;

        if (target != null)
        {
            bool safe = target.IsSafe();
            scansUsedThisLevel++;

            target.OnScanCompleted();

            string explanation = null;

            if (target is DoorOption door)
            {
                Sprite evidence = door.GetEvidenceSprite();
                SessionMetricsRecorder.Current.RecordScan(
                    door.GetDoorType(), evidence != null ? evidence.name : null, safe);

                if (showExplanationOnScan)
                    explanation = SecurityFeedbackCatalog.GetExplanation(door);
            }

            if (TabletUI.Instance != null)
                TabletUI.Instance.ShowResult(safe, explanation);

            GameAudio.Play(safe ? "escaneo_seguro" : "escaneo_inseguro", 0.8f);

            IsShowingResult = true;
        }

        if (playerController != null)
            playerController.EnableMovement(true);

        isScanning = false;
        currentTarget = null;

        yield return new WaitForSeconds(resultDisplayTime);

        IsShowingResult = false;
    }
}
