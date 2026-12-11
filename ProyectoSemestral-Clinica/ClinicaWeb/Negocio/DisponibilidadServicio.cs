using System.Data.Common;
using ClinicaWeb.Datos;
namespace ClinicaWeb.Negocio;
public static class DisponibilidadServicio
{
    // Una sola regla para catálogo, consulta de turnos, reservas y creación de horarios.
    public static bool Habilitado(DbConnection c,DbTransaction? tx,FirmaDigitalServicio firma,long id,bool bloquear=false)
    {
        var filas=BD.Filas(c,"SELECT id FROM usuario WHERE id=@id AND rol='medico' AND activo=1 AND EXISTS (SELECT 1 FROM especialidad e WHERE e.nombre=usuario.especialidad AND e.activo=1)"+(bloquear?" FOR UPDATE":""),tx,("id",id));
        if(filas.Count!=1)return false;
        return firma.Estado(c,tx,"usuario",id)=="íntegro";
    }
    public static List<Dictionary<string,object?>> Catalogo(DbConnection c,FirmaDigitalServicio firma)
    {
        return BD.Filas(c,"SELECT id,nombre,especialidad FROM usuario WHERE rol='medico' AND activo=1 ORDER BY nombre")
            .Where(m=>Habilitado(c,null,firma,Convert.ToInt64(m["id"]))).ToList();
    }
}
