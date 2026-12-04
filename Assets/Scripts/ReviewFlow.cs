using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Zonas de los correos del banco (plantilla de 1280 x 640 px): dónde mirar cada señal.
/// Se expresan normalizadas (0..1, origen abajo a la izquierda) para dibujar recuadros encima.
/// </summary>
public static class EmailZones
{
    public const float Width = 1280f, Height = 640f;

    // Rectángulos en píxeles de la plantilla (x, y desde arriba, ancho, alto).
    private static readonly Rect FromLine = new Rect(176, 124, 700, 36);
    private static readonly Rect ReplyToLine = new Rect(176, 182, 700, 36);
    private static readonly Rect Subject = new Rect(176, 74, 1080, 44);
    private static readonly Rect Body = new Rect(176, 236, 1080, 190);
    private static readonly Rect LinkStatus = new Rect(144, 598, 600, 42);

    public static Rect Normalize(Rect px)
    {
        return new Rect(px.x / Width, (Height - px.y - px.height) / Height, px.width / Width, px.height / Height);
    }

    /// <summary>Zonas (normalizadas) donde se ve una señal.</summary>
    public static List<Rect> ForSignal(string signal)
    {
        var zones = new List<Rect>();
        string s = (signal ?? "").ToLowerInvariant();

        if (s.Contains("dominio"))
            zones.Add(FromLine);
        else if (s.Contains("responder"))
            zones.Add(ReplyToLine);
        else if (s.Contains("enlace"))
            zones.Add(LinkStatus);
        else if (s.Contains("urgencia") || s.Contains("amenaza"))
        {
            zones.Add(Subject);
            zones.Add(Body);
        }
        else if (s.Length > 0)
            zones.Add(Body); // pedido de datos, credenciales, premio

        return zones.Select(Normalize).ToList();
    }

    /// <summary>Qué mirar, en palabras, para cada señal.</summary>
    public static string Hint(string signal)
    {
        string s = (signal ?? "").ToLowerInvariant();
        if (s.Contains("dominio")) return "Mira el remitente letra por letra: el dominio oficial es exactamente @tecsupverse.edu.pe.";
        if (s.Contains("responder")) return "Mira «Responder a»: si es distinto del remitente, tu respuesta iría a otra persona.";
        if (s.Contains("enlace")) return "Mira a dónde lleva el enlace (la barra de abajo), no lo que dice el texto azul.";
        if (s.Contains("urgencia") || s.Contains("amenaza")) return "Mira el tono: prisa o amenazas («hoy», «último aviso», «será eliminada») buscan que no pienses.";
        if (s.Contains("credencial")) return "Mira qué te pide: nadie legítimo te pide tu contraseña por correo.";
        if (s.Contains("premio")) return "Mira la oferta: un premio que no esperabas suele pedir algo a cambio (datos o un pago).";
        if (s.Contains("datos")) return "Mira qué te pide: DNI, datos personales o de tarjeta no se envían por correo.";
        return "Revisa remitente, tono, qué te pide y a dónde lleva el enlace.";
    }
}

/// <summary>
/// Repaso progresivo cuando se pierde un intento de verificación. Cada vez enseña un poco más:
///   1.º intento perdido: lista básica de qué mirar en un correo.
///   2.º intento perdido: los correos en que se equivocó en ese intento, con la señal marcada.
///   3.º intento perdido: repaso completo de la sesión (antes del postest).
/// No da ayudas dentro del juego: el participante sigue resolviendo solo.
/// </summary>
public static class ReviewFlow
{
    /// <summary>Segundos que los botones del repaso quedan bloqueados para que se lea.</summary>
    public const float ReadSeconds = 2f;

    public const string BasicChecklist =
        "Antes de reintentar, revisa cada correo en este orden:\n\n" +
        "<b>1. Remitente:</b> ¿el dominio es exactamente @tecsupverse.edu.pe?\n" +
        "<b>2. Tono:</b> ¿te mete prisa o te amenaza?\n" +
        "<b>3. Qué te pide:</b> ¿contraseña, datos personales, un pago o «reclamar un premio»?\n" +
        "<b>4. Enlace y «Responder a»:</b> ¿llevan a otro sitio o a otra persona?\n\n" +
        "Si algo de esto falla, no es la puerta segura. Usa Tab para ver el correo en grande.";

    /// <summary>Nivel de repaso según los intentos perdidos (1, 2 o 3).</summary>
    public static int LevelForStrikes(int strikes) => Mathf.Clamp(strikes, 1, 3);

