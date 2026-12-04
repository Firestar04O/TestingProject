using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Registro del desempeño durante la sesión de entrenamiento.
///
/// Guarda, por sesión: el nombre que el participante escribió al ingresar, cada nivel
/// presentado, escaneo, elección (con las señales de phishing de la evidencia elegida),
/// tiempo de decisión, integridad e intentos fallidos; y, si se usan dentro del juego,
/// los resultados del pretest, del postest y de la escala SUS.
///
/// Consentimiento: nada se escribe en disco hasta que el participante pulsa
/// «Guardar mi registro» en la pantalla final (SessionArchive). Nunca se guarda la contraseña.
/// </summary>
public enum SessionEventType
{
    AttemptStarted,
    LevelPresented,
    Scan,
    Choice,
    Timeout,
    AttemptFailed,
    Completed,
    ReturnedToLogin,
    Review
}

[Serializable]
public class SessionEvent
{
    public string type;
    public float time;
    public int attempt;
    public int level;
    public string doorType;
    public string evidence;
    public string signals;
    public bool correct;
    public float decisionSeconds;
    public float integrity;
    public int strikes;
    public int scansBeforeDecision;
}

[Serializable]
public class QuestionnaireAnswer
{
    public string id;
    public string signal;
    public bool isPhishing;
    public bool answeredPhishing;
    public bool correct;
    public float seconds;
    /// <summary>Se acabó el tiempo sin responder (cuenta como incorrecta).</summary>
    public bool timedOut;
}

[Serializable]
public class QuestionnaireResult
{
    public string form;
    public int total;
    public int correct;
    public int unanswered;
    public List<QuestionnaireAnswer> answers = new List<QuestionnaireAnswer>();

    public bool HasData => total > 0;
}

[Serializable]
public class LevelSummary
{
    public int level;
    public int choices;
    public int wrongChoices;
    public int timeouts;
    public bool solved;
    public bool solvedFirstTry;
}

[Serializable]
public class SessionReport
{
    public string sessionId;
    public string sessionCode;
    public string participantName;
    /// <summary>N.° de participante que pone el facilitador en el Login ("" si no se puso).</summary>
    public string participantNumber;
    public string startedUtc;
    public string appVersion;
    public int attempts;
    public int choices;
    public int correctChoices;
    public float accuracy;
    public int timeouts;
    public int scans;
    public bool completed;
    public float totalSeconds;
    public QuestionnaireResult pretest;
    public QuestionnaireResult postest;
    public int susScore = -1;
    public int reviewsSeen;
    public int[] susAnswers = new int[0];
    public List<LevelSummary> levels = new List<LevelSummary>();
    public List<string> missedSignals = new List<string>();
    public List<SessionEvent> events = new List<SessionEvent>();
}

/// <summary>Puntajes de los cuestionarios dentro del juego.</summary>
public static class QuestionnaireScoring
{
    public const int SusItemCount = 10;

    /// <summary>
    /// Puntaje SUS (Brooke, 1996) de 0 a 100. Ítems impares: respuesta − 1; pares: 5 − respuesta;
    /// la suma se multiplica por 2,5. Devuelve −1 si faltan respuestas o alguna está fuera de 1..5.
    /// </summary>
    public static int Sus(int[] answers)
    {
        if (answers == null || answers.Length != SusItemCount)
            return -1;

        int sum = 0;
        for (int i = 0; i < SusItemCount; i++)
        {
            int a = answers[i];
            if (a < 1 || a > 5)
                return -1;

            sum += i % 2 == 0 ? a - 1 : 5 - a;
        }

        return Mathf.RoundToInt(sum * 2.5f);
    }

    public static int CountCorrect(IEnumerable<QuestionnaireAnswer> answers)
    {
        return answers == null ? 0 : answers.Count(a => a != null && a.correct);
    }
}

public class SessionMetrics
{
    private readonly Func<float> clock;
    private readonly List<SessionEvent> events = new List<SessionEvent>();
    private readonly float startTime;

    private int attempt;
    private int currentLevel = -1;
    private float levelPresentedAt;
    private int scansThisLevel;

