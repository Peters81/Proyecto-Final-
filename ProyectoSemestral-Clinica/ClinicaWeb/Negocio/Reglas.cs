using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Net.Mail;

namespace ClinicaWeb.Negocio;

public static class Reglas
{
    public static string Hash(string clave)
    {
        byte[] sal = RandomNumberGenerator.GetBytes(16);

        return "PBKDF2-SHA256$600000$" +
            Convert.ToBase64String(sal) + "$" +
            Convert.ToBase64String(
                Rfc2898DeriveBytes.Pbkdf2(
                    clave,
                    sal,
                    600000,
                    HashAlgorithmName.SHA256,
                    32
                )
            );
    }

    public static bool Verificar(string clave, string hash)
    {
        try
        {
            var p = hash.Split('$');

            return p.Length == 4 &&
                p[0] == "PBKDF2-SHA256" &&
                CryptographicOperations.FixedTimeEquals(
                    Convert.FromBase64String(p[3]),
                    Rfc2898DeriveBytes.Pbkdf2(
                        clave,
                        Convert.FromBase64String(p[2]),
                        int.Parse(p[1]),
                        HashAlgorithmName.SHA256,
                        32
                    )
                );
        }
        catch
        {
            return false;
        }
    }

    public static void Exigir(bool ok, string mensaje)
    {
        if (!ok)
        {
            throw new ArgumentException(mensaje);
        }
    }

    public static string Texto(string? s, int max, string nombre)
    {
        s = (s ?? "").Trim();

        Exigir(
            s.Length > 0 && s.Length <= max,
            $"Revise {nombre}: es obligatorio y admite hasta {max} caracteres."
        );

        return s;
    }

    public static string Cedula(string s)
    {
        s = Texto(s, 30, "cédula").ToUpperInvariant();

        Exigir(
            Regex.IsMatch(s, @"^[A-Z0-9]+(?:-[A-Z0-9]+)*$"),
            "La cédula admite letras, números y guiones, sin espacios."
        );

        return s;
    }

    public static string Correo(string s)
    {
        s = Texto(s, 150, "correo").ToLowerInvariant();

        Exigir(
            MailAddress.TryCreate(s, out var m) &&
            m.Address == s &&
            m.Host.Contains('.') &&
            !s.Any(char.IsWhiteSpace),
            "Ingrese un correo completo como nombre@correo.com."
        );

        return s;
    }

    public static string Telefono(string s)
    {
        s = Texto(s, 20, "teléfono");

        Exigir(
            Regex.IsMatch(s, @"^\+?[0-9 -]{7,20}$"),
            "Revise el teléfono (mínimo 7 caracteres)."
        );

        return s;
    }

    public static string Usuario(string s)
    {
        s = Texto(s, 50, "usuario").ToLowerInvariant();

        Exigir(
            Regex.IsMatch(s, @"^[a-z0-9][a-z0-9._-]{2,49}$"),
            "Usuario de 3 a 50 caracteres: letras, números, punto o guion."
        );

        return s;
    }

    public static void Clave(string s)
    {
        Exigir(
            !string.IsNullOrWhiteSpace(s) &&
            s.Length >= 8 &&
            s.Length <= 128,
            "La contraseña debe tener entre 8 y 128 caracteres."
        );
    }

    public static DateTime Ahora => DateTime.UtcNow.AddHours(-5);
}