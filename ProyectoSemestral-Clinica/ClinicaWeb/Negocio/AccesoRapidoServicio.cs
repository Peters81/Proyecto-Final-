using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Net;
using System.Net.Mail;
using ClinicaWeb.Datos;
namespace ClinicaWeb.Negocio;
// Código de un solo uso, asociado a la identidad y al correo registrado.
public static class AccesoRapidoServicio
{
    private record Reto(string Cedula,string Correo,byte[] Hash,DateTime Vence,int Intentos);
    private record Permiso(string Cedula,string Correo,DateTime Vence);
    private static readonly Dictionary<string,Reto> Retos=new();
    private static readonly Dictionary<string,Permiso> Permisos=new();
    private static readonly Dictionary<string,DateTime> Ultimo=new();
    private static readonly object Candado=new();
    private static byte[] Hash(string s)=>SHA256.HashData(Encoding.UTF8.GetBytes(s));
    public static string Solicitar(string cedula,string? correo)
    {
        cedula=Reglas.Cedula(cedula);
        using var c=Conexion.Abrir();
        var perfil=BD.Filas(c,"SELECT correo FROM paciente WHERE cedula=@ce",null,("ce",cedula)).FirstOrDefault();
        string destino=perfil is null?(string.IsNullOrWhiteSpace(correo)?"":Reglas.Correo(correo)):perfil["correo"]?.ToString()??"";
        string id=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        string codigo=RandomNumberGenerator.GetInt32(0,1000000).ToString("D6");
        lock(Candado){
            var ahora=DateTime.UtcNow;
            foreach(var k in Retos.Where(x=>x.Value.Vence<=ahora).Select(x=>x.Key).ToArray())Retos.Remove(k);
            foreach(var k in Permisos.Where(x=>x.Value.Vence<=ahora).Select(x=>x.Key).ToArray())Permisos.Remove(k);
            foreach(var k in Ultimo.Where(x=>x.Value.AddMinutes(5)<=ahora).Select(x=>x.Key).ToArray())Ultimo.Remove(k);
            if(Ultimo.TryGetValue(cedula,out var anterior)&&anterior.AddSeconds(45)>ahora)throw new ArgumentException("Espere 45 segundos antes de solicitar otro código.");
            Ultimo[cedula]=ahora;
            foreach(var k in Retos.Where(x=>x.Value.Cedula==cedula).Select(x=>x.Key).ToArray())Retos.Remove(k);
            Retos[id]=new(cedula,destino,Hash(id+codigo),ahora.AddMinutes(5),0);
        }
        // No revelar si una cédula está registrada. En la demostración local el código aparece solo en la consola del servidor.
        if(destino.Length>0){try{Enviar(destino,codigo);}catch{lock(Candado)Retos.Remove(id);throw;}}
        return id;
    }
    private static void Enviar(string correo,string codigo)
    {
        if((Environment.GetEnvironmentVariable("CLINICA_DEMO_OTP")=="1")&&Environment.GetEnvironmentVariable("CLINICA_SMTP_HOST") is null){Console.WriteLine($"[SOLO DEMO LOCAL] Código de verificación: {codigo}");return;}
        string host=Environment.GetEnvironmentVariable("CLINICA_SMTP_HOST")??throw new ArgumentException("Configure el correo SMTP antes de usar acceso rápido.");
        string usuario=Environment.GetEnvironmentVariable("CLINICA_SMTP_USER")??"";
        string clave=Environment.GetEnvironmentVariable("CLINICA_SMTP_PASSWORD")??"";
        string remitente=Environment.GetEnvironmentVariable("CLINICA_SMTP_FROM")??usuario;
        using var smtp=new SmtpClient(host,int.Parse(Environment.GetEnvironmentVariable("CLINICA_SMTP_PORT")??"587")){EnableSsl=true,Credentials=new NetworkCredential(usuario,clave),Timeout=10000};
        using var mensaje=new MailMessage(remitente,correo,"Clínica Vital: verificación",$"Su código es {codigo}. Vence en cinco minutos. No lo comparta.");smtp.Send(mensaje);
    }
    public static string? Verificar(string id,string codigo)
    {
        lock(Candado){
            if(string.IsNullOrEmpty(id)||!Retos.TryGetValue(id,out var r)||r.Vence<=DateTime.UtcNow||r.Intentos>=5)return null;
            Retos[id]=r! with {Intentos=r!.Intentos+1};
            if(r.Correo.Length==0||codigo?.Length!=6||!CryptographicOperations.FixedTimeEquals(r.Hash,Hash(id+codigo)))return null;
            Retos.Remove(id);string permiso=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));Permisos[permiso]=new(r.Cedula,r.Correo,DateTime.UtcNow.AddMinutes(15));return permiso;
        }
    }
    public static void ComprobarCorreo(System.Data.Common.DbConnection c,System.Data.Common.DbTransaction tx,string cedula,string correo){var f=BD.Filas(c,"SELECT correo FROM paciente WHERE cedula=@ce",tx,("ce",cedula)).FirstOrDefault();Reglas.Exigir(f is null||f["correo"]?.ToString()==correo,"Use el correo que está registrado para esta identificación.");}
    public static bool Autorizar(string? token,string cedula,string? correo=null){lock(Candado)return token is not null&&Permisos.TryGetValue(token,out var p)&&p.Vence>DateTime.UtcNow&&p.Cedula==cedula&&(correo is null||p.Correo==correo);}
}