    public string SessionId { get; }
    public string SessionCode { get; }
    public string ParticipantName { get; }
    public string ParticipantNumber { get; }
    public DateTime StartedUtc { get; }

    public IReadOnlyList<SessionEvent> Events => events;
    public int Attempts => attempt;
    public int Choices { get; private set; }
    public int CorrectChoices { get; private set; }
    public int Timeouts { get; private set; }
    public int Scans { get; private set; }
    public bool Completed { get; private set; }
    public float Accuracy => Choices == 0 ? 0f : (float)CorrectChoices / Choices;

    public QuestionnaireResult Pretest { get; private set; }
    public QuestionnaireResult Postest { get; private set; }
    public int[] SusAnswers { get; private set; }
    public int SusScore => QuestionnaireScoring.Sus(SusAnswers);

    public SessionMetrics(Func<float> clock = null, string sessionCode = null, string participantName = null, string participantNumber = null)
    {
        ParticipantNumber = SessionArchive.NormalizeParticipantNumber(participantNumber);
        this.clock = clock ?? (() => Time.realtimeSinceStartup);
        StartedUtc = DateTime.UtcNow;
        SessionCode = string.IsNullOrEmpty(sessionCode) ? CreateCode() : sessionCode;
        ParticipantName = AuthenticationManager.NormalizeName(participantName);
        // Hora local en el nombre para que el facilitador lo ubique fácilmente; la hora UTC va en el JSON.
        SessionId = $"S-{DateTime.Now:yyyyMMdd-HHmmss}-{SessionCode}";
        startTime = this.clock();
    }

    private static string CreateCode()
    {
        // Sin O/0/I/1 para evitar confusiones al copiarlo a mano.
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var random = new System.Random(Guid.NewGuid().GetHashCode());
        var sb = new StringBuilder(4);
        for (int i = 0; i < 4; i++)
            sb.Append(alphabet[random.Next(alphabet.Length)]);
        return sb.ToString();
    }

    private float Now => clock() - startTime;

    private SessionEvent Add(SessionEventType type)
    {
        var e = new SessionEvent
        {
            type = type.ToString(),
            time = Now,
            attempt = attempt,
            level = currentLevel + 1
        };
        events.Add(e);
        return e;
    }

    public void StartAttempt()
    {
        attempt++;
        currentLevel = -1;
        Add(SessionEventType.AttemptStarted);
    }

    public void PresentLevel(int levelIndex)
    {
        if (attempt == 0)
            attempt = 1;

        currentLevel = levelIndex;
        levelPresentedAt = clock();
        scansThisLevel = 0;
        Add(SessionEventType.LevelPresented);
    }

    public void RecordScan(DoorType doorType, string evidence, bool safe)
    {
        scansThisLevel++;
        Scans++;
        var e = Add(SessionEventType.Scan);
        e.doorType = doorType.ToString();
        e.evidence = evidence;
        e.correct = safe;
    }

    public void RecordChoice(DoorType doorType, string evidence, bool correct, float integrityBefore, string[] signals = null)
    {
        Choices++;
        if (correct)
            CorrectChoices++;

        var e = Add(SessionEventType.Choice);
        e.doorType = doorType.ToString();
        e.evidence = evidence;
        e.signals = signals != null && signals.Length > 0 ? string.Join(";", signals) : null;
        e.correct = correct;
        e.decisionSeconds = clock() - levelPresentedAt;
        e.integrity = integrityBefore;
        e.scansBeforeDecision = scansThisLevel;
    }

    public void RecordTimeout(float integrityBefore)
    {
        Timeouts++;
        var e = Add(SessionEventType.Timeout);
        e.decisionSeconds = clock() - levelPresentedAt;
        e.integrity = integrityBefore;
        e.scansBeforeDecision = scansThisLevel;
    }

    public void FailAttempt(int strikes)
    {
        var e = Add(SessionEventType.AttemptFailed);
        e.strikes = strikes;
    }

    public void Complete()
    {
        Completed = true;
        Add(SessionEventType.Completed);
    }

    public void ReturnedToLogin(int strikes)
    {
        var e = Add(SessionEventType.ReturnedToLogin);
        e.strikes = strikes;
    }

