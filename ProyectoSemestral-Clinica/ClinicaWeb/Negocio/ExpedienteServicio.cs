using System.Data.Common;
using ClinicaWeb.Datos;
using ClinicaWeb.Entidades;
namespace ClinicaWeb.Negocio;
public sealed class ExpedienteServicio(FirmaDigitalServicio firma)
{
    private List<Dictionary<string,object?>> Citas(DbConnection c,DbTransaction? tx,long medico,string? cedula=null){
        var filas=BD.Filas(c,"SELECT ci.id,ci.cedula,ci.nombre,ci.inicio,ci.estado,ci.nota FROM cita ci JOIN turno t ON t.id=ci.turno_id WHERE t.medico_id=@m AND ci.estado IN ('confirmada','atendida') AND (@ce IS NULL OR ci.cedula=@ce) ORDER BY ci.inicio DESC",tx,("m",medico),("ce",cedula));
        return filas.Where(f=>firma.Estado(c,tx,"cita",Convert.ToInt64(f["id"]))=="íntegro").ToList();
    }
    public object Pacientes(long medico){using var c=Conexion.Abrir();using var tx=c.BeginTransaction();var pacientes=Citas(c,tx,medico).GroupBy(f=>f["cedula"]!.ToString()).Select(g=>new{cedula=g.Key,nombre=g.First()["nombre"],ultima=g.First()["inicio"]}).ToList();tx.Commit();return pacientes;}
    public object Historial(long medico,string cedula){using var c=Conexion.Abrir();using var tx=c.BeginTransaction();var citas=Citas(c,tx,medico,Reglas.Cedula(cedula));Reglas.Exigir(citas.Count>0,"Paciente fuera de su historial autorizado.");var ids=citas.Select(f=>Convert.ToInt64(f["id"])).ToHashSet();
        var documentos=BD.Filas(c,"SELECT id,cita_id,titulo,nota,fecha,CASE WHEN archivo IS NULL THEN 0 ELSE 1 END AS adjunto FROM expediente WHERE medico_id=@m AND cedula=@ce ORDER BY fecha DESC,id DESC",tx,("m",medico),("ce",cedula)).Where(f=>ids.Contains(Convert.ToInt64(f["cita_id"]))).ToList();
        foreach(var f in documentos){f["integridad"]=firma.Estado(c,tx,"expediente",Convert.ToInt64(f["id"]));if(f["integridad"]!.ToString()!="íntegro"){f["titulo"]="Registro no confiable";f["nota"]="";f["adjunto"]=0;}}
        var examenes=BD.Filas(c,"SELECT id,cita_id,tipo,resultado,estado,fecha,CASE WHEN archivo IS NULL THEN 0 ELSE 1 END AS adjunto FROM examen WHERE medico_id=@m AND cedula=@ce ORDER BY fecha DESC",tx,("m",medico),("ce",cedula)).Where(f=>ids.Contains(Convert.ToInt64(f["cita_id"]))).ToList();
        foreach(var f in examenes){f["integridad"]=firma.Estado(c,tx,"examen",Convert.ToInt64(f["id"]));if(f["integridad"]!.ToString()!="íntegro"){f["tipo"]="Registro no confiable";f["resultado"]="";f["adjunto"]=0;}if(f["estado"]!.ToString()!="publicado")f["adjunto"]=0;}
        tx.Commit();return new{nombre=citas[0]["nombre"],cedula,citas,documentos,examenes};
    }
    public object Crear(long medico,ExpedienteDatos d){var titulo=Reglas.Texto(d.Titulo,120,"título");var nota=Reglas.Texto(d.Nota,4000,"anotación");byte[]? pdf=null;if(!string.IsNullOrEmpty(d.PdfBase64)){Reglas.Exigir(d.PdfBase64.Length<=7000000,"PDF demasiado grande.");try{pdf=Convert.FromBase64String(d.PdfBase64);}catch(FormatException){throw new ArgumentException("PDF inválido.");}Reglas.Exigir(pdf.Length<=5*1024*1024&&pdf.AsSpan().StartsWith("%PDF-"u8),"Seleccione un PDF válido de hasta 5 MiB.");}
        using var c=Conexion.Abrir();using var tx=c.BeginTransaction();var cita=BD.Filas(c,"SELECT ci.cedula FROM cita ci JOIN turno t ON t.id=ci.turno_id WHERE ci.id=@i AND t.medico_id=@m AND ci.estado='atendida' FOR UPDATE",tx,("i",d.CitaId),("m",medico)).FirstOrDefault();Reglas.Exigir(cita is not null,"Seleccione una cita propia atendida.");firma.ExigirIntegro(c,tx,"cita",d.CitaId);BD.Ejecutar(c,"INSERT INTO expediente(cita_id,cedula,medico_id,titulo,nota,archivo,fecha) VALUES(@i,@ce,@m,@t,@n,@a,@f)",tx,("i",d.CitaId),("ce",cita!["cedula"]),("m",medico),("t",titulo),("n",nota),("a",pdf),("f",Reglas.Ahora.ToString("yyyy-MM-dd HH:mm:ss")));var id=BD.Id(c,tx);firma.Sellar(c,tx,"expediente",id,medico);tx.Commit();return new{mensaje="Documento clínico registrado y firmado."};
    }
    public byte[] Descargar(long medico,long id){using var c=Conexion.Abrir();using var tx=c.BeginTransaction();var f=BD.Filas(c,"SELECT e.archivo,e.cita_id FROM expediente e JOIN cita ci ON ci.id=e.cita_id AND ci.cedula=e.cedula JOIN turno t ON t.id=ci.turno_id WHERE e.id=@i AND e.medico_id=@m AND t.medico_id=@m AND ci.estado='atendida'",tx,("i",id),("m",medico)).FirstOrDefault();Reglas.Exigir(f is not null&&f["archivo"] is byte[],"Documento no disponible.");firma.ExigirIntegro(c,tx,"cita",Convert.ToInt64(f!["cita_id"]));firma.ExigirIntegro(c,tx,"expediente",id);var pdf=(byte[])f["archivo"]!;tx.Commit();return pdf;}
}
