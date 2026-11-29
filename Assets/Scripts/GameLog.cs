using System.Diagnostics;
using Debug = UnityEngine.Debug;

/// <summary>
/// Registro centralizado de TecsupVerse.
/// - Todos los mensajes llevan el prefijo [TecsupVerse][Categoría] para poder filtrarlos
///   en la consola de Unity o en el Player.log de una compilación.
/// - Verbose() solo se compila en el Editor, en Development Build o con el símbolo
///   TECSUP_VERBOSE: en la compilación final esas llamadas desaparecen y no generan
///   texto ni basura (GC).
/// - Info/Warn/Error se mantienen siempre, porque sirven para diagnosticar sesiones
///   con participantes.
/// Nunca se registran contraseñas ni datos personales.
/// </summary>
public static class GameLog
{
    public const string Prefix = "[TecsupVerse]";

    public static string Format(string category, string message)
    {
        return string.IsNullOrEmpty(category)
            ? $"{Prefix} {message}"
            : $"{Prefix}[{category}] {message}";
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("TECSUP_VERBOSE")]
    public static void Verbose(string category, string message)
    {
        Debug.Log(Format(category, message));
    }

    public static void Info(string category, string message)
    {
        Debug.Log(Format(category, message));
    }

    public static void Warn(string category, string message)
    {
        Debug.LogWarning(Format(category, message));
    }

    public static void Error(string category, string message)
    {
        Debug.LogError(Format(category, message));
    }
}