    /// <summary>Repaso visto tras perder un intento (nivel 1 básico, 2 dirigido, 3 completo) y su duración.</summary>
    public void RecordReview(int reviewLevel, float seconds)
    {
        ReviewsSeen++;
        var e = Add(SessionEventType.Review);
        e.strikes = reviewLevel;
        e.decisionSeconds = seconds;
    }

    public int ReviewsSeen { get; private set; }

    public void RecordQuestionnaire(QuestionnaireResult result)
    {
        if (result == null)
            return;

        result.total = result.answers.Count;
        result.correct = QuestionnaireScoring.CountCorrect(result.answers);
        result.unanswered = result.answers.Count(a => a != null && a.timedOut);

        if (string.Equals(result.form, "Postest", StringComparison.OrdinalIgnoreCase))
            Postest = result;
        else
            Pretest = result;
    }

    public void RecordSus(int[] answers)
    {
        SusAnswers = answers != null ? (int[])answers.Clone() : null;
    }

    /// <summary>Aciertos por nivel: cuántas elecciones, errores y tiempos agotados hubo en cada uno.</summary>
    public List<LevelSummary> LevelSummaries()
    {
        var byLevel = new SortedDictionary<int, LevelSummary>();

        foreach (SessionEvent e in events)
        {
            if (e.level <= 0)
                continue;

            bool isChoice = e.type == nameof(SessionEventType.Choice);
            bool isTimeout = e.type == nameof(SessionEventType.Timeout);
            if (!isChoice && !isTimeout)
                continue;

            if (!byLevel.TryGetValue(e.level, out LevelSummary s))
                byLevel[e.level] = s = new LevelSummary { level = e.level };

            if (isTimeout)
            {
                s.timeouts++;
                continue;
            }

            s.choices++;
            if (e.correct)
            {
                if (!s.solved)
                    s.solvedFirstTry = s.wrongChoices == 0 && s.timeouts == 0;
                s.solved = true;
            }
            else
            {
                s.wrongChoices++;
            }
        }

        return byLevel.Values.ToList();
    }

    /// <summary>Señales de phishing de las evidencias elegidas por error, con cuántas veces se pasaron por alto.</summary>
    public List<string> MissedSignals()
    {
        var counts = new Dictionary<string, int>();
        foreach (SessionEvent e in events)
        {
            if (e.type != nameof(SessionEventType.Choice) || e.correct || string.IsNullOrEmpty(e.signals))
                continue;

            foreach (string s in e.signals.Split(';'))
            {
                string key = s.Trim();
                if (key.Length == 0) continue;
                counts.TryGetValue(key, out int n);
                counts[key] = n + 1;
            }
        }

        return counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key)
            .Select(kv => kv.Value > 1 ? $"{kv.Key} (x{kv.Value})" : kv.Key).ToList();
    }

    public SessionReport BuildReport()
    {
        var report = new SessionReport
        {
            sessionId = SessionId,
            sessionCode = SessionCode,
            participantName = ParticipantName,
            participantNumber = ParticipantNumber ?? "",
            startedUtc = StartedUtc.ToString("o", CultureInfo.InvariantCulture),
            appVersion = Application.version,
            attempts = Attempts,
            choices = Choices,
            correctChoices = CorrectChoices,
            accuracy = Accuracy,
            timeouts = Timeouts,
            scans = Scans,
            completed = Completed,
            totalSeconds = Now,
            pretest = Pretest ?? new QuestionnaireResult { form = "Pretest" },
            postest = Postest ?? new QuestionnaireResult { form = "Postest" },
            susScore = SusScore,
            reviewsSeen = ReviewsSeen,
            susAnswers = SusAnswers ?? new int[0],
            levels = LevelSummaries(),
            missedSignals = MissedSignals()
        };
        report.events.AddRange(events);
        return report;
    }

    public string ToJson()
    {
        return JsonUtility.ToJson(BuildReport(), true);
    }

    public const string CsvHeader =
        "session_id,attempt,level,event,door_type,evidence,correct,decision_s,scans_before,integrity,strikes,time_s,signals";

    public string ToCsv()
    {
        var ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(CsvHeader);

        foreach (var e in events)
        {
            sb.Append(SessionId).Append(',')
              .Append(e.attempt.ToString(ci)).Append(',')
              .Append(e.level.ToString(ci)).Append(',')
              .Append(e.type).Append(',')
              .Append(CsvUtil.Escape(e.doorType)).Append(',')
              .Append(CsvUtil.Escape(e.evidence)).Append(',')
              .Append(e.correct ? "1" : "0").Append(',')
              .Append(e.decisionSeconds.ToString("0.00", ci)).Append(',')
              .Append(e.scansBeforeDecision.ToString(ci)).Append(',')
              .Append(e.integrity.ToString("0", ci)).Append(',')
              .Append(e.strikes.ToString(ci)).Append(',')
              .Append(e.time.ToString("0.00", ci)).Append(',')
              .Append(CsvUtil.Escape(e.signals))
              .AppendLine();
        }

        return sb.ToString();
    }
}

