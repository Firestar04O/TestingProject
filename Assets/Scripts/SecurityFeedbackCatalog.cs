using System;
using System.Collections.Generic;

/// <summary>
/// Retroalimentación formativa del minijuego.
/// Antes, al elegir o escanear una puerta solo se mostraba "Acceso denegado" o
/// "Puerta insegura", sin explicar qué indicador de phishing había en la evidencia.
/// Este catálogo asocia cada evidencia (nombre del sprite) con una explicación breve,
/// para que la retroalimentación inmediata descrita en la tesis (3.3 y Resumen)
/// tenga contenido formativo y no solo un resultado correcto/incorrecto.
///
/// Para agregar evidencias nuevas basta con añadir una entrada con el nombre exacto
/// del sprite. Si un sprite no está en el catálogo se usa un texto genérico por tipo.
/// </summary>
public static class SecurityFeedbackCatalog
{
    private static readonly Dictionary<string, string> ByEvidence =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // --- Evidencias seguras (dominio oficial, sin pedir datos, sin urgencia) ---
            { "Safe1", "Invitación informativa del dominio oficial (tecsup.edu.pe): no pide datos y remite a los canales oficiales." },
            { "Safe2", "Solo informa un mantenimiento: no pide datos ni acciones y viene del dominio oficial (tecsup.edu.pe)." },
            { "Safe3", "Remite al Portal Académico de siempre, sin enlaces, sin urgencia y desde el dominio oficial." },

            // --- Evidencias intermedias (dominio oficial, pero piden revisar datos o la cuenta) ---
            { "Intermediate1", "Pide actualizar datos personales. Aunque el dominio parece oficial, hazlo entrando tú mismo al portal, no desde el correo." },
            { "Intermediate2", "Pide verificar tu información académica. Ante pedidos sobre tus datos, confirma por un canal oficial antes de actuar." },
            { "Intermediate3", "Habla de la seguridad de tu cuenta y de cambiar la contraseña: hazlo solo desde el portal oficial, nunca por un enlace recibido." },

            // --- Evidencias falsas (phishing) ---
            { "Fake1", "Dominio falso (tecsupp.edu.pe), urgencia de 10 minutos y enlace para 'verificar' tu contraseña: phishing." },
            { "Fake2", "Premio inesperado, plazo límite y pedido de credenciales desde un dominio falso (tecsupp.edu.pe): phishing." },
            { "Fake3", "Pide usuario, contraseña y código por correo desde un dominio falso (tecsupp.edu.pe). Ninguna institución lo hace." },
        };

    public const string GenericSafe =
        "Correo informativo: no pide credenciales, no tiene urgencia y usa el dominio oficial.";
    public const string GenericIntermediate =
        "Pide acciones sobre tu cuenta o tus datos: verifica entrando tú mismo al sitio oficial.";
    public const string GenericFake =
        "Revisa el dominio del remitente, la urgencia y si te piden credenciales: son señales de phishing.";

    public static IEnumerable<string> KnownEvidenceNames => ByEvidence.Keys;

    public static bool HasSpecificExplanation(string evidenceName)
    {
        return !string.IsNullOrEmpty(evidenceName) && ByEvidence.ContainsKey(evidenceName);
    }

    public static string GetExplanation(DoorType doorType, string evidenceName)
    {
        if (!string.IsNullOrEmpty(evidenceName) && ByEvidence.TryGetValue(evidenceName, out string text))
            return text;

        switch (doorType)
        {
            case DoorType.VerySafe: return GenericSafe;
            case DoorType.Intermediate: return GenericIntermediate;
            default: return GenericFake;
        }
    }

    public static string GetExplanation(DoorOption door)
    {
        if (door == null)
            return GenericFake;

        // Prioridad: la explicación guardada en el asset de la evidencia.
        EvidenceData evidence = door.GetEvidenceData();
        if (evidence != null && !string.IsNullOrWhiteSpace(evidence.explanation))
            return evidence.explanation;

        var sprite = door.GetEvidenceSprite();
        return GetExplanation(door.GetDoorType(), sprite != null ? sprite.name : null);
    }
}
