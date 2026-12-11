using ClinicaWeb.Datos;
using ClosedXML.Excel;
namespace ClinicaWeb.Negocio;
public static class ReporteServicio
{
    // No se generan balances basados en citas o pagos sin firma válida.
    public record Incidencia(string Tipo,long Id,string Integridad);
    public record ResultadoReporte(byte[]? Archivo,List<Incidencia> Incidencias);
    private static List<Incidencia> Revisar(System.Data.Common.DbConnection c,System.Data.Common.DbTransaction tx,FirmaDigitalServicio firma)
    {
        var lista=new List<Incidencia>();
        foreach(var tipo in new[]{"cita","pago"})
            foreach(var f in BD.Filas(c,"SELECT id FROM "+tipo,tx))
            {
                long id=Convert.ToInt64(f["id"]);var estado=firma.Estado(c,tx,tipo,id);
                if(estado!="íntegro")lista.Add(new(tipo,id,estado));
            }
        return lista;
    }
    public static object Resumen(FirmaDigitalServicio firma,string directorio)
    {
        using var c=Conexion.Abrir();using var tx=c.BeginTransaction();
        var incidencias=Revisar(c,tx,firma);
        if(incidencias.Count>0){var referencia=Guid.NewGuid().ToString("N");try{File.AppendAllText(Path.Combine(directorio,"errores.log"),$"{DateTime.UtcNow:O} {referencia} reporte bloqueado por integridad ({incidencias.Count})\n");}catch{}return new{disponible=false,incidencias,referencia};}
        var resultado=new{disponible=true,incidencias,estados=BD.Filas(c,"SELECT estado,COUNT(*) AS cantidad FROM cita GROUP BY estado",tx),pagos=BD.Filas(c,"SELECT COUNT(*) AS cantidad,COALESCE(SUM(importe),0) AS total FROM pago",tx)};
        tx.Commit();return resultado;
    }
    public static ResultadoReporte Exportar(FirmaDigitalServicio firma,int? mes,int? anio){Reglas.Exigir(!mes.HasValue||mes is >=1 and <=12,"Mes inválido.");Reglas.Exigir(!anio.HasValue||anio is >=2000 and <=2100,"Año inválido.");using var c=Conexion.Abrir();using var tx=c.BeginTransaction();var incidencias=Revisar(c,tx,firma);if(incidencias.Count>0)return new(null,incidencias);var citas=BD.Filas(c,"SELECT ci.id,ci.inicio,ci.estado,u.especialidad,u.nombre AS medico FROM cita ci JOIN turno t ON t.id=ci.turno_id JOIN usuario u ON u.id=t.medico_id ORDER BY ci.inicio",tx);var pagos=BD.Filas(c,"SELECT p.fecha,p.importe,p.metodo,u.especialidad FROM pago p JOIN cita ci ON ci.id=p.cita_id JOIN turno t ON t.id=ci.turno_id JOIN usuario u ON u.id=t.medico_id ORDER BY p.fecha",tx);tx.Commit();using var libro=new XLWorkbook();var hoja=libro.Worksheets.Add("Citas");var ingresos=libro.Worksheets.Add("Ingresos");string[] h={"ID","Fecha","Estado","Especialidad","Médico"};for(int i=0;i<h.Length;i++)hoja.Cell(1,i+1).Value=h[i];string[] hp={"Fecha de pago","Especialidad","Método","Importe"};for(int i=0;i<hp.Length;i++)ingresos.Cell(1,i+1).Value=hp[i];int fila=2;bool EnPeriodo(DateTime d)=>(!mes.HasValue||d.Month==mes)&&(!anio.HasValue||d.Year==anio);foreach(var f in citas){var d=Convert.ToDateTime(f["inicio"]);if(!EnPeriodo(d))continue;hoja.Cell(fila,1).Value=Convert.ToInt64(f["id"]);hoja.Cell(fila,2).Value=d;hoja.Cell(fila,3).Value=f["estado"]?.ToString()??"";hoja.Cell(fila,4).Value=f["especialidad"]?.ToString()??"";hoja.Cell(fila++,5).Value=f["medico"]?.ToString()??"";}fila=2;decimal total=0;foreach(var f in pagos){var d=Convert.ToDateTime(f["fecha"]);if(!EnPeriodo(d))continue;ingresos.Cell(fila,1).Value=d;ingresos.Cell(fila,2).Value=f["especialidad"]?.ToString()??"";ingresos.Cell(fila,3).Value=f["metodo"]?.ToString()??"";var importe=Convert.ToDecimal(f["importe"]);ingresos.Cell(fila++,4).Value=(double)importe;total+=importe;}ingresos.Cell(fila,3).Value="TOTAL";ingresos.Cell(fila,4).Value=(double)total;var agrupado=libro.Worksheets.Add("Por especialidad");string[] ha={"Año","Mes","Especialidad","Total"};for(int i=0;i<ha.Length;i++)agrupado.Cell(1,i+1).Value=ha[i];int g=2;foreach(var grupo in pagos.Where(p=>EnPeriodo(Convert.ToDateTime(p["fecha"]))).GroupBy(p=>(Anio:Convert.ToDateTime(p["fecha"]).Year,Mes:Convert.ToDateTime(p["fecha"]).Month,Especialidad:p["especialidad"]?.ToString()??"" )).OrderBy(x=>x.Key.Anio).ThenBy(x=>x.Key.Mes).ThenBy(x=>x.Key.Especialidad)){agrupado.Cell(g,1).Value=grupo.Key.Anio;agrupado.Cell(g,2).Value=grupo.Key.Mes;agrupado.Cell(g,3).Value=grupo.Key.Especialidad;agrupado.Cell(g++,4).Value=(double)grupo.Sum(x=>Convert.ToDecimal(x["importe"]));}agrupado.Column(4).Style.NumberFormat.Format="0.00";foreach(var ws in libro.Worksheets){ws.Row(1).Style.Font.Bold=true;ws.Columns().AdjustToContents();}hoja.Column(2).Style.DateFormat.Format="yyyy-mm-dd hh:mm";ingresos.Column(1).Style.DateFormat.Format="yyyy-mm-dd hh:mm";ingresos.Column(4).Style.NumberFormat.Format="0.00";using var ms=new MemoryStream();libro.SaveAs(ms);return new(ms.ToArray(),incidencias);}
}
