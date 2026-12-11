using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ClinicaWeb.Datos;
using ClinicaWeb.Negocio;
namespace ClinicaWeb.Pages;
// Código C# de la vista Razor: consulta datos y verifica la firma antes de mostrar el estado.
public sealed class ComprobanteModel(FirmaDigitalServicio firma):PageModel
{
    public string Estado { get; private set; }="";
    public string Integridad { get; private set; }="";
    public string? Detalle { get; private set; }
    public IActionResult OnGet(string codigo){Response.Headers.CacheControl="no-store";Response.Headers["Referrer-Policy"]="no-referrer";if(codigo.Length!=32||!codigo.All(Uri.IsHexDigit))return NotFound();using var c=Conexion.Abrir();using var tx=c.BeginTransaction();var f=BD.Filas(c,"SELECT id,estado,nombre,inicio,cedula FROM cita WHERE codigo=@c",tx,("c",codigo)).FirstOrDefault();if(f is null)return NotFound();Integridad=firma.Estado(c,tx,"cita",Convert.ToInt64(f["id"]));Estado=Integridad=="íntegro"?f["estado"]?.ToString()??"":"Estado no confiable";if(Integridad=="íntegro"&&(User.IsInRole("recepcion")||User.IsInRole("administrador")))Detalle=$"{f["nombre"]} · {f["cedula"]} · {f["inicio"]}";tx.Commit();return Page();}
}