public static class CsvUtil
{
    public static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        if (value.IndexOfAny(new[] { ',', '"', '\n', '\r', ';' }) < 0)
            return value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

/// <summary>
/// Escribe el registro de una sesión, solo cuando el participante lo acepta.
/// Por sesión: un .json completo, un .txt legible y un .csv con los eventos; además agrega
/// una fila a TecsupVerse_Resumen.csv (una fila por participante, para abrir en Excel).
/// Carpeta por defecto: TecsupVerse_Sesiones, junto al ejecutable (en el Editor, junto a Assets).
/// </summary>
public static class SessionArchive
{
    public const string FolderName = "TecsupVerse_Sesiones";
    public const string SummaryFileName = "TecsupVerse_Resumen.csv";

    public const string SummaryHeader =
        "session_id,codigo,nombre,inicio_utc,completo,intentos,elecciones,aciertos,precision,tiempos_agotados,escaneos,duracion_s," +
        "pretest_aciertos,pretest_total,postest_aciertos,postest_total,sus,senales_falladas,repasos_vistos,pretest_sin_respuesta,postest_sin_respuesta,participante";

    /// <summary>Índice de la columna «participante» en el resumen.</summary>
    private const int ParticipantColumn = 21;

    public static string DefaultFolder
    {
        get
        {
            // En una compilación de Windows, dataPath es <juego>_Data: la carpeta queda junto al .exe.
            DirectoryInfo parent = Directory.GetParent(Application.dataPath);
            string root = parent != null ? parent.FullName : Application.persistentDataPath;
            return Path.Combine(root, FolderName);
        }
    }

    /// <summary>Guarda los archivos y devuelve la ruta base, o null si falló.</summary>
    public static string Save(SessionMetrics metrics, string folder = null)
    {
        if (metrics == null)
            return null;

        folder = string.IsNullOrEmpty(folder) ? DefaultFolder : folder;

        try
        {
            Directory.CreateDirectory(folder);
            SessionReport report = metrics.BuildReport();
            string basePath = Path.Combine(folder, metrics.SessionId);

            File.WriteAllText(basePath + ".json", JsonUtility.ToJson(report, true), Encoding.UTF8);
            File.WriteAllText(basePath + ".txt", ToReadableText(report), Encoding.UTF8);
            File.WriteAllText(basePath + "_eventos.csv", metrics.ToCsv(), Encoding.UTF8);

            string summaryPath = Path.Combine(folder, SummaryFileName);
            UpgradeSummaryHeader(summaryPath);
            bool newFile = !File.Exists(summaryPath);
            using (var writer = new StreamWriter(summaryPath, true, new UTF8Encoding(newFile)))
            {
                if (newFile)
                    writer.WriteLine(SummaryHeader);
                writer.WriteLine(ToSummaryRow(report));
            }

            GameLog.Info("Metrics", $"Registro guardado en {basePath}.json/.txt");
            return basePath;
        }
        catch (Exception ex)
        {
            GameLog.Error("Metrics", $"No se pudo guardar el registro de la sesión: {ex.Message}");
            return null;
        }
    }

