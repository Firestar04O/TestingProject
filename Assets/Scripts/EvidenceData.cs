using UnityEngine;

/// <summary>
/// Una evidencia del minijuego: la imagen del correo que se muestra en la tableta,
/// su clasificación (segura, dudosa o falsa), el tema del nivel, las señales de phishing
/// que contiene y la explicación que se muestra al jugador después de elegir o escanear.
///
/// Los assets se generan con el menú TecsupVerse → Construir banco de evidencias
/// a partir de Assets/Evidencias/evidencias.json, pero también pueden editarse a mano.
/// </summary>
[CreateAssetMenu(menuName = "TecsupVerse/Evidencia", fileName = "Evidencia")]
public class EvidenceData : ScriptableObject
{
    [Tooltip("Imagen del correo que se muestra en la tableta.")]
    public Sprite image;

    [Tooltip("Clasificación de la evidencia. Solo VerySafe es la respuesta correcta.")]
    public DoorType type = DoorType.VerySafe;

    [Tooltip("Tema del nivel al que pertenece (por ejemplo, Dominio del remitente).")]
    public string theme;

    [Tooltip("Asunto del correo, para identificarlo en el registro.")]
    public string subject;

    [Tooltip("Señales de phishing presentes (dominio, urgencia, pedido de datos...). Vacío en las seguras.")]
    public string[] signals = new string[0];

    [TextArea(2, 5)]
    [Tooltip("Explicación breve que se muestra al jugador.")]
    public string explanation;

    public bool IsValid => image != null && !string.IsNullOrWhiteSpace(explanation);
}
