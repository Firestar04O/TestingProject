using System.Collections;
using System.Text;
using UnityEngine;

/// <summary>
/// Ordena la sesión del participante dentro de la escena del juego:
///   1. Pretest (opcional) al entrar al campus.
///   2. Recorrido y verificación (VerificationManager).
///   3. Con la verificación completa, el laboratorio queda libre para recorrerlo; la sesión termina
///      cuando el participante va a su puesto (una silla marcada) y presiona E —o al agotar los intentos—.
///      Entonces vienen el postest y la SUS (opcionales).
///   4. Pantalla final con el resumen y «Guardar mi registro» / «No guardar».
///   5. Vuelta al Login para el siguiente participante.
///
/// Si el asesor prefiere los cuestionarios en papel o en Google Forms, basta con desmarcar
/// «Usar cuestionarios en el juego»: el resto del flujo no cambia.
/// </summary>
public class SessionFlowController : MonoBehaviour
{
    [Header("Cuestionarios dentro del juego")]
    [SerializeField] private bool useInGameQuestionnaires = true;
    [SerializeField] private bool useSus = true;
    [SerializeField] private QuestionnaireDefinition pretest;
    [SerializeField] private QuestionnaireDefinition postest;

    [Header("Referencias (se buscan solas si quedan vacías)")]
    [SerializeField] private VerificationManager verification;
    [SerializeField] private Transform player;
    [SerializeField] private SceneController sceneController;

    [Header("Puesto del participante (meta final)")]
    [Tooltip("Silla del laboratorio donde termina la sesión. Si queda vacía, se usa la ruta de abajo.")]
    [SerializeField] private Transform seat;
    [SerializeField] private string seatPath = "LabWorkTables (1)/Office Chair (1)";

    [Header("Zona del laboratorio")]
    [SerializeField] private Vector3 labZoneMin = new Vector3(-80f, -5f, -268f);
    [SerializeField] private Vector3 labZoneMax = new Vector3(30f, 30f, -192f);

    [SerializeField] private string loginScene = "Login";

    private bool endStarted;

    /// <summary>Instrucciones de movimiento que se muestran después del pretest.</summary>
    public const string MovementInstructions =
        "Ahora recorre el campus de TecsupVerse. En la <b>sala de verificación</b> tendrás que elegir " +
        "la puerta cuyo correo sea <b>legítimo</b>.\n\n" +
        "<b>Controles</b>\n" +
        "•  <b>W A S D</b>: moverte\n" +
        "•  <b>Mouse</b>: mirar alrededor\n" +
        "•  <b>Shift</b>: correr\n" +
        "•  <b>E</b> o <b>clic izquierdo</b>: interactuar (abrir puertas, usar la consola)\n" +
        "•  <b>Esc</b>: pausa y ajustes (volumen y sensibilidad del mouse)\n\n" +
        "Las reglas del minijuego se explican al llegar a la consola de verificación.";
    private LabSeat labSeat;
    private bool seatAnnounced;
    private bool labWelcomeShown;

    public bool EndStarted => endStarted;

    public void Configure(QuestionnaireDefinition pre, QuestionnaireDefinition post, bool questionnaires, bool sus)
    {
        pretest = pre;
        postest = post;
        useInGameQuestionnaires = questionnaires;
        useSus = sus;
    }

