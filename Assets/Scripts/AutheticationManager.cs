using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>
/// Autenticación con credenciales simuladas (demostración local).
///
/// Antes, el usuario y la contraseña estaban escritos en texto plano en el código.
/// Para que el propio prototipo sea coherente con las prácticas de seguridad que
/// promueve, ahora solo se guardan sus hashes SHA-256 con sal y la comparación se
/// hace en tiempo constante. Las credenciales de demostración no cambian.
///
/// Nota: sigue siendo una autenticación de demostración (sin servidor, sin bloqueo
/// por intentos ni almacenamiento seguro de usuarios); no es un mecanismo de producción.
/// </summary>
public class AuthenticationManager : MonoBehaviour
{
    private const string Salt = "TecsupVerse-demo:";

    // SHA-256(Salt + valor) de las credenciales de demostración.
    private const string DemoUserHash = "839c37c3f5b4e2abf7b4bffb98d40abc2af5d17379cb43783e754bb8f6984d55";
    private const string DemoPasswordHash = "d56541ecd4eb012800bedc63afbd54823b20f5564c9ed9077e038c261b97b896";

    public bool ValidateLogin(string username, string password)
    {
        if (username == null || password == null)
            return false;

        bool userOk = FixedTimeEquals(Hash(username), DemoUserHash);
        bool passwordOk = FixedTimeEquals(Hash(password), DemoPasswordHash);

        // '&' (no '&&') para no revelar por tiempo cuál de los dos campos falló.
        return userOk & passwordOk;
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