    public static void ShowForStrike(int strikes, IList<EvidenceData> attemptMistakes, int attemptTimeouts, Action done)
    {
        int level = LevelForStrikes(strikes);
        float shownAt = Time.realtimeSinceStartup;
        Action finish = () =>
        {
            SessionMetricsRecorder.Current.RecordReview(level, Time.realtimeSinceStartup - shownAt);
            done?.Invoke();
        };

        if (level == 1)
        {
            SessionFlowUI.Instance.ShowMessage("Repaso: en qué fijarte", BasicChecklist, "Reintentar", finish);
            SessionFlowUI.Instance.LockButtons(ReadSeconds);
            return;
        }

        List<EvidenceData> mistakes = Distinct(attemptMistakes);
        string intro = level == 2
            ? "Veamos dónde se escondía el engaño en los correos que elegiste en este intento."
            : "Antes de las preguntas finales, repasemos tus errores de toda la sesión.";
        string closing = level == 2 ? "Reintentar" : "Continuar";

        string extra = attemptTimeouts > 0
            ? $"\n\nAdemás se te acabó el tiempo {(attemptTimeouts == 1 ? "una vez" : attemptTimeouts + " veces")}: no hace falta escanear todo; empieza por el remitente y el enlace."
            : "";

        if (mistakes.Count == 0)
        {
            SessionFlowUI.Instance.ShowMessage("Repaso", BasicChecklist + extra, closing, finish);
            SessionFlowUI.Instance.LockButtons(ReadSeconds);
            return;
        }

        string header = level == 3
            ? intro + "\n\n" + SignalTally(mistakes) + extra
            : intro + extra;

        SessionFlowUI.Instance.ShowMessage("Repaso: tus errores", header, "Ver correos", () => ShowMistake(mistakes, 0, closing, finish));
        SessionFlowUI.Instance.LockButtons(ReadSeconds);
    }

    private static void ShowMistake(List<EvidenceData> mistakes, int index, string closing, Action finish)
    {
        if (index >= mistakes.Count)
        {
            finish();
            return;
        }

        EvidenceData e = mistakes[index];
        var zones = new List<Rect>();
        var hints = new StringBuilder();
        if (e.signals != null)
        {
            var seen = new HashSet<string>(); // «urgencia» y «amenaza» comparten consejo: sin repetir
            foreach (string s in e.signals)
            {
                zones.AddRange(EmailZones.ForSignal(s));
                string hint = EmailZones.Hint(s);
                if (seen.Add(hint))
                    hints.Append("• ").Append(hint).Append('\n');
            }
        }

        // La explicación ya empieza con «Phishing:» o «Dudoso:»; se resalta esa palabra.
        string explanation = e.explanation ?? "";
        int colon = explanation.IndexOf(':');
        if (colon > 0 && colon < 12)
            explanation = $"<b>{explanation.Substring(0, colon)}</b>{explanation.Substring(colon)}";
        string body = $"{explanation}\n<size=85%>{hints.ToString().TrimEnd()}</size>";
        bool last = index == mistakes.Count - 1;

        SessionFlowUI.Instance.ShowAnnotatedEmail(
            "Repaso: tus errores", body, e.image, zones,
            $"Correo {index + 1} de {mistakes.Count}",
            last ? closing : "Siguiente",
            () => ShowMistake(mistakes, index + 1, closing, finish));
        SessionFlowUI.Instance.LockButtons(ReadSeconds);
    }

    private static List<EvidenceData> Distinct(IList<EvidenceData> list)
    {
        var result = new List<EvidenceData>();
        if (list == null) return result;
        foreach (EvidenceData e in list)
            if (e != null && e.image != null && !result.Contains(e))
                result.Add(e);
        return result;
    }

    /// <summary>«Las señales que más se te pasaron: dominio (×3), urgencia (×1)».</summary>
    public static string SignalTally(IEnumerable<EvidenceData> mistakes)
    {
        var counts = new Dictionary<string, int>();
        foreach (EvidenceData e in mistakes)
        {
            if (e?.signals == null) continue;
            foreach (string s in e.signals)
            {
                counts.TryGetValue(s, out int n);
                counts[s] = n + 1;
            }
        }

        if (counts.Count == 0)
            return "";

        return "Las señales que más se te pasaron: " + string.Join(", ",
            counts.OrderByDescending(kv => kv.Value).Select(kv => $"<b>{kv.Key}</b> (×{kv.Value})")) + ".";
    }
}