    public static string ToSummaryRow(SessionReport r)
    {
        var ci = CultureInfo.InvariantCulture;
        return string.Join(",", new[]
        {
            CsvUtil.Escape(r.sessionId),
            CsvUtil.Escape(r.sessionCode),
            CsvUtil.Escape(r.participantName),
            CsvUtil.Escape(r.startedUtc),
            r.completed ? "1" : "0",
            r.attempts.ToString(ci),
            r.choices.ToString(ci),
            r.correctChoices.ToString(ci),
            r.accuracy.ToString("0.000", ci),
            r.timeouts.ToString(ci),
            r.scans.ToString(ci),
            r.totalSeconds.ToString("0.0", ci),
            r.pretest != null && r.pretest.HasData ? r.pretest.correct.ToString(ci) : "",
            r.pretest != null && r.pretest.HasData ? r.pretest.total.ToString(ci) : "",
            r.postest != null && r.postest.HasData ? r.postest.correct.ToString(ci) : "",
            r.postest != null && r.postest.HasData ? r.postest.total.ToString(ci) : "",
            r.susScore >= 0 ? r.susScore.ToString(ci) : "",
            CsvUtil.Escape(string.Join("; ", r.missedSignals)),
            r.reviewsSeen.ToString(ci),
            r.pretest != null && r.pretest.HasData ? r.pretest.unanswered.ToString(ci) : "",
            r.postest != null && r.postest.HasData ? r.postest.unanswered.ToString(ci) : "",
            CsvUtil.Escape(r.participantNumber)
        });
    }

    /// <summary>
    /// Si el resumen se creó con una versión anterior (menos columnas), actualiza solo la cabecera.
    /// Las columnas nuevas van al final, así que las filas antiguas siguen siendo válidas.
    /// </summary>
    public static void UpgradeSummaryHeader(string summaryPath)
    {
        if (!File.Exists(summaryPath))
            return;

        string[] lines = File.ReadAllLines(summaryPath, Encoding.UTF8);
        if (lines.Length == 0 || lines[0].TrimStart('\uFEFF') == SummaryHeader)
            return;

        if (!SummaryHeader.StartsWith(lines[0].TrimStart('\uFEFF'), StringComparison.Ordinal))
            return; // cabecera desconocida: no se toca.

        lines[0] = SummaryHeader;
        File.WriteAllLines(summaryPath, lines, new UTF8Encoding(true));
    }

    /// <summary>Deja solo dígitos (máx. 4). "" si no hay número.</summary>
    public static string NormalizeParticipantNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        var sb = new StringBuilder();
        foreach (char c in value.Trim())
            if (c >= '0' && c <= '9' && sb.Length < 4)
                sb.Append(c);
        string s = sb.ToString().TrimStart('0');
        return s.Length == 0 && sb.Length > 0 ? "0" : s;
    }