    private void Awake()
    {
        if (verification == null) verification = FindFirstObjectByType<VerificationManager>();
        if (sceneController == null) sceneController = FindFirstObjectByType<SceneController>();
        if (player == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        if (seat == null && !string.IsNullOrEmpty(seatPath))
        {
            GameObject found = GameObject.Find(seatPath);
            if (found != null) seat = found.transform;
        }

        if (seat != null)
            labSeat = LabSeat.Create(seat, this, InteractableLayer());
        else
            GameLog.Warn("Session", $"No se encontró el puesto '{seatPath}': la sesión terminará al entrar al laboratorio.");
    }

    // La capa que detecta PlayerInteractor, para que el puesto se pueda apuntar con la mira.
    private static int InteractableLayer()
    {
        var interactor = FindFirstObjectByType<PlayerInteractor>();
        if (interactor != null)
        {
            var field = typeof(PlayerInteractor).GetField("interactableLayers",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                int mask = ((LayerMask)field.GetValue(interactor)).value;
                for (int i = 0; i < 32; i++)
                    if ((mask & (1 << i)) != 0)
                        return i;
            }
        }
        return 0;
    }

    private IEnumerator Start()
    {
        // Un frame para que el resto de la escena termine su Start (cursor, HUD).
        yield return null;

        SessionMetrics metrics = SessionMetricsRecorder.Current;
        if (!useInGameQuestionnaires || pretest == null || !pretest.IsValid || metrics.Pretest != null)
            yield break;

        PlayerFreeze.Set(true);
        bool done = false;
        SessionFlowUI.Instance.ShowQuestionnaire(pretest, result =>
        {
            metrics.RecordQuestionnaire(result);
            GameLog.Info("Session", $"Pretest: {metrics.Pretest.correct}/{metrics.Pretest.total}");
            SessionFlowUI.Instance.ShowCard("Antes de empezar: cómo moverte", MovementInstructions,
                "Empezar", () => done = true);
        });

        while (!done)
            yield return null;

        // Si el cierre de la sesión ya empezó, sus pantallas mandan: no se cierra la UI ni se libera al jugador.
        if (endStarted)
            yield break;

        SessionFlowUI.Instance.Close();
        PlayerFreeze.Set(false);
    }

    private void Update()
    {
        if (endStarted || verification == null || player == null || !verification.VerificationCompleted)
            return;

        if (labSeat == null)
        {
            // Sin puesto configurado: comportamiento anterior.
            if (IsInsideLab(player.position))
                BeginEnd(true);
            return;
        }

        if (!seatAnnounced)
        {
            seatAnnounced = true;
            labSeat.SetActive(true);
        }

        if (!labWelcomeShown && IsInsideLab(player.position))
        {
            labWelcomeShown = true;
            FeedbackUI.Message("Bienvenido al laboratorio. Recórrelo con calma; cuando quieras terminar, ve a tu puesto (marcado) y presiona E.", 6f);
        }
    }

    /// <summary>Lo llama el puesto del laboratorio cuando el participante se sienta.</summary>
    public void FinishAtSeat()
    {
        BeginEnd(true);
    }

    public bool IsInsideLab(Vector3 position)
    {
        return position.x >= labZoneMin.x && position.x <= labZoneMax.x &&
               position.y >= labZoneMin.y && position.y <= labZoneMax.y &&
               position.z >= labZoneMin.z && position.z <= labZoneMax.z;
    }

    /// <summary>Cierra la sesión: postest y SUS (si están activos) y luego la pantalla final.</summary>
    public void BeginEnd(bool completed)
    {
        if (endStarted)
            return;

        endStarted = true;
        PlayerFreeze.Set(true);
        StartCoroutine(EndRoutine(completed));
    }

    private IEnumerator EndRoutine(bool completed)
    {
        SessionMetrics metrics = SessionMetricsRecorder.Current;
        var ui = SessionFlowUI.Instance;

        bool step = false;
        ui.ShowMessage(completed ? "¡Llegaste a tu puesto!" : "Fin del recorrido",
            completed
                ? "Completaste la verificación y llegaste a tu puesto en el laboratorio. Antes de terminar, responde unas preguntas finales."
                : "Se agotaron los intentos de verificación. Antes de terminar, responde unas preguntas finales.",
            "Continuar", () => step = true);
        while (!step) yield return null;

        // Sin completar la verificación: repaso completo de la sesión antes de las preguntas finales.
        if (!completed && verification != null)
        {
            step = false;
            ReviewFlow.ShowForStrike(3, verification.SessionMistakes, verification.SessionTimeouts, () => step = true);
            while (!step) yield return null;
        }

        if (useInGameQuestionnaires && postest != null && postest.IsValid)
        {
            step = false;
            ui.ShowQuestionnaire(postest, result => { metrics.RecordQuestionnaire(result); step = true; });
            while (!step) yield return null;
        }

        if (useInGameQuestionnaires && useSus)
        {
            step = false;
            ui.ShowSus(answers => { metrics.RecordSus(answers); step = true; });
            while (!step) yield return null;
        }

        bool decided = false, save = false;
        ui.ShowFinal(BuildSummary(metrics), choice => { save = choice; decided = true; });
        while (!decided) yield return null;

        string message;
        if (save)
        {
            string path = SessionMetricsRecorder.SaveCurrent();
            message = path != null
                ? "Tu registro se guardó en esta PC. ¡Gracias por participar!"
                : "No se pudo guardar el registro. Avisa al facilitador.";
        }
        else
        {
            message = "No se guardó nada. ¡Gracias por participar!";
        }

        GameLog.Info("Session", $"Sesión {metrics.SessionCode} terminada; guardar = {save}.");

        step = false;
        ui.ShowMessage("Sesión terminada", message + $"\n\nCódigo de sesión: <b>{metrics.SessionCode}</b>",
            "Siguiente participante", () => step = true);
        while (!step) yield return null;

        ui.Close();
        SessionMetricsRecorder.EndSession();

        if (sceneController != null)
            sceneController.GoToScene(loginScene);
    }

    public static string BuildSummary(SessionMetrics metrics)
    {
        SessionReport r = metrics.BuildReport();
        var sb = new StringBuilder();

        if (!string.IsNullOrEmpty(r.participantName))
            sb.AppendLine($"<b>{r.participantName}</b>  ·  código {r.sessionCode}\n");

        sb.AppendLine($"Elecciones correctas: <b>{r.correctChoices} de {r.choices}</b>");
        foreach (LevelSummary l in r.levels)
        {
            string estado = l.solvedFirstTry ? "al primer intento" : l.solved ? $"con {l.wrongChoices + l.timeouts} error(es)" : "sin resolver";
            sb.AppendLine($"Nivel {l.level}: {estado}");
        }

        sb.AppendLine();
        sb.AppendLine(r.missedSignals.Count > 0
            ? "Señales que se te pasaron: " + string.Join(", ", r.missedSignals)
            : "No se te pasó ninguna señal de phishing.");

        if (r.pretest.HasData || r.postest.HasData)
        {
            sb.AppendLine();
            if (r.pretest.HasData) sb.Append($"Antes: {r.pretest.correct}/{r.pretest.total}   ");
            if (r.postest.HasData) sb.Append($"Después: {r.postest.correct}/{r.postest.total}");
            sb.AppendLine();
        }

        return sb.ToString();
    }
}

/// <summary>Congela o libera al jugador (movimiento, cámara, interacción, escáner) y el cursor.</summary>
public static class PlayerFreeze
{
    public static void Set(bool frozen)
    {
        var controller = Object.FindFirstObjectByType<PlayerController>();
        var look = Object.FindFirstObjectByType<PlayerLook>();
        var cursor = Object.FindFirstObjectByType<CursorManager>();

        if (controller != null)
        {
            controller.EnableMovement(!frozen);
            controller.EnableInteraction(!frozen);
            controller.EnableScanner(!frozen);
        }

        if (look != null)
            look.EnableLook(!frozen);

        if (cursor != null)
            cursor.SetMode(frozen ? CursorModeType.UI : CursorModeType.Gameplay);
        else
        {
            Cursor.lockState = frozen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = frozen;
        }
    }
}
