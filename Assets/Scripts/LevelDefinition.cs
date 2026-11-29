using UnityEngine;

/// <summary>
/// Un nivel del minijuego guardado como asset. Envuelve la misma LevelConfig que ya usa
/// VerificationManager, de modo que los niveles se pueden editar, reordenar o agregar
/// sin modificar la escena ni el código.
/// </summary>
[CreateAssetMenu(menuName = "TecsupVerse/Nivel", fileName = "Nivel")]
public class LevelDefinition : ScriptableObject
{
    public LevelConfig config = new LevelConfig();

    [TextArea(2, 4)]
    [Tooltip("Qué practica el jugador en este nivel (solo documentación).")]
    public string learningGoal;
}
