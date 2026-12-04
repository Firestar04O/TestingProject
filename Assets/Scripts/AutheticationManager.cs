using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>
/// Ingreso a la sesión de entrenamiento.
///
/// TecsupVerse no protege ningún recurso real: el ingreso solo identifica al participante.
/// Cualquier nombre entra con la contraseña común que entrega el facilitador. El nombre
/// escrito se guarda en el registro de la sesión (solo si el participante acepta guardarlo
/// al final).
///
/// La contraseña común no está escrita en el código: se guarda su hash SHA-256 con sal y
/// la comparación se hace en tiempo constante, coherente con las prácticas que el juego enseña.
/// </summary>
public class AuthenticationManager : MonoBehaviour
{
    private const string Salt = "TecsupVerse-demo:";

    /// <summary>SHA-256(Salt + contraseña común de la sesión).</summary>
    private const string SharedPasswordHash = "34b26969cce474ae940fdad26097df6e87c1e0ad6df51d90fa553ae9130fab9e";

    /// <summary>Largo máximo del nombre que se guarda en el registro.</summary>
    public const int MaxNameLength = 40;

    public bool ValidateLogin(string participantName, string password)
    {
        if (password == null || string.IsNullOrEmpty(NormalizeName(participantName)))
            return false;

        return FixedTimeEquals(Hash(NormalizePassword(password)), SharedPasswordHash);
    }

    /// <summary>
    /// La contraseña común se acepta sin importar mayúsculas, tildes ni espacios al inicio o al final:
    /// «Admin», «aDMIN», «ádmin» y «admín» entran; «admin1» o «admn» no.
    /// </summary>
    public static string NormalizePassword(string password)
    {
        if (password == null)
            return string.Empty;

        string decomposed = password.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Quita espacios sobrantes y recorta el nombre al largo máximo. Devuelve "" si no hay nombre.</summary>
    public static string NormalizeName(string participantName)
    {
        if (string.IsNullOrWhiteSpace(participantName))
            return string.Empty;

        string name = string.Join(" ", participantName.Trim().Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries));
        return name.Length > MaxNameLength ? name.Substring(0, MaxNameLength) : name;
    }

    public static string Hash(string value)
    {
        using (var sha = SHA256.Create())
        {
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(Salt + value));
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length)
            return false;

        int diff = 0;
        for (int i = 0; i < a.Length; i++)
            diff |= a[i] ^ b[i];

        return diff == 0;
    }
}