    /// <summary>Números de participante ya usados en el resumen (columna «participante»).</summary>
    public static HashSet<string> UsedParticipantNumbers(string folder = null)
    {
        var used = new HashSet<string>();
        string path = Path.Combine(string.IsNullOrEmpty(folder) ? DefaultFolder : folder, SummaryFileName);
        if (!File.Exists(path))
            return used;
        try
        {
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                List<string> cells = SplitCsvLine(lines[i]);
                if (cells.Count > ParticipantColumn)
                {
                    string n = NormalizeParticipantNumber(cells[ParticipantColumn]);
                    if (n.Length > 0)
                        used.Add(n);
                }
            }
        }
        catch (Exception ex)
        {
            GameLog.Warn("Metrics", $"No se pudo leer el resumen: {ex.Message}");
        }
        return used;
    }

    /// <summary>
    /// Número sugerido para el siguiente participante: el mayor usado + 1, o, si las sesiones
    /// antiguas no tienen número, la cantidad de filas del resumen + 1.
    /// </summary>
    public static int NextParticipantNumber(string folder = null)
    {
        string path = Path.Combine(string.IsNullOrEmpty(folder) ? DefaultFolder : folder, SummaryFileName);
        int rows = 0;
        try
        {
            if (File.Exists(path))
                rows = File.ReadAllLines(path, Encoding.UTF8).Skip(1).Count(l => !string.IsNullOrWhiteSpace(l));
        }
        catch (Exception) { }

        int max = 0;
        foreach (string n in UsedParticipantNumbers(folder))
            if (int.TryParse(n, out int v) && v > max)
                max = v;

        return Math.Max(max, rows) + 1;
    }

    public static List<string> SplitCsvLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Length = 0; }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    public static string ToReadableText(SessionReport r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("TecsupVerse — registro de la sesión de entrenamiento");
        sb.AppendLine("====================================================");
        sb.AppendLine($"Participante: {(string.IsNullOrEmpty(r.participantName) ? "(sin nombre)" : r.participantName)}");
        if (!string.IsNullOrEmpty(r.participantNumber))
            sb.AppendLine($"N.° de participante: {r.participantNumber}");
        sb.AppendLine($"Código de sesión: {r.sessionCode}");
        sb.AppendLine($"Inicio (UTC): {r.startedUtc}");
        sb.AppendLine($"Duración: {r.totalSeconds / 60f:0.0} min");
        sb.AppendLine($"Verificación completada: {(r.completed ? "sí" : "no")} (intentos: {r.attempts})");
        sb.AppendLine();
        sb.AppendLine($"Elecciones: {r.correctChoices} correctas de {r.choices} ({r.accuracy * 100f:0} %), tiempos agotados: {r.timeouts}, escaneos: {r.scans}");
        foreach (LevelSummary l in r.levels)
        {
            string estado = l.solvedFirstTry ? "resuelto al primer intento" : l.solved ? "resuelto" : "sin resolver";
            sb.AppendLine($"  Nivel {l.level}: {estado}; errores {l.wrongChoices}, tiempos agotados {l.timeouts}");
        }
        sb.AppendLine();
        sb.AppendLine("Señales que pasó por alto: " + (r.missedSignals.Count > 0 ? string.Join(", ", r.missedSignals) : "ninguna"));
        if (r.reviewsSeen > 0)
            sb.AppendLine($"Repasos vistos tras perder un intento: {r.reviewsSeen}");
        sb.AppendLine();
        if (r.pretest != null && r.pretest.HasData)
            sb.AppendLine($"Pretest: {r.pretest.correct} de {r.pretest.total} (sin responder a tiempo: {r.pretest.unanswered})");
        if (r.postest != null && r.postest.HasData)
            sb.AppendLine($"Postest: {r.postest.correct} de {r.postest.total} (sin responder a tiempo: {r.postest.unanswered})");
        if (r.susScore >= 0)
            sb.AppendLine($"Usabilidad (SUS): {r.susScore} de 100");
        return sb.ToString();
    }
}

/// <summary>
/// Punto de acceso global a la sesión actual. La sesión se abre al ingresar (BeginSession)
/// y se cierra al volver al Login. Ya no se guarda nada automáticamente: solo SaveCurrent(),
/// que llama la pantalla final cuando el participante acepta.
/// </summary>
public static class SessionMetricsRecorder
{
    private static SessionMetrics current;

    public static SessionMetrics Current
    {
        get
        {
            if (current == null)
            {
                // Caso del Editor: se abrió la escena del juego sin pasar por el Login.
                current = new SessionMetrics();
                GameLog.Info("Metrics", $"Sesión iniciada sin ingreso: {current.SessionId}");
            }

            return current;
        }
    }

    public static bool HasSession => current != null;

    /// <summary>Abre una sesión nueva para el participante que acaba de ingresar.</summary>
    public static SessionMetrics BeginSession(string participantName, string sessionCode = null, string participantNumber = null)
    {
        current = new SessionMetrics(null, sessionCode, participantName, participantNumber);
        GameLog.Info("Metrics", $"Sesión iniciada: {current.SessionId}");
        return current;
    }

    /// <summary>Cierra la sesión sin escribir nada (la decisión de guardar ya se tomó en la pantalla final).</summary>
    public static void EndSession()
    {
        current = null;
    }

    /// <summary>Guarda la sesión actual. Solo en Play Mode o en una compilación.</summary>
    public static string SaveCurrent(string folder = null)
    {
        if (current == null || !Application.isPlaying)
            return null;

        return SessionArchive.Save(current, folder);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
    }
}
