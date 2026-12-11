using System.Security.Cryptography;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using ClinicaWeb.Datos;
using Microsoft.AspNetCore.DataProtection;

namespace ClinicaWeb.Negocio;

public interface IServicioCriptografico
{
    string Algoritmo { get; }
}

public interface IFirmaDigital : IServicioCriptografico
{
    byte[] Firmar(long usuario, byte[] datos);

    bool Verificar(long usuario, byte[] datos, byte[] firma);
}

public interface IHashContrasena : IServicioCriptografico
{
    string Crear(string clave);

    bool Verificar(string clave, string hash);
}

public sealed class HashServicio : IHashContrasena
{
    public string Algoritmo => "PBKDF2-SHA256";

    public string Crear(string clave) => Reglas.Hash(clave);

    public bool Verificar(string clave, string hash) =>
        Reglas.Verificar(clave, hash);
}

// Las claves se guardan fuera de MySQL.
// No se regeneran si falta una parte del par.

public sealed class FirmaDigitalServicio(
    IDataProtectionProvider protector,
    string directorio
) : IFirmaDigital
{
    public string Algoritmo => "RSA-2048/SHA-256/PSS";

    private static readonly object Candado = new();

    private string Ruta(long u, string extension) =>
        Path.Combine(directorio, $"usuario-{u}.{extension}");

    public void Preparar(long u)
    {
        lock (Candado)
        {
            Directory.CreateDirectory(directorio);

            string priv = Ruta(u, "priv");
            string pub = Ruta(u, "pub");

            if (File.Exists(priv) && File.Exists(pub))
                return;

            if (File.Exists(priv) || File.Exists(pub))
                throw new InvalidOperationException(
                    "Par de claves incompleto."
                );

            using var rsa = RSA.Create(2048);

            File.WriteAllBytes(
                priv,
                protector
                    .CreateProtector("FirmaClinica-v1")
                    .Protect(rsa.ExportPkcs8PrivateKey())
            );

            File.WriteAllBytes(
                pub,
                rsa.ExportSubjectPublicKeyInfo()
            );
        }
    }

    public byte[] Firmar(long usuario, byte[] datos)
    {
        Preparar(usuario);

        using var rsa = RSA.Create();

        rsa.ImportPkcs8PrivateKey(
            protector
                .CreateProtector("FirmaClinica-v1")
                .Unprotect(
                    File.ReadAllBytes(Ruta(usuario, "priv"))
                ),
            out _
        );

        return rsa.SignData(
            datos,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pss
        );
    }

    public bool Verificar(
        long usuario,
        byte[] datos,
        byte[] firma
    )
    {
        try
        {
            using var rsa = RSA.Create();

            rsa.ImportSubjectPublicKeyInfo(
                File.ReadAllBytes(Ruta(usuario, "pub")),
                out _
            );

            return rsa.VerifyData(
                datos,
                firma,
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pss
            );
        }
        catch
        {
            return false;
        }
    }

    // Serialización estable y sin ambigüedades.
    // No depende del idioma del equipo ni de
    // concatenaciones sin separadores.

    public static byte[] Contenido(
        DbConnection c,
        DbTransaction? tx,
        string tipo,
        long id
    )
    {
        string sql = tipo switch
        {
            "usuario" or "inicio-personal" =>
                "SELECT id,nombre,cedula,correo,telefono," +
                "acceso,hash,rol,especialidad,activo " +
                "FROM usuario WHERE id=@id",

            "cita" =>
                "SELECT ci.id,ci.turno_id,t.medico_id," +
                "ci.nombre,ci.cedula,ci.correo,ci.telefono," +
                "ci.inicio,ci.estado,ci.motivo,ci.observacion," +
                "ci.nota,ci.codigo,ci.origen " +
                "FROM cita ci JOIN turno t ON t.id=ci.turno_id " +
                "WHERE ci.id=@id",

            "necesidad" =>
                "SELECT id,descripcion,cantidad,solicitante_id," +
                "estado,fecha FROM necesidad WHERE id=@id",

            "auditoria" =>
                "SELECT id,tipo,registro_id,actor_id,decision," +
                "justificacion,anterior,actual,fecha " +
                "FROM auditoria_integridad WHERE id=@id",

            "modalidad" =>
                "SELECT cita_id,modalidad " +
                "FROM modalidad_cita WHERE cita_id=@id",

            "pago" =>
                "SELECT id,cita_id,importe,metodo,fecha " +
                "FROM pago WHERE id=@id",

            "expediente" =>
                "SELECT id,cita_id,cedula,medico_id,titulo," +
                "nota,archivo,fecha FROM expediente WHERE id=@id",

            "examen" =>
                "SELECT id,cita_id,cedula,medico_id,tipo," +
                "resultado,archivo,estado,fecha " +
                "FROM examen WHERE id=@id",

            _ => throw new ArgumentException("Tipo inválido")
        };

        var fila = BD.Filas(
            c,
            sql,
            tx,
            ("id", id)
        ).Single();

        return JsonSerializer.SerializeToUtf8Bytes(
            new[] { tipo }
                .Concat(
                    fila.Select(
                        x => x.Key + "=" +
                        (
                            x.Value is null
                                ? ""

                            : x.Value is byte[] bin
                                ? Convert.ToHexString(
                                    SHA256.HashData(bin)
                                )

                            : x.Key is "inicio" or "fecha"
                                ? Convert.ToDateTime(
                                    x.Value,
                                    CultureInfo.InvariantCulture
                                ).ToString(
                                    "yyyy-MM-dd HH:mm:ss",
                                    CultureInfo.InvariantCulture
                                )

                            : x.Key == "importe"
                                ? Convert.ToDecimal(
                                    x.Value,
                                    CultureInfo.InvariantCulture
                                ).ToString(
                                    "0.00",
                                    CultureInfo.InvariantCulture
                                )

                            : Convert.ToString(
                                x.Value,
                                CultureInfo.InvariantCulture
                            )
                        )
                    )
                )
                .ToArray()
        );
    }

    public void Sellar(
        DbConnection c,
        DbTransaction tx,
        string tipo,
        long id,
        long usuario
    )
    {
        var datos = Contenido(c, tx, tipo, id);

        BD.Ejecutar(
            c,
            "INSERT INTO sello " +
            "(tipo,registro_id,usuario_id,contenido,firma,fecha) " +
            "VALUES(@t,@i,@u,@d,@f,@h)",
            tx,
            ("t", tipo),
            ("i", id),
            ("u", usuario),
            ("d", datos),
            ("f", Firmar(usuario, datos)),
            ("h", Reglas.Ahora.ToString("yyyy-MM-dd HH:mm:ss"))
        );
    }

    public string Estado(
        DbConnection c,
        DbTransaction? tx,
        string tipo,
        long id
    )
    {
        var s = BD.Filas(
            c,
            "SELECT usuario_id,firma FROM sello " +
            "WHERE tipo=@t AND registro_id=@i " +
            "ORDER BY id DESC LIMIT 1",
            tx,
            ("t", tipo),
            ("i", id)
        ).FirstOrDefault();

        if (s is null)
            return "sin firma";

        return Verificar(
            Convert.ToInt64(s["usuario_id"]),
            Contenido(c, tx, tipo, id),
            (byte[])s["firma"]!
        )
            ? "íntegro"
            : "alterado";
    }

    public void ExigirIntegro(
        DbConnection c,
        DbTransaction tx,
        string tipo,
        long id
    ) =>
        Reglas.Exigir(
            Estado(c, tx, tipo, id) == "íntegro",
            "El registro no tiene una firma válida. No se puede modificar."
        );
}