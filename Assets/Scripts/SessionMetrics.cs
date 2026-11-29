using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Registro anónimo del desempeño durante el minijuego.
///
/// La tesis (1.4 "Identificación del problema") declara como indicador "el desempeño
/// durante el minijuego", pero el prototipo no guardaba ningún dato de la partida.
/// Esta clase registra, por sesión, cada nivel presentado, escaneo, elección,
/// tiempo de decisión, integridad e intentos fallidos, y lo exporta a CSV y JSON
/// para analizarlo junto con el pretest/postest.
///
/// Privacidad: no se guarda el usuario, la contraseña ni datos personales. Cada sesión
/// recibe un código corto (SessionCode) que el facilitador anota en la hoja del
/// participante para vincular el registro con sus instrumentos.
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
    ReturnedToLogin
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
    public bool correct;
    public float decisionSeconds;
    public float integrity;
    public int strikes;
    public int scansBeforeDecision;
}

[Serializable]
public class SessionReport
{
    public string sessionId;
    public string sessionCode;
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
    public List<SessionEvent> events = new List<SessionEvent>();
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
    public DateTime StartedUtc { get; }

    public IReadOnlyList<SessionEvent> Events => events;
    public int Attempts => attempt;
    public int Choices { get; private set; }
    public int CorrectChoices { get; private set; }
    public int Timeouts { get; private set; }
    public int Scans { get; private set; }
    public bool Completed { get; private set; }
    public float Accuracy => Choices == 0 ? 0f : (float)CorrectChoices / Choices;

    public SessionMetrics(Func<float> clock = null, string sessionCode = null)
    {
        this.clock = clock ?? (() => Time.realtimeSinceStartup);
        StartedUtc = DateTime.UtcNow;
        SessionCode = string.IsNullOrEmpty(sessionCode) ? CreateCode() : sessionCode;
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

    public void RecordChoice(DoorType doorType, string evidence, bool correct, float integrityBefore)
    {
        Choices++;
        if (correct)
            CorrectChoices++;

        var e = Add(SessionEventType.Choice);
        e.doorType = doorType.ToString();
        e.evidence = evidence;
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

    public SessionReport BuildReport()
    {
        var report = new SessionReport
        {
            sessionId = SessionId,
            sessionCode = SessionCode,
            startedUtc = StartedUtc.ToString("o", CultureInfo.InvariantCulture),
            appVersion = Application.version,
            attempts = Attempts,
            choices = Choices,
            correctChoices = CorrectChoices,
            accuracy = Accuracy,
            timeouts = Timeouts,
            scans = Scans,
            completed = Completed,
            totalSeconds = Now
        };
        report.events.AddRange(events);
        return report;
    }

    public string ToJson()
    {
        return JsonUtility.ToJson(BuildReport(), true);
    }

    public const string CsvHeader =
        "session_id,attempt,level,event,door_type,evidence,correct,decision_s,scans_before,integrity,strikes,time_s";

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
              .Append(Escape(e.doorType)).Append(',')
              .Append(Escape(e.evidence)).Append(',')
              .Append(e.correct ? "1" : "0").Append(',')
              .Append(e.decisionSeconds.ToString("0.00", ci)).Append(',')
              .Append(e.scansBeforeDecision.ToString(ci)).Append(',')
              .Append(e.integrity.ToString("0", ci)).Append(',')
              .Append(e.strikes.ToString(ci)).Append(',')
              .Append(e.time.ToString("0.00", ci))
              .AppendLine();
        }

        return sb.ToString();
    }

    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0)
            return value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

/// <summary>
/// Punto de acceso global a la sesión actual. Guarda los archivos solo en Play Mode
/// o en una compilación (nunca durante las pruebas EditMode).
/// Ruta: Application.persistentDataPath/TecsupVerse_Sesiones/
/// (en Windows: %USERPROFILE%/AppData/LocalLow/&lt;Company&gt;/&lt;Product&gt;/TecsupVerse_Sesiones).
/// </summary>
public static class SessionMetricsRecorder
{
    public const string FolderName = "TecsupVerse_Sesiones";

    private static SessionMetrics current;
    private static bool dirty;

    public static SessionMetrics Current
    {
        get
        {
            if (current == null)
            {
                current = new SessionMetrics();
                GameLog.Info("Metrics", $"Sesión iniciada: {current.SessionId}");
            }

            dirty = true;
            return current;
        }
    }

    public static bool HasSession => current != null;

    /// <summary>Descarta la sesión actual (p. ej. al volver al Login para un nuevo participante).</summary>
    public static void EndSession()
    {
        Save();
        current = null;
        dirty = false;
    }

    public static string Save()
    {
        if (current == null || !dirty || !Application.isPlaying)
            return null;

        try
        {
            string folder = Path.Combine(Application.persistentDataPath, FolderName);
            Directory.CreateDirectory(folder);

            string basePath = Path.Combine(folder, current.SessionId);
            File.WriteAllText(basePath + ".csv", current.ToCsv(), Encoding.UTF8);
            File.WriteAllText(basePath + ".json", current.ToJson(), Encoding.UTF8);

            dirty = false;
            GameLog.Info("Metrics", $"Registro guardado en {basePath}.csv/.json");
            return basePath;
        }
        catch (Exception ex)
        {
            GameLog.Error("Metrics", $"No se pudo guardar el registro de la sesión: {ex.Message}");
            return null;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
        dirty = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    private static void OnQuitting()
    {
        Save();
    }
}
